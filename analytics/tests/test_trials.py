import json
import pytest
from evacai_analytics.trials import load, report


def test_mixed_and_read_only(tmp_path):
    a = tmp_path / "a.json"
    a.write_text(json.dumps(dict(sessionId="a", scenarioId="s", scenarioRevision=1,
        outcome="Aborted", exitReached="none", completionTimeSec=90, pathEfficiency=None)))
    b = tmp_path / "b.csv"
    b.write_text("sessionId,scenarioId,scenarioRevision,outcome,exitReached,completionTimeSec,pathEfficiency\n"
                 "b,s,1,Completed,EXIT-A,15,0.8\n")
    original = a.read_bytes(), b.read_bytes()
    r = report(load([a,b,a]), True)[0]
    assert r["trials"] == 2 and r["meanCompletionSec"] == 15
    assert r["meanEfficiency"] == .8 and r["model"] == "insufficient data"
    assert original == (a.read_bytes(), b.read_bytes())
    a.with_suffix(".sha256").write_text("0"*64)
    with pytest.raises(ValueError):
        load([a])


def test_offline_outlier(tmp_path):
    b = tmp_path / "records.csv"
    b.write_text("sessionId,scenarioId,scenarioRevision,outcome,exitReached,completionTimeSec,pathEfficiency\n"
                 + "".join(f"{i},s,1,Completed,EXIT-B,10,0.9\n" for i in range(29))
                 + "detour,s,1,Completed,EXIT-B,80,0.1\n")
    assert report(load([b]), True)[0]["review"] == ["detour"]


def test_unity_float_round_trip_and_conflict(tmp_path):
    a = tmp_path / "trial.json"
    b = tmp_path / "sessions.csv"
    a.write_text(json.dumps(dict(sessionId="a", scenarioId="s", scenarioRevision=1,
        outcome="Completed", exitReached="EXIT-B", completionTimeSec=1.1000087261199951,
        pathEfficiency=0.889582633972168)))
    b.write_text("sessionId,scenarioId,scenarioRevision,outcome,exitReached,completionTimeSec,pathEfficiency\n"
                 "a,s,1,Completed,EXIT-B,1.10000873,0.889582634\n")
    assert len(load([a, b])) == 1
    b.write_text(b.read_text().replace("EXIT-B", "EXIT-A"))
    with pytest.raises(ValueError, match="Conflicting"):
        load([a, b])
