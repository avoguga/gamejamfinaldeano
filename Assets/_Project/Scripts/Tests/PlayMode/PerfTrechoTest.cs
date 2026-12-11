using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LevantaBoi.Gameplay;
using NUnit.Framework;
using Unity.Profiling;
using Unity.Profiling.LowLevel;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LevantaBoi.Tests
{
    /// <summary>ARTE (perf): roda a musica do sb 0 e, entre sb A e B, registra cada quadro acima de 30 ms com os marcadores do
    /// profiler mais caros daquele quadro (compilacao de shader, GC, ativacao, particulas...). Explicito: --filter Perf_Telhados.
    /// Saida: Docs/previa/perf_telhados.txt (quadros lentos + top marcadores).</summary>
    public class PerfTrechoTest
    {
        [UnityTest, Explicit, Timeout(300000)]
        public IEnumerator Perf_Telhados() { yield return Run(66, 92, "perf_telhados.txt"); }

#if UNITY_EDITOR
        static void Tree(StringBuilder o, int frame)
        {
            using var v = UnityEditorInternal.ProfilerDriver.GetHierarchyFrameDataView(frame, 0, UnityEditor.Profiling.HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, UnityEditor.Profiling.HierarchyFrameDataView.columnTotalTime, false);
            if (v == null || !v.valid) { o.AppendLine($"  [perfil {frame}: sem dados]"); return; }
            o.AppendLine($"  [perfil {frame}: {v.frameTimeMs:0.0} ms]");
            var kids = new List<int>();
            void Walk(int id, int depth)
            {
                if (depth > 12) return;
                v.GetItemChildren(id, kids); var mine = new List<int>(kids);
                foreach (var c in mine)
                {
                    float ms = v.GetItemColumnDataAsFloat(c, UnityEditor.Profiling.HierarchyFrameDataView.columnTotalTime);
                    if (ms < 3f) continue;
                    o.AppendLine($"  {new string(' ', depth * 2)}{ms,6:0.0}  {v.GetItemName(c)}");
                    Walk(c, depth + 1);
                }
            }
            Walk(v.GetRootItemID(), 0);
        }
#endif

        static IEnumerator Run(double a, double b, string file)
        {
            GameDirector.BeforeStart = d => { d.startSb = 0; d.autoPlay = true; d.startOnPress = false; };
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;
            var dir = Object.FindFirstObjectByType<GameDirector>();
            var handles = new List<ProfilerRecorderHandle>(); ProfilerRecorderHandle.GetAvailable(handles);
            var recs = new List<(string name, ProfilerRecorder r)>();
            foreach (var h in handles)
            {
                var d = ProfilerRecorderHandle.GetDescription(h);
                if (d.UnitType != ProfilerMarkerDataUnit.TimeNanoseconds) continue;
                if ((d.Flags & MarkerFlags.Counter) != 0) continue;
                recs.Add((d.Name, ProfilerRecorder.StartNew(d.Category, d.Name, 1)));
            }
            var sbOut = new StringBuilder(); var dts = new List<float>();
#if UNITY_EDITOR
            UnityEditorInternal.ProfilerDriver.profileEditor = false; UnityEngine.Profiling.Profiler.enabled = true; UnityEditorInternal.ProfilerDriver.enabled = true;
#endif
            float t0 = Time.realtimeSinceStartup; int gc0 = System.GC.CollectionCount(0);
            while (dir.Ctx.SbNow < b && Time.realtimeSinceStartup - t0 < 250)
            {
                yield return null;
                double sb = dir.Ctx.SbNow; float dt = Time.unscaledDeltaTime;
                if (sb < a) { gc0 = System.GC.CollectionCount(0); continue; }
                dts.Add(dt * 1000f);
                int gc = System.GC.CollectionCount(0);
                if (dt > 0.030f)
                {
                    var top = new List<(string, double)>();
                    foreach (var (n, r) in recs) { double ms = r.LastValue / 1e6; if (ms > 2.0) top.Add((n, ms)); }
                    top.Sort((x, y) => y.Item2.CompareTo(x.Item2));
                    sbOut.AppendLine($"sb {sb:0.00}  dt {dt * 1000:0.0} ms  gc0 +{gc - gc0}  frame {Time.frameCount}");
                    for (int i = 0; i < Mathf.Min(14, top.Count); i++) sbOut.AppendLine($"    {top[i].Item2,7:0.0}  {top[i].Item1}");
#if UNITY_EDITOR
                    int last = UnityEditorInternal.ProfilerDriver.lastFrameIndex;
                    for (int f = last - 2; f <= last; f++) Tree(sbOut, f);
#endif
                }
                gc0 = gc;
            }
            foreach (var (_, r) in recs) r.Dispose();
#if UNITY_EDITOR
            UnityEditorInternal.ProfilerDriver.enabled = false; UnityEngine.Profiling.Profiler.enabled = false;
#endif
            dts.Sort();
            string head = dts.Count == 0 ? "sem quadros" :
                $"quadros {dts.Count}  mediana {dts[dts.Count / 2]:0.0} ms  p95 {dts[(int)(dts.Count * 0.95f)]:0.0}  max {dts[dts.Count - 1]:0.0}  >45ms {dts.FindAll(x => x > 45).Count}  >30ms {dts.FindAll(x => x > 30).Count}";
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/previa"));
            Directory.CreateDirectory(outDir);
            File.WriteAllText(Path.Combine(outDir, file), head + "\n\n" + sbOut);
            Debug.Log("[PERF] " + head);
            GameDirector.BeforeStart = null;
        }
    }
}
