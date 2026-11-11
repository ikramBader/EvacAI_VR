# M7 - Offline Analytics

Reads session CSV logs produced by M3 and computes evacuation metrics.

CSV schema: `session_id,time_s,event_type,actor,payload`

```bash
pip install -r requirements.txt
python -m evacai_analytics.cli data/raw --out reports
```
