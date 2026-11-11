"""Evacuation metrics computed from event logs."""
from __future__ import annotations

import pandas as pd


def per_session_metrics(events: pd.DataFrame) -> pd.DataFrame:
    rows = []
    for sid, g in events.groupby("session_id"):
        exits = g[g["event_type"] == "ExitReached"]
        end = g[g["event_type"] == "SessionEnd"]
        rows.append({
            "session_id": sid,
            "agents_evacuated": len(exits),
            "first_exit_s": exits["time_s"].min() if len(exits) else None,
            "last_exit_s": exits["time_s"].max() if len(exits) else None,
            "mean_exit_s": exits["time_s"].mean() if len(exits) else None,
            "duration_s": end["time_s"].max() if len(end) else g["time_s"].max(),
            "hazards_triggered": int((g["event_type"] == "HazardTriggered").sum()),
        })
    return pd.DataFrame(rows)


def exit_usage(events: pd.DataFrame) -> pd.Series:
    """How many agents used each exit (payload of ExitReached)."""
    return events[events["event_type"] == "ExitReached"]["payload"].value_counts()
