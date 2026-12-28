"""Single-operator, loopback-only analysis of an operator-selected export."""
import argparse
import getpass
import hashlib
import re
import secrets
import time
from pathlib import Path
from typing import Literal, Optional

from fastapi import Depends, FastAPI, Header, HTTPException
from fastapi.exceptions import RequestValidationError
from fastapi.responses import JSONResponse
from pydantic import BaseModel, Field, SecretStr
from starlette.exceptions import HTTPException as WebError
from starlette.middleware.trustedhost import TrustedHostMiddleware

from .dataset import analyze, read_export


class Login(BaseModel):
    pin: SecretStr


class Dataset(BaseModel, extra="forbid"):
    path: str = "."


class Query(BaseModel, extra="forbid"):
    scenarioId: str
    scenarioRevision: Optional[int] = Field(default=None, ge=1)
    seed: Literal[42] = 42


def create_app(directory, pin, output=Path("out")):
    directory = Path(directory).resolve(strict=True)
    if not directory.is_dir() or not re.fullmatch("[0-9]{6,12}", pin):
        raise ValueError("Expected export directory and 6-12 digit temporary PIN")
    salt = secrets.token_bytes(16)

    def derive(value):
        return hashlib.pbkdf2_hmac("sha256", value.encode(), salt, 600000)

    verifier = derive(pin)
    token, failures, until, frame = None, 0, 0, None
    app = FastAPI(title="EvacAI workstation", version="1.0", docs_url=None, redoc_url=None)
    app.add_middleware(TrustedHostMiddleware, allowed_hosts=["127.0.0.1", "localhost"])

    @app.exception_handler(WebError)
    async def error(_, exc):
        codes = {401: "UNAUTHORIZED", 403: "FORBIDDEN", 423: "LOCKED",
                 422: "VALIDATION_FAILED", 404: "NOT_FOUND"}
        return JSONResponse({"error": {"code": codes.get(exc.status_code, "ERROR"),
                                       "message": exc.detail, "details": {}}}, exc.status_code)

    @app.exception_handler(RequestValidationError)
    async def invalid(request, _):
        return await error(request, HTTPException(422, "Invalid request"))

    async def researcher(authorization: Optional[str] = Header(None)):
        if not authorization:
            raise HTTPException(403, "Researcher required")
        if not token or not secrets.compare_digest(authorization.encode(), f"Bearer {token}".encode()):
            raise HTTPException(401, "Invalid token")

    @app.get("/api/v1/health")
    async def health():
        return {"status": "ok"}

    @app.post("/api/v1/auth/pin/verify")
    async def login(body: Login):
        nonlocal failures, until, token, frame
        if time.monotonic() < until:
            raise HTTPException(423, "Retry later")
        if not secrets.compare_digest(derive(body.pin.get_secret_value()), verifier):
            failures += 1
            if failures >= 5:
                until, failures = time.monotonic() + 30, 0
                raise HTTPException(423, "Retry later")
            raise HTTPException(401, "Invalid PIN")
        failures, token, frame = 0, secrets.token_urlsafe(32), None
        return {"role": "Researcher", "token": token}

    @app.post("/api/v1/auth/logout", dependencies=[Depends(researcher)])
    async def logout():
        nonlocal token, frame
        token, frame = None, None
        return {"role": "Participant"}

    @app.post("/api/v1/analytics/datasets", dependencies=[Depends(researcher)])
    async def dataset(body: Dataset):
        nonlocal frame
        frame = None
        try:
            if Path(body.path).is_absolute() or (directory / body.path).resolve() != directory:
                raise ValueError()
            frame = read_export(directory)
        except (ValueError, KeyError, TypeError, OSError, OverflowError):
            raise HTTPException(422, "Invalid export, path or checksum") from None
        return {"sessions": len(frame), "scenarios": int(frame.scenario.nunique())}

    def register(operation):
        async def run(body: Query, _=Depends(researcher)):
            if frame is None:
                raise HTTPException(422, "Load the dataset first")
            try:
                return analyze(frame, operation, body.scenarioId, body.scenarioRevision, output)
            except ValueError as exc:
                raise HTTPException(422, str(exc)) from None

        app.post("/api/v1/analytics/" + operation)(run)

    for operation in ("statistics", "comparisons", "ml/flag-inefficient"):
        register(operation)
    return app


if __name__ == "__main__":
    import uvicorn

    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    args = parser.parse_args()
    uvicorn.run(create_app(args.directory, getpass.getpass("Temporary workstation PIN: ")),
                host="127.0.0.1", port=8000)
