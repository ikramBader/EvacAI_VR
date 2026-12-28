"""Shared workstation CLI and API operations."""
import argparse
import json
from pathlib import Path
from typing import Literal, Optional
from uuid import UUID, uuid4

from pydantic import AwareDatetime, BaseModel, Field, NonNegativeFloat, NonNegativeInt

from .trials import load, report


class Point(BaseModel, allow_inf_nan=False):
    t: NonNegativeInt
    x: float
    y: float
    z: float


class Record(BaseModel, allow_inf_nan=False):
    schemaVersion: Literal["1.0"]
    sessionId: UUID
    scenarioId: str = Field(pattern=r"^[A-Za-z0-9_-]{1,64}$")
    scenarioRevision: int = Field(ge=1)
    timestamp: AwareDatetime
    outcome: Literal["Completed", "Aborted"]
    exitReached: Literal["EXIT-A", "EXIT-B", "EXIT-C", "none"]
    completionTimeSec: NonNegativeFloat
    shortestPathLengthM: Optional[NonNegativeFloat]
    actualPathLengthM: NonNegativeFloat
    pathEfficiency: Optional[float] = Field(ge=0, le=1)
    route: list[Point]


def validate(row):
    values = dict(row)
    if "routeJson" in values:
        values["route"] = json.loads(values.pop("routeJson"))
        for key in ("shortestPathLengthM", "pathEfficiency"):
            if values.get(key) == "":
                values[key] = None
    record = Record.model_validate(values)
    if (record.outcome == "Completed") == (record.exitReached == "none"):
        raise ValueError("Outcome and exit disagree")
    if any(p.t != i for i, p in enumerate(record.route)):
        raise ValueError("Expected one position per second from t=0")


def read_export(directory):
    files = sorted(p for p in directory.iterdir()
                   if p.name == "sessions.csv" or (p.suffix == ".json" and p.name != "manifest.json"))
    if any(p.is_symlink() for p in directory.iterdir()):
        raise ValueError("Linked files are unsupported")
    df = load(files, validate)
    manifest = directory / "manifest.json"
    if manifest.exists():
        data = json.loads(manifest.read_text(encoding="utf-8-sig"))
        names = {p.name for p in directory.iterdir() if p.is_file()}
        if (data["schemaVersion"] != "1.0" or set(data["sessionIds"]) != set(df.session)
                or not set(data["files"]).issubset(names)):
            raise ValueError("Export manifest mismatch")
    return df


def analyze(df, operation, scenario=None, revision=None, output=Path("out")):
    if scenario is not None:
        df = df[df.scenario == scenario]
    if revision is not None:
        df = df[df.revision == revision]
    if df.empty:
        raise ValueError("No matching sessions")
    if operation == "statistics":
        return [{k: v for k, v in group.items() if k != "comparison"} for group in report(df)]
    if df.scenario.nunique() != 1 or df.revision.nunique() != 1 or len(df) < 2:
        raise ValueError("Select at least two sessions of one scenario revision")
    if operation == "comparisons":
        return report(df)[0]["comparison"]
    result = report(df, model=True)[0]
    if result["model"] != "exploratory":
        raise ValueError("Requires 30 completed, scored sessions")
    output.mkdir(parents=True, exist_ok=True)
    result.pop("comparison")
    result.update(seed=42, file=f"review-{uuid4()}.json")
    (output / result["file"]).write_text(json.dumps(result, allow_nan=False), encoding="utf8")
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    parser.add_argument("operation", choices=["datasets", "statistics", "comparisons", "flag-inefficient"])
    parser.add_argument("--scenario")
    parser.add_argument("--revision", type=int)
    args = parser.parse_args()
    frame = read_export(args.directory)
    response = ({"sessions": len(frame)} if args.operation == "datasets"
                else analyze(frame, args.operation, args.scenario, args.revision))
    print(json.dumps(response, allow_nan=False, indent=2))
