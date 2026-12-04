using UnityEditor;
using UnityEngine;

public static class WindowsBuild
{
    // Вызов: Unity -batchmode -quit -executeMethod WindowsBuild.Build
    public static void Build()
    {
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
