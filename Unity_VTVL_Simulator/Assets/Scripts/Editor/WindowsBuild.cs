using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class WindowsBuild
{
    // Вызов: Unity -batchmode -nographics -projectPath . -executeMethod WindowsBuild.Build
    public static void Build()
    {
        // Принудительно задаём Windows x86_64 (на Apple Silicon Unity 6 по умолчанию собирает ARM64)
        EditorUserBuildSettings.SetPlatformSettings("Standalone", "Windows", "Architecture", "x64");
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            var ubs = asm.GetType("UnityEditor.WindowsStandalone.UserBuildSettings");
            if (ubs == null) continue;
            var prop = ubs.GetProperty("architecture", BindingFlags.Public | BindingFlags.Static);
            if (prop != null && prop.CanWrite)
            {
                var x64Val = Enum.Parse(prop.PropertyType, "x64", true);
                prop.SetValue(null, x64Val);
                Debug.Log("WindowsBuild: set architecture = " + prop.GetValue(null));
            }
            break;
        }

        var opts = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/VTVL_MainFlight.unity" },
            locationPathName = "../Build/Windows/VTVL30.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log("BUILD RESULT: " + report.summary.result + " size=" + report.summary.totalSize);
        EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
    }
}
