# Build guide

ChroMapper is developed with Unity **2021.3.45f1** in C#.

This GitHub repository comes with the assets and scripts you need to easily open it up in Unity, no dependency bullshit required.

## Development Environment Setup
* Clone the project from GitHub to your local work folder.
* Download and install [Unity Hub](https://unity3d.com/get-unity/download).
* Activate your license within Unity Hub. Most people should be eligible for a free Personal license.
* Use Unity's [build archive](https://unity.com/releases/editor/archive) to locate and install ChroMapper's version of Unity (see above).
* Add the project in the "Projects" section. Select your main folder you cloned from GitHub.
* Open the project. Project dependencies should download automatically.

## Running the project
* Select "File" -> "Build and Run" within Unity.
  * It is recommended to always build with Mono; building with IL2CPP will cause issues in areas that utilize [Harmony](https://github.com/pardeike/Harmony) patches, including post processing and input.
* Most errors, including "Missing Project ID" and "Discord RPC error", can be ignored.

## Building an Android ARM64 APK
* Install Android Build Support for Unity **2021.3.45f1**, including the Android SDK & NDK and OpenJDK modules.
* In Unity, select **ChroMapper -> Build -> Android ARM64 APK**.
* The APK is written to `Build/ChroMapper-Android-ARM64.apk`.

This configures an ARM64 Android build and enables the Unity OpenXR loader, Meta Quest support, and Oculus Touch controller profile. The project uses Unity OpenXR **1.15.1** and XR Plug-in Management **4.4.0**, compatible with Unity 2021.3. On Quest, the runtime tracks the headset, places existing screen-space menus on a floating panel, and uses Touch-controller trigger rays for UI clicks and drags. This is an initial interaction layer, not a fully adapted VR editor: text entry, comfortable map navigation, and headset validation are still outstanding.

### Cloud build without a local computer
1. If `UNITY_LICENSE` is not set yet, open **Actions -> Request Unity License -> Run workflow** and download the `Unity-Activation-Request` artifact when it completes.
2. In Quest Firefox, sign in at [Unity's manual license activation page](https://license.unity3d.com/manual), upload the `.alf`, select Unity Personal if eligible, and download the resulting `.ulf`.
3. In this GitHub repository, open **Settings -> Secrets and variables -> Actions**, create a repository secret named `UNITY_LICENSE`, and paste in the full contents of the `.ulf` file.
4. Run **Actions -> Build Android ARM64 APK -> Run workflow** and download the APK artifact.

The activation request workflow runs Unity in GitHub Actions; a computer with Unity Hub is not needed. Unity account access and acceptance of Unity's license terms are still required.

### Cloud build prerequisites
* Push the project, `.github/workflows/android-apk.yml`, and `.github/workflows/unity-license-request.yml` to GitHub.
* Ensure the repository has a valid `UNITY_LICENSE` secret as described above.
* Download the `ChroMapper-Android-ARM64` artifact from the completed build workflow.

The cloud build still requires a valid Unity license. It produces an Android ARM64 APK; it does not yet produce a complete Quest VR editor.

## Contributing
Please follow the [Contributing guidelines](CONTRIBUTING.md) as you are making contributions to ChroMapper.
