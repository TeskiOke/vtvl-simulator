using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.IO;

namespace DSTU.VTVL.EditorTools
{
    /// <summary>
    /// Автоматически гарантирует, что при открытии проекта в редакторе Unity
    /// загружена именно главная сцена VTVL_MainFlight.unity, а не пустая бэкап-сцена.
    /// </summary>
    [InitializeOnLoad]
    public static class AutoOpenFlightScene
    {
        static AutoOpenFlightScene()
        {
            EditorApplication.delayCall += EnsureFlightSceneActive;
        }

        private static void EnsureFlightSceneActive()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            string targetScene = "Assets/Scenes/VTVL_MainFlight.unity";
            Scene current = SceneManager.GetActiveScene();

            if (string.IsNullOrEmpty(current.path) || current.path.Contains("__Backupscenes") || current.path != targetScene)
            {
                if (File.Exists(targetScene))
                {
                    EditorSceneManager.OpenScene(targetScene, OpenSceneMode.Single);
                }
            }
        }
    }
}
