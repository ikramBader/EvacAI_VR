"""Offline, read-only analysis of EvacAI session records and exports."""
import argparse
import csv
import hashlib
import json
import math
import struct
from pathlib import Path

import pandas as pd


def same_record(left, right):
    # Unity serializes System.Single with different decimal precision in JSON and CSV.
    for key, value in left.items():
        other = right[key]
        if key in ("seconds", "efficiency") and value is not None and other is not None:
            if struct.pack("!f", value) != struct.pack("!f", other):
                return False
        elif value != other:
            return False
    return True


def load(paths, validate=None):
    sessions = {}
    for path in map(Path, paths):
        raw = path.read_bytes()
        sidecar = path.with_suffix(".sha256")
        if sidecar.exists() and sidecar.read_text().strip().lower() != hashlib.sha256(raw).hexdigest():
            raise ValueError(f"Checksum mismatch: {path.name}")
        text = raw.decode("utf-8-sig")
        rows = csv.DictReader(text.splitlines()) if path.suffix.lower() == ".csv" else [json.loads(text)]
        for r in rows:
            if validate:
                validate(r)
            sid = r["sessionId"]
            elapsed = float(r["completionTimeSec"])
            efficiency = r["pathEfficiency"]
            if efficiency not in (None, ""):
                efficiency = float(efficiency)
                if not 0 <= efficiency <= 1:
                    raise ValueError(f"Invalid efficiency: {sid}")
            else:
                efficiency = None
            if not math.isfinite(elapsed) or elapsed < 0 or r["outcome"] not in ("Completed", "Aborted"):
                raise ValueError(f"Invalid trial: {sid}")
            record = dict(session=sid, scenario=r["scenarioId"], revision=int(r["scenarioRevision"]),
                          outcome=r["outcome"], exit=r["exitReached"], seconds=elapsed,
                          efficiency=efficiency)
            if sid in sessions and not same_record(sessions[sid], record):
                raise ValueError(f"Conflicting copies of {sid}")
            sessions.setdefault(sid, record)
    if not sessions:
        raise ValueError("No session records supplied")
    df = pd.DataFrame(sessions.values())
    df["efficiency"] = pd.to_numeric(df.efficiency)
    return df.sort_values(["scenario", "revision", "session"])


def stats(values):
    if values.empty:
        return None
    return dict(mean=float(values.mean()), min=float(values.min()),
                max=float(values.max()), std=float(values.std(ddof=0)))


def report(df, model=False):
    rows = []
    for (scenario, revision), group in df.groupby(["scenario", "revision"]):
        completed = group[group.outcome == "Completed"]
        sample = completed.dropna(subset=["efficiency"])
        flags = []
        status = "disabled"
        if model:
            status = "insufficient data"
            if len(sample) >= 30:
                from sklearn.ensemble import IsolationForest
                features = sample[["efficiency", "seconds"]]
                labels = IsolationForest(random_state=42, contamination="auto").fit_predict(features)
                flags = sample.loc[(labels == -1) & (sample.efficiency < sample.efficiency.median()),
                                   "session"].tolist()
                status = "exploratory"
        rows.append(dict(scenario=scenario, revision=int(revision), trials=len(group),
                         completed=len(completed), aborted=len(group)-len(completed),
                         meanCompletionSec=completed.seconds.mean() if len(completed) else None,
                         meanEfficiency=sample.efficiency.mean() if len(sample) else None,
                         completionTimeSec=stats(completed.seconds),
                         pathEfficiency=stats(sample.efficiency),
                         exits=completed.exit.value_counts().to_dict(), model=status,
                         review=flags, comparison=json.loads(group.to_json(orient="records"))))
    return rows


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("files", nargs="+", type=Path)
    parser.add_argument("--ml", action="store_true")
    args = parser.parse_args()
    print(json.dumps(report(load(args.files), args.ml), indent=2, allow_nan=False))
