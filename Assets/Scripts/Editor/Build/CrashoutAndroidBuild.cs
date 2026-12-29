using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class CrashoutAndroidBuild
{
    [MenuItem("Build/Build Crashout APK")]
    public static void BuildApk() => BuildTo("Builds/Android/Crashout.apk", StuntCatalog.ReleaseScenes);

    static void BuildTo(string output, string[] scenes)
    {
        string path = Path.GetFullPath(output);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        bool previousBundle = EditorUserBuildSettings.buildAppBundle;
        try
        {
            EditorUserBuildSettings.buildAppBundle = false;
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                target = BuildTarget.Android,
                options = BuildOptions.CleanBuildCache | BuildOptions.CompressWithLz4HC,
                locationPathName = path
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Crashout APK build ended with {report.summary.result}.");
            Debug.Log($"Built Crashout APK at {path}");
        }
        finally
        {
            EditorUserBuildSettings.buildAppBundle = previousBundle;
        }
    }
}
