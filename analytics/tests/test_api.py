import json
import secrets
from uuid import uuid4

from fastapi.testclient import TestClient

from evacai_analytics.api import create_app


def test_workstation(tmp_path):
    source = tmp_path / "export"
    source.mkdir()
    out = tmp_path / "out"
    pin = str(100000 + secrets.randbelow(900000))
    client = TestClient(create_app(source, pin, out), base_url="http://127.0.0.1")
    prefix = "/api/v1/analytics/"
    dataset = prefix + "datasets"
    assert client.post(dataset, json={}).status_code == 403
    token = client.post("/api/v1/auth/pin/verify", json={"pin": pin}).json()["token"]
    client.headers["Authorization"] = "Bearer " + token
    assert client.post(dataset, json={"path": ".."}).status_code == 422

    def write(i, revision=1):
        row = dict(schemaVersion="1.0", sessionId=str(uuid4()), scenarioId="test",
                   scenarioRevision=revision, timestamp="2026-01-01T00:00:00Z",
                   outcome="Completed", exitReached="EXIT-A", completionTimeSec=i,
                   shortestPathLengthM=9, actualPathLengthM=10, pathEfficiency=.9,
                   route=[dict(t=0, x=0, y=0, z=0)])
        (source / f"{i}.json").write_text(json.dumps(row))

    def run(operation):
        return client.post(prefix + operation, json={"scenarioId": "test"})

    for i in range(1, 30):
        write(i)
    assert client.post(dataset, json={}).json()["sessions"] == 29
    assert run("statistics").json()[0]["completionTimeSec"]["mean"] == 15
    assert len(run("comparisons").json()) == 29
    assert run("ml/flag-inefficient").status_code == 422
    assert not out.exists()
    write(30, 2)
    client.post(dataset, json={})
    assert run("comparisons").status_code == 422
    write(30)
    client.post(dataset, json={})
    result = run("ml/flag-inefficient").json()
    assert json.loads((out / result["file"]).read_text()) == result
    (source / "1.sha256").write_text("0" * 64)
    assert client.post(dataset, json={}).status_code == 422
    assert run("statistics").status_code == 422
    client.post("/api/v1/auth/logout")
    assert run("statistics").status_code == 401
