# Meta Quest setup

1. Enable Developer Mode (Meta Horizon app -> Devices -> Developer Mode).
2. Unity: Build Settings -> Android, Texture compression ASTC, Min API 29+, IL2CPP + ARM64.
3. Run EvacAI > Configure Android OpenXR. Check XR Plugin Management -> Android -> OpenXR; enable Meta Quest Support feature group.
4. Build & Run via USB, or `adb install -r EvacAI.apk`.
5. Pull logs: `adb pull /sdcard/Android/data/<bundle.id>/files/EvacAI/sessions analytics/data/raw/`

## Quest 2 movement check (lab build 1.3)

Use the standalone EvacAI VR app. The waiting screen shows the installed version. Movement is locked until the countdown starts. If no scenario is selected, the authorized researcher opens A, signs in, selects a saved scenario or creates one and presses B to hand over. Press and release the right trigger to start as a guest.

With the left stick centered, look along an open corridor. Push forward for a one-metre teleport, release to center, then pull back to return. Holding the stick should produce only one step. Check that walls and enabled obstacles block movement. The right stick turns, and aiming the right controller at a green floor target and squeezing the trigger still teleports. Verify the saved route after reaching an exit. Record the result separately from the simulated PlayMode checks.

## Reading results on Quest 2 (1.4)

Check the countdown above the line of sight. On completing a trial or timing out, YOUR RESULTS should appear centered against a dark background. Confirm that the result remains visible when the trigger is pressed. Read the outcome, exit, time, distance, efficiency and route endpoints. The saved JSON retains all samples. Press and release B on the right controller to clear the summary before handing over the headset.
