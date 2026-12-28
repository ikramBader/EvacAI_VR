# EV-40 integration and acceptance

The integration branch builds on EV-19 and its EV-22 dependencies. Keep the committed editor version when reviewing changes. The Windows tests used a separate Unity 6000.7.1f1 copy with automatic package upgrades. The repository targets 2022.3.45f1.

## Run a trial

1. Open unity/Assets/EvacAI/Scenes/Building_SingleFloor.unity. Before entering Play Mode, use EvacAI > Security > Initialize PIN once on a controlled workstation. Supply a private 6–12 digit PIN. Never commit the generated auth.json. On a headset the administrator must provision the local EvacAI/config/auth.json securely before researcher access.
2. Enter Play Mode. Unlock researcher tools, choose the scenario ID, cue, seconds and optional obstacle slots. Create, select and log out. Selection is in memory. A guest cannot start until the researcher selects a scenario.
3. Start as guest. Click the floor and turn with A/D. For example, go north through the opening then approach EXIT-B. Finish clears the summary. Run again without moving to verify the timeout.
4. Log in as researcher, show saved records, then export JSON or CSV. For a headset, install Android Build Support with the SDK, NDK and JDK. Run EvacAI > Configure Android OpenXR, switch to Android and check OpenXR project validation before building. On the right controller use A to enter researcher mode, the stick to browse, trigger to enter digits and A to submit. B returns to guest mode. Trigger starts the selected trial, teleports to the indicated floor point and dismisses the result. Use the stick for snap turns.
5. Install analytics/requirements.txt on a workstation. From analytics/src run the following against exported records, excluding manifest.json.

    python -m evacai_analytics.trials path/to/sessions.csv --ml

The loader checks any available SHA-256 sidecars and compares anonymous session IDs. It reports outcomes, exits and completed-trial averages separately per scenario revision. Isolation Forest runs only on groups with at least 20 completed, scored sessions and varying efficiency. This is an exploratory threshold. Review low-efficiency outliers manually. No participant identities or labels are inferred.

## Data flow

TrialView binds the fixed scene to the simulation, scenario service, role guard and logger at runtime. FloorRoutes uses visibility around expanded box footprints and finds the shortest distance to any active exit. Its assumptions are a single axis-aligned floor, static obstacles and box walls. Teleport endpoints are observed before and after each jump. The guest route is sampled once per second, with the destination recorded separately. Timed-out trials without enough travel for a meaningful ratio use null. The legacy CsvEventLogger is separate from this session pipeline.

TrialLogger creates an anonymous UUID, UTC start time and revision. It stages UTF-8 JSON and a matching .sha256 under persistentDataPath/EvacAI/sessions. The JSON is published last without replacing existing records. The repository checks integrity before export. On a write failure the facade retains the in-memory summary. A crash between file moves may leave an orphan sidecar. Read-only attributes depend on platform support.

## Verification matrix

| SRS | Coverage | Remaining evidence |
| --- | --- | --- |
| FR-01–09, 18 | Fixed building, unique exits, two routes, start, collision and configured obstacle in PlayMode | Check headset aim, comfort and all signs |
| FR-10–17, 46–47 | Scenario creation, selection, lock, activation, timer and participant start | Hear alarm and read cue in headset |
| FR-19–27 | Sampling, end once, exit and timeout records, verified checksum, read-only file, JSON and CSV | Device storage failures and sustained reliability |
| FR-28–32 | Own summary, outcome, metrics and clear on handoff | Check headset readability and long routes |
| FR-33–37 | Real Unity test exports and synthetic ML outlier test | Pilot data for model evaluation |
| FR-38–45, 48 | Guest denial, PIN compatibility, lockout suite, list and researcher export | Repeat on provisioned Quest |
| NFR-01–04 | Single Windows run measured PIN 150 ms, exit through save 4 ms, summary ready 9 ms | Measure actual display, PIN and storage latency and 72 FPS on Quest |
| NFR-05–09 | Masked PIN, hashed verifier, guest role and anonymous fields | Review device provisioning and permissions |
| NFR-10–12 | Local writes, integrity and offline processing | Measure 99% save rate and power loss handling |
| NFR-13–16 | Instructions, teleport controls, fixed slots and cues | First-use study, text and reproducibility on device |
| NFR-17–21 | UTF-8 records, Python 3, modular scripts, Android settings and separate scenarios | Android build and Quest 2+ validation pending |

Run EditMode and PlayMode with graphics enabled. BuildingTrialTests uses temporary test storage and a synthetic PIN. Its timed path calls the teleport method directly. It does not exercise a physical controller or measure the first rendered frame. The Windows provider preserves PBKDF2-HMAC-SHA256 settings. Android uses the managed provider and needs a separate timing check.
