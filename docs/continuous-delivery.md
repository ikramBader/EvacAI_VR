# EvacAI lab delivery

One GitHub Actions workflow (.github/workflows/ci.yml) handles the team project. A pull request, a push to main or develop, or a v-prefixed tag runs analytics and Unity EditMode tests. The Android job calls QuestBuild.Run after both pass. The delivery job downloads that APK from the same run, verifies its signature, package, VR head tracking, ARM64 libraries and version, then packages the offline analysis API from the checked-out commit.

## Demonstrate continuous delivery

Open Actions, select CI-CD and open the run for the commit being demonstrated. Under Artifacts, download EvacAI-Delivery. The archive includes the Quest APK, workstation package, headset instructions, delivery.json and SHA256SUMS. Check the run's logs and the manifest together. A PR build uses GitHub's test merge commit. Extract the delivery archive and run `sha256sum -c SHA256SUMS` on Linux. Extract EvacAI-Analytics.zip and follow INSTRUCTIONS.md on the workstation. Keep the API on loopback. No exports, PINs, license files or private signing keys belong in the release.

## Publish from GitHub

After team approval, push a new tag on the intended commit. For APK version 1.5 use v1.5.0-rc.1 for a prerelease or v1.5.0 for a stable release. A tag triggers a fresh run. The release job only runs after validation and uploads the same verified files to GitHub Releases. A failure blocks publication. Use a new tag for a corrected build and retain the previous release.

## Device updates

The lab APK uses Unity's default debug signing. Ephemeral CI signing certificates can differ across runs and from the laptop. Compare certificateSHA256 before updating an existing installation. For a mismatch use a separate test headset or a build signed by the existing key holder. Removing the existing app risks losing local sessions. GitHub delivers files and does not install them on a headset or publish to the Meta Store.
