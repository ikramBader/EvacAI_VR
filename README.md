# EvacAI VR

Offline evacuation-training simulation for **Meta Quest** (Unity / C#) with a **Python 3** offline analytics toolchain for researchers.

- **No network required** at runtime. All scenarios, users and logs are stored locally.
- Architecture: **modular monolith** (7 modules, strict dependency rules).

## Modules

| ID | Module | Location | Responsibility |
|----|--------|----------|----------------|
| M1 | Simulation | `unity/Assets/EvacAI/Scripts/M1_Simulation` | Agents, hazards, simulation loop |
| M2 | Scenario Management | `.../M2_ScenarioManagement` | Load/validate scenario JSON |
| M3 | Data Logging | `.../M3_DataLogging` | Per-session CSV event logs |
| M4 | Auth & RBAC | `.../M4_AuthRBAC` | Offline login, roles, permissions |
| M5 | Summary & UI | `.../M5_SummaryUI` | VR UI, login, session summary |
| M6 | Service Facade | `.../M6_ServiceFacade` | Single API between UI and modules |
| M7 | Offline Analytics | `analytics/` | Python metrics & reports from CSV logs |

Dependency rule: `M5 -> M6 -> (M1, M2, M3, M4) -> Core`. M1-M4 never reference each other or the UI.
See [docs/architecture/overview.md](docs/architecture/overview.md).

## Repository layout

```
unity/       Unity project (open this folder in Unity Hub)
analytics/   Python analytics (M7)
docs/        Architecture, module docs, ADRs, data schema
tools/       Helper scripts
.github/     CI workflows, PR template
```

## Getting started - Unity

1. Install **Unity 2022.3 LTS** with *Android Build Support* (SDK/NDK/OpenJDK). Edit `unity/ProjectSettings/ProjectVersion.txt` if your editor version differs.
2. Unity Hub -> **Add project from disk** -> select the `unity/` folder.
3. Open `Window > Package Manager` and make sure XR Plugin Management + OpenXR (Meta Quest feature group) are enabled.
4. `File > Build Settings` -> Android -> Switch Platform -> build to Quest.
5. Run tests: `Window > General > Test Runner`.

Default seed accounts (**change before any real use**): `admin / change-me`, `researcher / change-me`.

## Getting started - Analytics (Python)

```bash
cd analytics
python -m venv .venv
source .venv/bin/activate        # Windows: .venv\Scripts\activate
pip install -r requirements.txt
pytest
python -m evacai_analytics.cli data/raw --out reports
```

Copy the CSV files from the headset (`persistentDataPath/Sessions`, e.g. via `adb pull`) into `analytics/data/raw/`. Raw data is git-ignored on purpose.

## Contributing

See [docs/CONTRIBUTING.md](docs/CONTRIBUTING.md). License: MIT.

## Integrated evacuation trial

See the [EV-40 setup, controls and verification matrix](docs/modules/M3-data-logging.md).
