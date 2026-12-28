# Android client build

The Android app is built from the Unity project at [Client/UnityProject](../Client/UnityProject), which consumes the reusable runtime package at [Client/Unity](../Client/Unity).

Use the [GitHub Actions APK build guide](../Docs/ANDROID_CI_BUILD_FA.md). The `Unity Android APK` workflow runs project validation on related pushes and pull requests. After the Unity Personal license secrets are configured, it builds a private-test APK and publishes it as a 14-day Actions artifact.

The APK is built with ARMv7 and ARM64 support and Android API 26 minimum. The initial scene is a greybox integration shell, not the finished Isfahan art pass. A server URL must be configured using the repository Actions variable `GAME_SERVER_URL` for online login to work.

Do not commit Unity credentials, license files, signing keystores, passwords, or proprietary game assets.
