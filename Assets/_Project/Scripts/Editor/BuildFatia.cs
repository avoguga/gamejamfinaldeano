using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LevantaBoi.EditorTools
{
    /// <summary>
    /// Build Windows da fatia em Builds/Windows/LEVANTA_BOI.exe (pasta no .gitignore). So a cena Fatia entra.
    /// Batch: Unity.exe -batchmode -quit -projectPath ... -executeMethod LevantaBoi.EditorTools.BuildFatia.Windows
    /// </summary>
    public static class BuildFatia
    {
        const string Scene = "Assets/_Project/Scenes/Fatia.unity";

        [MenuItem("LevantaBoi/Build Windows da Fatia")]
        public static void Windows()
        {
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Builds/Windows"));
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            Directory.CreateDirectory(outDir);
            var opt = new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                locationPathName = Path.Combine(outDir, "LEVANTA_BOI.exe"),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };
            var r = BuildPipeline.BuildPlayer(opt);
            var s = r.summary;
            Debug.Log($"[Build] {s.result} em {s.totalTime.TotalSeconds:0}s, {s.totalSize / (1024 * 1024)} MB, erros={s.totalErrors} avisos={s.totalWarnings} -> {opt.locationPathName}");
            if (Application.isBatchMode && s.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
