import pandas as pd

from evacai_analytics.metrics import per_session_metrics


def test_per_session_metrics_counts_exits():
    df = pd.DataFrame([
        ["s1", 0.0, "SessionStart", "system", "x"],
        ["s1", 5.0, "ExitReached", "agent_000", "Exit_A"],
        ["s1", 9.0, "ExitReached", "agent_001", "Exit_B"],
        ["s1", 10.0, "SessionEnd", "system", ""],
    ], columns=["session_id", "time_s", "event_type", "actor", "payload"])
    m = per_session_metrics(df).iloc[0]
    assert m["agents_evacuated"] == 2
    assert m["last_exit_s"] == 9.01
