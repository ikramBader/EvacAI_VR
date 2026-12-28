# Meta Quest setup

1. Enable Developer Mode (Meta Horizon app -> Devices -> Developer Mode).
2. Unity: Build Settings -> Android, Texture compression ASTC, Min API 29+, IL2CPP + ARM64.
3. Run EvacAI > Configure Android OpenXR. Check XR Plugin Management -> Android -> OpenXR; enable Meta Quest Support feature group.
4. Build & Run via USB, or `adb install -r EvacAI.apk`.
5. Pull logs: `adb pull /sdcard/Android/data/<bundle.id>/files/EvacAI/sessions analytics/data/raw/`
