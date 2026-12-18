using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NeonClash.EditorTools
{
    public static class BuildScript
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("NeonClash/Setup Scene")]
        public static void SetupScene()
        {
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 270f;
            cam.transform.position = new Vector3(480f, 270f, -10f);
            cam.backgroundColor = new Color(0.08f, 0.04f, 0.07f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            var mainGo = new GameObject("Main");
            mainGo.AddComponent<Main>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log("NEONCLASH_SCENE_OK");
        }

        public static void ConfigurePlayer()
        {
            string home = System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile);
            UnityEditor.Android.AndroidExternalToolsSettings.sdkRootPath = home + "/workspace/godot-build/android-sdk";
            UnityEditor.Android.AndroidExternalToolsSettings.ndkRootPath = home + "/workspace/unity-setup/ndk/android-ndk-r23b";
            UnityEditor.Android.AndroidExternalToolsSettings.jdkRootPath = home + "/workspace/unity-setup/jdk11";
            PlayerSettings.companyName = "Salman";
            PlayerSettings.productName = "FLASH WARRIORS";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.salman.neonclash");
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.bundleVersion = "4.3";
            PlayerSettings.Android.bundleVersionCode = 7;
            PlayerSettings.Android.useCustomKeystore = false;
        }

        [MenuItem("NeonClash/Build Android APK")]
        public static void BuildAndroid()
        {
            ArtImportScript.ApplyImportSettings();
            SetupScene();
            ConfigurePlayer();
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../neon-clash-android"));
            Directory.CreateDirectory(outDir);
            string apk = Path.Combine(outDir, "NEON-CLASH-Unity-v3.0.apk");
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = apk,
                target = BuildTarget.Android,
                options = BuildOptions.Development,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log("NEONCLASH_BUILD_RESULT " + report.summary.result + " size=" + report.summary.totalSize);
            if (report.summary.result != BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }

        public static void BuildAndroidFromCli()
        {
            BuildAndroid();
            EditorApplication.Exit(0);
        }
    }
}
