"""Usage: python -m evacai_analytics.cli <logs_dir> [--out reports]"""
from __future__ import annotations

import argparse

from .loader import load_all
from .report import write_report


def main() -> int:
    p = argparse.ArgumentParser(description="EvacAI VR offline analytics")
    p.add_argument("logs_dir")
    p.add_argument("--out", default="reports")
    args = p.parse_args()

    events = load_all(args.logs_dir)
    if events.empty:
        print(f"No CSV logs found in {args.logs_dir}")
        return 1
    out = write_report(events, args.out)
    print(f"Report written to {out}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
