# EV-40 integration review

## Quest 2 lab build

Use a separate Android working copy. Follow [Quest setup](quest-setup.md) through the OpenXR step, then use EvacAI > Build Quest 2 test APK. This changes Android player settings and writes unity/Builds/EvacAI-Campus.apk (com.evacai.lab.ev40quest2, 1.4, code 5). Keep APKs, signing material and local records out of Git.

The lab administrator should provision the headset before handing it to participants. On a fresh installation the first operator can set the researcher PIN. Press A, choose digits with the right stick, use the trigger to enter and B to erase. Submit 6-12 digits with A, repeat, then sign in. Never share the PIN in Jira. Participants can start with the trigger.

## API migration from the demo

The prototype username login, example scenarios, mutable sessions and placeholder summary endpoints have been retired. Existing demo clients need migration. Unity owns these operations in process. The workstation reads anonymous Unity exports without device credentials or a network connection.

From analytics, install requirements.txt and the package with python -m pip install -e . in a prepared environment. Use an isolated export directory outside the repository. JSON sidecars are verified when present. CSV and older files without sidecars lack independent checksum assurance. Re-import to load changes.

* CLI example — python -m evacai_analytics.dataset EXPORT_DIRECTORY statistics --scenario demo_north_01
* Other operations — datasets, comparisons, flag-inefficient. Optional --revision selects one revision.
* API — python -m evacai_analytics.api EXPORT_DIRECTORY. Choose a temporary workstation PIN at the terminal. Use 127.0.0.1 port 8000 only. One local researcher per process.
* POST /api/v1/auth/pin/verify with {"pin":"<temporary PIN>"}. Use Authorization Bearer with the returned token. POST /api/v1/analytics/datasets with {} to validate the selected directory. Other client paths are rejected.
* POST /api/v1/analytics/statistics, /api/v1/analytics/comparisons or /api/v1/analytics/ml/flag-inefficient with {"scenarioId":"demo_north_01","scenarioRevision":1}. Statistics use completed sessions and population standard deviation. Comparisons need two sessions in one revision. Isolation Forest needs 30 completed scored sessions of one revision, uses seed 42 and writes review JSON to out/ relative to the working directory. Review flags manually.
* POST /api/v1/auth/logout clears the token and snapshot. Stop the process to discard the temporary verifier.

## Evidence and limits

Unity 6000.7.1f1 review copy on Windows passed 157 EditMode and 4 PlayMode tests, including local review checks. The repository's pinned Unity version and the portable Android build command still need independent verification. Python tests cover access, integrity, revision isolation and the 29/30 threshold. Three local Unity records loaded offline. Headset acceptance remains open pending launch, controls and performance verification on the university Quest 2.
