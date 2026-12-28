"""EvacAI VR - local REST API (runs offline)."""
import hashlib
import hmac
import json
import secrets
import uuid
from datetime import datetime, timezone
from pathlib import Path

from fastapi import Depends, FastAPI, HTTPException
from fastapi.security import HTTPAuthorizationCredentials, HTTPBearer
from pydantic import BaseModel, Field

app = FastAPI(title="EvacAI VR API", version="1.0")
bearer = HTTPBearer()

DATA_FILE = Path(__file__).resolve().parents[2] / "data" / "raw" / "sessions.json"
SALT = b"evacai-demo"


def hash_pw(password: str) -> bytes:
    return hashlib.pbkdf2_hmac("sha256", password.encode(), SALT, 100_000)


# Demo accounts and scenario (replace with real data later)
USERS = {
    "trainee": {"password": hash_pw("trainee123"), "role": "trainee"},
    "instructor": {"password": hash_pw("instructor123"), "role": "instructor"},
}
SCENARIOS = {
    "office_fire_01": {
        "scenarioId": "office_fire_01",
        "name": "Office Fire",
        "exits": ["EXIT-A", "EXIT-B"],
        "blockedExits": ["EXIT-A"],
        "targetTimeSec": 90,
    }
}
TOKENS: dict[str, dict] = {}


class LoginIn(BaseModel):
    username: str
    password: str


class SessionIn(BaseModel):
    scenarioId: str
    exitId: str
    evacuationTimeSec: float = Field(gt=0)


def current_user(cred: HTTPAuthorizationCredentials = Depends(bearer)) -> dict:
    user = TOKENS.get(cred.credentials)
    if not user:
        raise HTTPException(401, "Invalid token")
    return user


def load_sessions() -> list[dict]:
    if not DATA_FILE.exists():
        return []
    return json.loads(DATA_FILE.read_text(encoding="utf-8"))


def visible_sessions(user: dict) -> list[dict]:
    sessions = load_sessions()
    if user["role"] == "instructor":
        return sessions
    return [s for s in sessions if s["username"] == user["username"]]


@app.get("/api/v1/health")
def health():
    return {"status": "ok"}


@app.post("/api/v1/auth/login")
def login(body: LoginIn):
    user = USERS.get(body.username)
    if not user or not hmac.compare_digest(user["password"], hash_pw(body.password)):
        raise HTTPException(401, "Wrong username or password")
    token = secrets.token_hex(16)
    TOKENS[token] = {"username": body.username, "role": user["role"]}
    return {"token": token, "role": user["role"]}


@app.get("/api/v1/scenarios/{scenario_id}")
def get_scenario(scenario_id: str, user: dict = Depends(current_user)):
    if scenario_id not in SCENARIOS:
        raise HTTPException(404, "Scenario not found")
    return SCENARIOS[scenario_id]


@app.post("/api/v1/sessions", status_code=201)
def create_session(body: SessionIn, user: dict = Depends(current_user)):
    scenario = SCENARIOS.get(body.scenarioId)
    if not scenario:
        raise HTTPException(404, "Scenario not found")
    if body.exitId not in scenario["exits"]:
        raise HTTPException(400, "Unknown exit")
    sessions = load_sessions()
    session = {
        "sessionId": uuid.uuid4().hex[:8],
        "username": user["username"],
        "createdAt": datetime.now(timezone.utc).isoformat(),
        **body.model_dump(),
    }
    sessions.append(session)
    DATA_FILE.parent.mkdir(parents=True, exist_ok=True)
    DATA_FILE.write_text(json.dumps(sessions, indent=2), encoding="utf-8")
    return session


@app.get("/api/v1/sessions")
def list_sessions(user: dict = Depends(current_user)):
    return visible_sessions(user)


@app.get("/api/v1/sessions/{session_id}/summary")
def summary(session_id: str, user: dict = Depends(current_user)):
    for s in visible_sessions(user):
        if s["sessionId"] == session_id:
            scenario = SCENARIOS[s["scenarioId"]]
            safe = s["exitId"] not in scenario["blockedExits"]
            in_time = s["evacuationTimeSec"] <= scenario["targetTimeSec"]
            return {
                "sessionId": session_id,
                "safeExit": safe,
                "withinTargetTime": in_time,
                "result": "PASS" if safe and in_time else "FAIL",
            }
    raise HTTPException(404, "Session not found")
