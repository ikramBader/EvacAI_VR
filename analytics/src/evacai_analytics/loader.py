"""Load M3 session CSV logs."""
from __future__ import annotations

from pathlib import Path

import pandas as pd

COLUMNS = ["session_id", "time_s", "event_type", "actor", "payload"]


def load_session(path: str | Path) -> pd.DataFrame:
    df = pd.read_csv(path)
    missing = set(COLUMNS) - set(df.columns)
    if missing:
        raise ValueError(f"{path}: missing columns {sorted(missing)}")
    return df


def load_all(directory: str | Path) -> pd.DataFrame:
    files = sorted(Path(directory).glob("*.csv"))
    if not files:
        return pd.DataFrame(columns=COLUMNS)
    return pd.concat([load_session(f) for f in files], ignore_index=True)
