using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class CrashoutWebBuild
{
    [MenuItem("Build/Build Crashout Web")]
    public static void Build()
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
            throw new InvalidOperationException("Install Web Build Support for this editor in Unity Hub.");

        string output = Path.GetFullPath("Builds/WebGL");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/MainMenu.unity", "Assets/Bowling.unity", "Assets/HighJump.unity", "Assets/LongJump.unity", "Assets/RingOfFire.unity", "Assets/Darts.unity", "Assets/Football.unity", "Assets/FreeFall.unity" },
            locationPathName = output,
            target = BuildTarget.WebGL
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException($"Web build ended with {report.summary.result}.");

        Debug.Log($"Built Crashout Web at {output}");
    }
}
