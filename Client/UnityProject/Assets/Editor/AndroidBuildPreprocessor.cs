#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace IranLifeOnline.Project.Editor
{
    /// <summary>
    /// Applies repeatable Android settings during the CI build.
    /// The output is a debug-signed private-test APK, not a Play Store release.
    /// </summary>
    public sealed class AndroidBuildPreprocessor : IPreprocessBuildWithReport
    {
        public int callbackOrder => -1000;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.Android)
            {
                return;
            }

            const string scenePath = "Assets/Scenes/IsfahanPrototype.unity";
            if (!File.Exists(scenePath))
            {
                throw new BuildFailedException(
                    "The Isfahan prototype scene is missing: " + scenePath);
            }

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(scenePath, true)
            };

            PlayerSettings.companyName = "Absolute Code Studio";
            PlayerSettings.productName = "IRAN-LIFE-ONLINE";
            PlayerSettings.SetApplicationIdentifier(
                BuildTargetGroup.Android,
                "com.absolutecodestudio.iranlifeonline");
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.SetScriptingBackend(
                BuildTargetGroup.Android,
                ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel35;
            PlayerSettings.Android.targetArchitectures =
                AndroidArchitecture.ARMv7 | AndroidArchitecture.ARM64;
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.stripEngineCode = true;
        }
    }
}
#endif
