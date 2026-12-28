# EV-40 verification and handover

One fixed floor is required by FR-01. Scenarios change obstacles, cue and deadline on that floor. The enabled scene is Building_SingleFloor. TrialView installs after scene load and provides both guest and researcher controls. Authentication.unity is outside this flow.

## Desktop walkthrough

1. In the Unity editor open Assets/EvacAI/Scenes/Building_SingleFloor.unity and enter Play mode.
2. On a trusted researcher computer use Open PIN setup on first use or EvacAI > Security > Initialize PIN. Choose and confirm a private 6–12 digit PIN locally. Existing credentials cannot be overwritten through this window.
3. Unlock researcher tools. Create a scenario with a unique ID, cue, time limit and obstacles. Select its saved name, then log out. Repeat selection after restarting the app.
4. Start as guest. Click the floor to teleport and turn with A or D. Test a blocked segment, an exit and a separate timeout. Clear the summary before the next guest.
5. Sign in again to inspect records and export JSON or CSV. Use analytics/src/evacai_analytics/trials.py with exported files and optional --ml for offline analysis.

## Evidence by requirement

E = EditMode coverage, P = PlayMode coverage, A = Python tests or report implementation, C = code inspection, H = headset acceptance pending, L = limited protection. Coverage describes the cited behavior only. Automated tests use test credentials and simulated movement. They do not establish end-to-end headset acceptance.

| ID | Requirement | Evidence and remaining checks | Basis |
|---|---|---|---|
| FR-01 | Fixed single floor | Building_SingleFloor, BuildingController.Validate | P |
| FR-02 | Three unique exits | BuildingController.Validate and scene exit IDs | P |
| FR-03 | Alternative routes | BuildingRoutesAndRecords checks north and south | P |
| FR-04 | Fixed spawn | TrialView.Begin resets feet and yaw | C |
| FR-05 | Controller teleport | TrialView.Update and Teleport. Controller aim still unverified | H |
| FR-06 | Walls and closed doors | FloorRoutes.Clear rejects blocked segments. Check each door manually | P |
| FR-07 | Exit detection | ExitAt and ReachExit tested at EXIT-B. Check A and C manually | P |
| FR-08 | Static exit signs | TrialView.Start creates labels. Check visibility from each approach | H |
| FR-09 | Obstacle slots | GuestFlowAndResearcherExport activates slot 04 | P |
| FR-10 | JSON scenario definition | ScenarioRepository and ScenarioValidator tests | E |
| FR-11 | Researcher selects scenario | ActiveScenarioStore and handover test | P |
| FR-12 | Guest starts selection | GuestFlowAndResearcherExport rejects missing selection | P |
| FR-13 | Apply obstacles on start | GuestFlowAndResearcherExport tests active geometry | P |
| FR-14 | Alarm and emergency notice | TrialView.Begin and Update. Listen and check timing | H |
| FR-15 | Text cue | TrialView.Update and Wrap. Check long cues in headset | H |
| FR-16 | Configuration lock | ConfigLock and ScenarioConfigurationTests | E |
| FR-17 | Time limit | BuildingRoutesAndRecords checks timeout | P |
| FR-18 | Route choice | FloorRoutes and two paths. Confirm controller traversal | P |
| FR-19 | One-second sampling | PositionSamplerTests and Observe | E |
| FR-20 | Reached exit | GuestFlowAndResearcherExport checks EXIT-B | P |
| FR-21 | Completion time | TrialLogger and timeout record | P |
| FR-22 | Efficiency ratio | FloorRoutes.Shortest and PositionSamplerTests. Validate baseline on each layout | E |
| FR-23 | Exit ends session | ReachExit rejects second completion | P |
| FR-24 | Automatic route and metrics | TrialLogger and verified saved record | P |
| FR-25 | Session ID, scenario and time | TrialLogger and SessionRecordRepository | P |
| FR-26 | Local persistence | BuildingRoutesAndRecords loads saved JSON | P |
| FR-27 | Prevent modification | Read-only flag and integrity checks. Filesystem owners can still remove files | L |
| FR-28 | Decision summary | GuestFlowAndResearcherExport checks summary binding | P |
| FR-29 | Route, exit, duration and efficiency | TrialView.Describe. Check long routes visually | C |
| FR-30 | Completed or aborted | BuildingRoutesAndRecords checks both outcomes | P |
| FR-31 | Own summary only | Guest access denied to records. Clear summary before handing off | P |
| FR-32 | Read-only summary | TrialView summary has display and dismiss controls | C |
| FR-33 | Python loading | test_mixed_and_read_only, test_unity_float_round_trip_and_conflict | A |
| FR-34 | Scenario aggregates | trials.report groups scenario and revision | A |
| FR-35 | Compare anonymous sessions | trials.report comparison records. No participant identity linkage | A |
| FR-36 | Exploratory inefficient-route flags | test_offline_outlier uses synthetic records | A |
| FR-37 | Offline, unchanged inputs | test_mixed_and_read_only and local report | A |
| FR-38 | Guest access | GuestFlowAndResearcherExport after logout | P |
| FR-39 | Guest completion | GuestFlowAndResearcherExport through EXIT-B | P |
| FR-40 | No participant registration | SessionRecordModels and anonymous logger. Avoid personal data in free text | C |
| FR-41 | Participant restrictions | FacadeServiceTests and denied records request | E |
| FR-42 | Local researcher PIN | LocalAuthService and AuthIntegrationTests. Device provisioning pending | E |
| FR-43 | Successful login | GuestFlowAndResearcherExport uses isolated test config | P |
| FR-44 | Denied login and lockout | AuthTests and LockoutPolicy | E |
| FR-45 | Role checks | FacadeServiceTests and FacadeExportTests | E |
| FR-46 | Create scenario | GuestFlowAndResearcherExport creates isolated scenario | P |
| FR-47 | Configure scenario | ScenarioConfigurationTests and scenario validation | E |
| FR-48 | View and export | GuestFlowAndResearcherExport checks records, CSV and JSON | P |

## Verification run

Unity 6000.7.1f1 on Windows in a separate copy with matching EvacAI sources. EditMode passed 154/154. PlayMode passed 2/2 with Direct3D 11. The initial no-graphics PlayMode run failed when the TMP importer requested a graphical view. Python passed 4/4. The repository targets Unity 2022.3.45f1 and still needs validation there.

Quest 2 acceptance remains open. The earlier app reached OpenXR focus but the user saw only the surroundings. Verify device PIN provisioning, visible building, controller navigation, audio, text and full session export before closing EV-40.

## Architecture review

The subsequent Windows run passed 157 EditMode and 2 PlayMode tests with Direct3D 11. The three added tests cover an in-memory scenario reader, guest authorization and both summary layouts. See [UML diagrams and interface review](architecture/EV-40-UML.md).
