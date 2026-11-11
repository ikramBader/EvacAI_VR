# Session log schema (M3 -> M7)

File: `Sessions/<yyyyMMdd_HHmmss>_<scenarioId>.csv`

| Column | Type | Description |
|--------|------|-------------|
| session_id | string | Unique session id |
| time_s | float | Seconds since session start |
| event_type | enum | SessionStart, SessionEnd, AgentSpawned, AgentMoved, HazardTriggered, ExitReached, UserAction |
| actor | string | `system`, user id or `agent_NNN` |
| payload | string | Event specific data (CSV-escaped) |

Changing this schema requires updating `CsvEventLogger.cs`, `analytics/.../loader.py` and this file together.
