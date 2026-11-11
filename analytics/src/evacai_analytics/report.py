"""Write CSV + PNG reports."""
from __future__ import annotations

from pathlib import Path

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
import pandas as pd

from .metrics import exit_usage, per_session_metrics


def write_report(events: pd.DataFrame, out_dir: str | Path) -> Path:
    out = Path(out_dir)
    out.mkdir(parents=True, exist_ok=True)
    metrics = per_session_metrics(events)
    metrics.to_csv(out / "session_metrics.csv", index=False)

    usage = exit_usage(events)
    if not usage.empty:
        ax = usage.plot(kind="bar", title="Exit usage")
        ax.set_ylabel("agents")
        plt.tight_layout()
        plt.savefig(out / "exit_usage.png", dpi=150)
        plt.close()
    return out
