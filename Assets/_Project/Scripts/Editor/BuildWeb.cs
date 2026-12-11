using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LevantaBoi.Rhythm;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace LevantaBoi.EditorTools
{
    /// <summary>
    /// Build WebGL da fatia (para o artifact do claude.ai) em Builds/WebGL (fora do Git).
    /// - Stems: o navegador decodifica todo clipe em float32 na taxa do AudioContext (14 stems estereo de 4,5 min = ~1,4 GB).
    ///   Por isso o WebGL usa 7 stems mono pre-mixados (Audio/Web/MUSW_*.wav, 32 kHz). Durante o build o SO_Song aponta para eles;
    ///   no fim volta ao que era (no disco, byte a byte).
    /// - Sem compressao (o host serve arquivo estatico sem Content-Encoding), sem cache de dados, sem threads, WebGL2,
    ///   IL2CPP otimizado para tamanho, strip de engine. O index.html de verdade e gravado depois (Docs/webgl/index.html, via post.py).
    /// - Melhor rodar numa COPIA do projeto (o build troca o alvo para WebGL e reimporta tudo): Docs/webgl/build.sh faz a copia, pega o unity.lock e roda isto; depois Docs/webgl/post.py grava o index.html e parte arquivos maiores que 30 MiB.
    /// Batch: Unity.exe -batchmode -quit -buildTarget WebGL -projectPath ... -executeMethod LevantaBoi.EditorTools.BuildWeb.Build [-lbwebout pasta]
    /// </summary>
    public static class BuildWeb
    {
        const string Scene = "Assets/_Project/Scenes/Fatia.unity";
        const string SongPath = "Assets/_Project/ScriptableObjects/Fatia/SO_Song.asset";
        const string WebAudio = "Assets/_Project/Audio/Web";

        /// <summary>stem web -> stems originais somados nele (premix feito por Docs/webgl/premix.py).</summary>
        public static readonly Dictionary<string, string[]> Groups = new()
        {
            { "alfaias", new[] { "alfaias", "boi", "apitoBanda", "fx", "amb" } },
            { "base", new[] { "caixas", "base", "coro" } },
            { "guia", new[] { "guia" } }, { "agbe", new[] { "agbe" } }, { "gongue", new[] { "gongue" } },
            { "sanfona8va", new[] { "sanfona8va" } }, { "baqueVirado", new[] { "baqueVirado", "coroFever" } },
        };

        [MenuItem("LevantaBoi/Build WebGL da Fatia (artifact)")]
        public static void Build()
        {
            string outDir = Arg("-lbwebout") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../Builds/WebGL"));
            var origTarget = EditorUserBuildSettings.activeBuildTarget;
            var origGroup = BuildPipeline.GetBuildTargetGroup(origTarget);
            string songFull = Path.GetFullPath(SongPath);
            byte[] songBackup = File.ReadAllBytes(songFull);
            bool ok = false;
            try
            {
                ConfigureWebClips();
                SwapStems();
                ConfigurePlayer();
                if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
                Directory.CreateDirectory(outDir);
                var opt = new BuildPlayerOptions
                {
                    scenes = new[] { Scene },
                    locationPathName = outDir,
                    target = BuildTarget.WebGL,
                    targetGroup = BuildTargetGroup.WebGL,
                    options = BuildOptions.None,
                };
                var r = BuildPipeline.BuildPlayer(opt);
                var s = r.summary;
                Debug.Log($"[BuildWeb] {s.result} em {s.totalTime.TotalSeconds:0}s, {s.totalSize / (1024 * 1024)} MB, erros={s.totalErrors} avisos={s.totalWarnings} -> {outDir}");
                foreach (var f in Directory.GetFiles(outDir, "*", SearchOption.AllDirectories))
                    Debug.Log($"[BuildWeb] {new FileInfo(f).Length / 1024.0 / 1024.0,8:0.00} MB  {f.Substring(outDir.Length + 1)}");
                ok = s.result == BuildResult.Succeeded;
            }
            catch (Exception e) { Debug.LogException(e); }
            finally
            {
                // o SO_Song volta ao que era (memoria e disco)
                File.WriteAllBytes(songFull, songBackup);
                AssetDatabase.ImportAsset(SongPath, ImportAssetOptions.ForceUpdate);
                if (origTarget != BuildTarget.WebGL && Application.isBatchMode) EditorUserBuildSettings.SwitchActiveBuildTarget(origGroup, origTarget);
            }
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }

        /// <summary>Stems web: descomprimidos ao carregar (o Chrome decodifica tudo mesmo), AAC no build, mono.</summary>
        static void ConfigureWebClips()
        {
            foreach (var id in Groups.Keys)
            {
                string p = $"{WebAudio}/MUSW_{id}.wav";
                var imp = AssetImporter.GetAtPath(p) as AudioImporter;
                if (!imp) throw new Exception("[BuildWeb] falta " + p + " (rode Docs/webgl/premix.py)");
                var ss = imp.defaultSampleSettings;
                bool dirty = ss.loadType != AudioClipLoadType.DecompressOnLoad || Math.Abs(ss.quality - 0.4f) > 1e-3f || !imp.forceToMono || ss.compressionFormat != AudioCompressionFormat.Vorbis;
                ss.loadType = AudioClipLoadType.DecompressOnLoad; ss.compressionFormat = AudioCompressionFormat.Vorbis; ss.quality = 0.4f;
                ss.preloadAudioData = true;   // taxa: fica a do .meta (override 24/32 kHz por stem, so encolhe o download)
                imp.defaultSampleSettings = ss; imp.forceToMono = true; imp.loadInBackground = false;
                var so = new SerializedObject(imp); var norm = so.FindProperty("m_Normalize");   // normalizar mudaria o balanco do premix
                if (norm != null && norm.boolValue) { norm.boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); dirty = true; }
                if (dirty) imp.SaveAndReimport();
            }
        }

        static void SwapStems()
        {
            var song = AssetDatabase.LoadAssetAtPath<SongDataSO>(SongPath);
            var keep = new List<StemDef>();
            foreach (var kv in Groups)
            {
                var orig = song.stems.FirstOrDefault(x => x.id == kv.Key) ?? throw new Exception("[BuildWeb] SO_Song sem stem " + kv.Key);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{WebAudio}/MUSW_{kv.Key}.wav");
                keep.Add(new StemDef
                {
                    id = orig.id, file = $"Web/MUSW_{kv.Key}.wav", mixerGroup = orig.mixerGroup, clip = clip,
                    chainMin = orig.chainMin, fever = orig.fever, duckOnHand = orig.duckOnHand, chainSections = new List<string>(orig.chainSections),
                });
                Debug.Log($"[BuildWeb] stem {kv.Key} <- {string.Join("+", kv.Value)} ({clip.length:0.0}s, {clip.channels} canal, {clip.frequency} Hz)");
            }
            song.stems = keep;
            EditorUtility.SetDirty(song);
            AssetDatabase.SaveAssets();
        }

        static void ConfigurePlayer()
        {
            var nt = NamedBuildTarget.WebGL;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.dataCaching = false;
            PlayerSettings.WebGL.threadsSupport = false;
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.template = "APPLICATION:Minimal";
            PlayerSettings.WebGL.powerPreference = WebGLPowerPreference.HighPerformance;
            PlayerSettings.SetScriptingBackend(nt, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetIl2CppCodeGeneration(nt, Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.SetIl2CppCompilerConfiguration(nt, Il2CppCompilerConfiguration.Release);
            PlayerSettings.SetManagedStrippingLevel(nt, ManagedStrippingLevel.Low);
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.WebGL, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.WebGL, new[] { GraphicsDeviceType.OpenGLES3 });
            // WebGL usa o mesmo nivel de qualidade do Windows (PC: o renderer com o PSX)
            SetWebGLQuality("PC");
            // UnityEditor.WebGL.UserBuildSettings.codeOptimization = DiskSize (por reflexao: o assembly so existe com o modulo WebGL)
            var t = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("UnityEditor.WebGL.UserBuildSettings")).FirstOrDefault(x => x != null);
            var p = t?.GetProperty("codeOptimization", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (p != null) { p.SetValue(null, Enum.Parse(p.PropertyType, "DiskSize")); Debug.Log("[BuildWeb] codeOptimization = " + p.GetValue(null)); }
            else Debug.LogWarning("[BuildWeb] UserBuildSettings.codeOptimization nao achado");
            AssetDatabase.SaveAssets();
        }

        static void SetWebGLQuality(string levelName)
        {
            int level = Array.IndexOf(QualitySettings.names, levelName);
            if (level < 0) { Debug.LogWarning("[BuildWeb] sem nivel de qualidade " + levelName); return; }
            var qs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset").FirstOrDefault();
            if (!qs) return;
            var so = new SerializedObject(qs);
            var map = so.FindProperty("m_PerPlatformDefaultQuality");
            if (map == null || !map.isArray) { Debug.LogWarning("[BuildWeb] m_PerPlatformDefaultQuality nao achado"); return; }
            for (int i = 0; i < map.arraySize; i++)
            {
                var e = map.GetArrayElementAtIndex(i);
                if (e.FindPropertyRelative("first")?.stringValue == "WebGL") { e.FindPropertyRelative("second").intValue = level; so.ApplyModifiedPropertiesWithoutUndo(); Debug.Log($"[BuildWeb] WebGL qualidade = {levelName} ({level})"); return; }
            }
            Debug.LogWarning("[BuildWeb] WebGL nao esta no m_PerPlatformDefaultQuality");
        }
    }
}
