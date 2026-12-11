using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LevantaBoi.CameraSystem;
using LevantaBoi.Core;
using LevantaBoi.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LevantaBoi.Tests
{
    /// <summary>
    /// CAMERA (REV_CAMERA): registra a camera quadro a quadro na musica inteira (piloto e bot humano 10%) num CSV:
    /// posicao, frente, cima, FOV, modo/chave do CameraRig, Tonho/Boi, posicao do Tonho na tela, distancia ao ator e ao
    /// cenario mais perto, hitstop, pausa. A analise (saltos, tremidas, FOV que pula, lente dentro de malha) e feita fora
    /// (Tools~/camera/camlog.py). Tiras de quadros seguidos: CAMLOG_STRIPS="sb[:n],sb[:n]" salva n quadros a partir do sb.
    /// Janela: CAMLOG_START / CAMLOG_END; pausa: CAMLOG_PAUSE="sb,sb" (1 s de pausa em cada).
    /// </summary>
    public class CameraLogTest
    {
        static string OutDir()
        {
            var d = Environment.GetEnvironmentVariable("CAMLOG_DIR");
            if (string.IsNullOrEmpty(d)) d = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "camlog"));
            Directory.CreateDirectory(d); return d;
        }

        static double Env(string k, double def)
        {
            var s = Environment.GetEnvironmentVariable(k);
            return !string.IsNullOrEmpty(s) && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : def;
        }

        static List<double> EnvList(string k)
        {
            var l = new List<double>(); var s = Environment.GetEnvironmentVariable(k);
            if (string.IsNullOrEmpty(s)) return l;
            foreach (var p in s.Split(',')) if (double.TryParse(p.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) l.Add(v);
            return l;
        }

        /// <summary>Roda depois do CameraRig (500): le a pose final do quadro.</summary>
        [DefaultExecutionOrder(1000)]
        sealed class CamLogger : MonoBehaviour
        {
            public GameDirector dir; public CameraRig rig; public Camera cam;
            public StringBuilder sb = new();
            public string stripDir; public List<(double sb, int n)> strips = new();
            System.Reflection.FieldInfo fId, fBlend;
            Renderer[] actors = Array.Empty<Renderer>();
            int frame, stripLeft = 0, stripIdx = -1; double lastSb = double.NaN; string pendingShot;
            static readonly CultureInfo IC = CultureInfo.InvariantCulture;

            public void Init()
            {
                fId = typeof(CameraRig).GetField("lastId", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                RefreshRenderers();
                sb.AppendLine("f,t,dt,sb,tb,phase,mode,key,px,py,pz,fx,fy,fz,ux,uy,uz,fov,tx,ty,tz,bx,by,bz,svx,svy,svz,dAct,act,dScn,scn,hit,paused,sun");
            }

            // malhas estaticas (cenario, povo assado): triangulos num hash espacial de celulas de 2 u; a distancia da lente e
            // ponto-triangulo de verdade (as caixas dos blocos de cenario e do povo assado cobrem a roda inteira)
            const float Cell = 2f;
            readonly Dictionary<Vector3Int, List<int>> grid = new();
            readonly List<Vector3> tv = new(); readonly List<string> tName = new(); readonly List<int> tOwner = new();
            readonly List<Renderer> oR = new(); readonly List<Matrix4x4> oM = new();
            readonly HashSet<int> seenMesh = new();
            public int unreadable;

            void RefreshRenderers()
            {
                var a = new List<Renderer>();
                foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
                    if (r is SkinnedMeshRenderer) { a.Add(r); continue; }
                    var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
                    if (!seenMesh.Add(r.GetInstanceID())) continue;
                    if (!r.gameObject.isStatic && IsActor(r.transform) && r.bounds.size.magnitude < 8) { rigid.Add(r); continue; }   // atores rigidos (Boi)
                    var m = mf.sharedMesh; if (!m.isReadable) { unreadable++; continue; }
                    var vs = m.vertices; var tris = m.triangles; var M = r.transform.localToWorldMatrix; int owner = tName.Count; tName.Add(Path(r.transform)); oR.Add(r); oM.Add(M);
                    for (int i = 0; i + 2 < tris.Length; i += 3)
                    {
                        Vector3 p0 = M.MultiplyPoint3x4(vs[tris[i]]), p1 = M.MultiplyPoint3x4(vs[tris[i + 1]]), p2 = M.MultiplyPoint3x4(vs[tris[i + 2]]);
                        var mn = Vector3.Min(p0, Vector3.Min(p1, p2)); var mx = Vector3.Max(p0, Vector3.Max(p1, p2));
                        if ((mx - mn).magnitude > 40) continue;   // chao/ceu gigantes
                        int id = tv.Count / 3; tv.Add(p0); tv.Add(p1); tv.Add(p2); tOwner.Add(owner);
                        var c0 = Vector3Int.FloorToInt(mn / Cell); var c1 = Vector3Int.FloorToInt(mx / Cell);
                        for (int x = c0.x; x <= c1.x; x++) for (int y = c0.y; y <= c1.y; y++) for (int z = c0.z; z <= c1.z; z++)
                        { var k = new Vector3Int(x, y, z); if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<int>(); l.Add(id); }
                    }
                }
                a.AddRange(rigid); actors = a.ToArray();
            }
            readonly List<Renderer> rigid = new();

            (float d, string who) NearestTri(Vector3 p)
            {
                float best = 99; int bo = -1; var c = Vector3Int.FloorToInt(p / Cell);
                // dono visivel e parado (o horizonte segue a camera; o QTE esconde a camada do cenario; a guarda da lente esconde aderecos)
                bool Vis(int o) { var r = oR[o]; return r && r.enabled && !r.forceRenderingOff && r.gameObject.activeInHierarchy && (cam.cullingMask & (1 << r.gameObject.layer)) != 0 && r.transform.localToWorldMatrix == oM[o]; }
                var vis = new Dictionary<int, bool>();
                for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++)
                {
                    if (!grid.TryGetValue(c + new Vector3Int(x, y, z), out var l)) continue;
                    foreach (int id in l) { int o = tOwner[id]; if (!vis.TryGetValue(o, out var ok)) vis[o] = ok = Vis(o); if (!ok) continue; float d = (ClosestOnTri(p, tv[id * 3], tv[id * 3 + 1], tv[id * 3 + 2]) - p).magnitude; if (d < best) { best = d; bo = tOwner[id]; } }
                }
                return (best, bo >= 0 ? tName[bo] : "");
            }

            static Vector3 ClosestOnTri(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
            {   // Ericson, Real-Time Collision Detection 5.1.5
                Vector3 ab = b - a, ac = c - a, ap = p - a; float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
                if (d1 <= 0 && d2 <= 0) return a;
                Vector3 bp = p - b; float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
                if (d3 >= 0 && d4 <= d3) return b;
                float vc = d1 * d4 - d3 * d2; if (vc <= 0 && d1 >= 0 && d3 <= 0) return a + ab * (d1 / (d1 - d3));
                Vector3 cp = p - c; float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
                if (d6 >= 0 && d5 <= d6) return c;
                float vb = d5 * d2 - d1 * d6; if (vb <= 0 && d2 >= 0 && d6 <= 0) return a + ac * (d2 / (d2 - d6));
                float va = d3 * d6 - d5 * d4; if (va <= 0 && (d4 - d3) >= 0 && (d5 - d6) >= 0) return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
                float den = 1 / (va + vb + vc); return a + ab * (vb * den) + ac * (vc * den);
            }

            static bool IsActor(Transform t)
            {
                for (; t != null; t = t.parent) { var n = t.name; if (n.StartsWith("Tonho") || n.StartsWith("Boi") || n.StartsWith("Mascarado") || n.StartsWith("Zefa") || n.StartsWith("Povo")) return true; }
                return false;
            }

            static string Path(Transform t) { var p = t.name; int k = 0; for (var q = t.parent; q != null && k < 2; q = q.parent, k++) p = q.name + "/" + p; return p.Replace(',', ';'); }

            void LateUpdate()
            {
                if (!dir || !cam || dir.Ctx == null) return;
                // o RT guarda o render do quadro anterior: a tira salva aqui e a pose do quadro f-1
                if (pendingShot != null) { SliceCaptureTest.Save(pendingShot); pendingShot = null; }
                if ((frame & 1023) == 0) RefreshRenderers();
                var st = Services.Get<StageContext>();
                var t = cam.transform; var p = t.position;
                double sbNow = dir.Ctx.SbNow;
                // ator e cenario mais perto da lente (caixa)
                float dA = 99, dS = 99; string nA = "", nS = "";
                foreach (var r in actors) { if (!r || !r.enabled || !r.gameObject.activeInHierarchy) continue; float d = Mathf.Sqrt(r.bounds.SqrDistance(p)); if (d < dA) { dA = d; nA = r.name; } }
                if (dA < 99) foreach (var r in actors) if (r && r.name == nA) { nA = Path(r.transform); break; }
                (dS, nS) = NearestTri(p);
                var subj = st != null ? st.playerPos + Vector3.up * (1.1f - st.jumpY * 0.7f) : Vector3.zero;
                var sv = cam.WorldToViewportPoint(subj);
                var f = t.forward; var u = t.up;
                string key = fId?.GetValue(rig) as string ?? "";
                bool sun = false;
                sb.Append(frame).Append(',').Append(Time.realtimeSinceStartup.ToString("0.0000", IC)).Append(',').Append(Time.unscaledDeltaTime.ToString("0.0000", IC)).Append(',')
                  .Append(sbNow.ToString("0.0000", IC)).Append(',').Append(st != null ? st.tb.ToString("0.0000", IC) : "0").Append(',')
                  .Append(dir.Mode).Append(',').Append(rig ? rig.CurrentMode : "").Append(',').Append(key.Replace(',', ';')).Append(',')
                  .Append(V(p)).Append(',').Append(V(f)).Append(',').Append(V(u)).Append(',').Append(cam.fieldOfView.ToString("0.000", IC)).Append(',')
                  .Append(V(st != null ? st.tonPos : Vector3.zero)).Append(',').Append(V(st != null ? st.boiPos : Vector3.zero)).Append(',').Append(V(sv)).Append(',')
                  .Append(dA.ToString("0.000", IC)).Append(',').Append(nA.Replace(',', ';')).Append(',').Append(dS.ToString("0.000", IC)).Append(',').Append(nS).Append(',')
                  .Append(HitStop.Active ? 1 : 0).Append(',').Append(dir.Paused ? 1 : 0).Append(',').Append(sun ? 1 : 0).AppendLine();
                // tiras
                if (stripLeft <= 0) for (int i = 0; i < strips.Count; i++)
                    { if (i > stripIdx && sbNow >= strips[i].sb && (double.IsNaN(lastSb) || lastSb < strips[i].sb + 0.5)) { stripIdx = i; stripLeft = strips[i].n; break; } }
                if (stripLeft > 0 && stripDir != null)
                {
                    pendingShot = System.IO.Path.Combine(stripDir, $"s{strips[stripIdx].sb:000.0}_f{frame:000000}.png".Replace(',', '_'));
                    stripLeft--;
                }
                lastSb = sbNow; frame++;
            }

            static string V(Vector3 v) => v.x.ToString("0.0000", IC) + "," + v.y.ToString("0.0000", IC) + "," + v.z.ToString("0.0000", IC);
        }

        static IEnumerator Run(string tag, double startSb, double untilSb, float miss, float maxSec)
        {
            startSb = Env("CAMLOG_START", startSb); untilSb = Env("CAMLOG_END", untilSb);
            var pauses = EnvList("CAMLOG_PAUSE");
            miss = (float)Env("CAMLOG_MISS", miss); double jumpAt = Env("CAMLOG_JUMP", double.NaN);   // erro do bot; JumpToFight (pulo para a roda) no sb
            GameDirector.BeforeStart = d =>
            {
                d.startSb = startSb; d.autoPlay = true; d.startOnPress = false; d.autoMiss = miss; d.autoSd = miss > 0 ? 0.035 : 0;
            };
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;
            var dir = UnityEngine.Object.FindFirstObjectByType<GameDirector>();
            var rig = UnityEngine.Object.FindFirstObjectByType<CameraRig>();
            Assert.IsNotNull(dir); Assert.IsNotNull(rig);
            var lg = new GameObject("CamLogger").AddComponent<CamLogger>();
            lg.dir = dir; lg.rig = rig; lg.cam = rig.cam ? rig.cam : Camera.main;
            var stripsEnv = Environment.GetEnvironmentVariable("CAMLOG_STRIPS");
            if (!string.IsNullOrEmpty(stripsEnv))
            {
                lg.stripDir = Path.Combine(OutDir(), "strips_" + tag + (Environment.GetEnvironmentVariable("CAMLOG_SUFFIX") ?? ""));
                Directory.CreateDirectory(lg.stripDir);
                foreach (var s in stripsEnv.Split(','))
                {
                    var q = s.Split(':');
                    lg.strips.Add((double.Parse(q[0], CultureInfo.InvariantCulture), q.Length > 1 ? int.Parse(q[1]) : 24));
                }
                lg.strips.Sort((a, b) => a.sb.CompareTo(b.sb));
            }
            lg.Init();
            float t0 = Time.realtimeSinceStartup; int pi = 0; double resultsAt = -1;
            while (Time.realtimeSinceStartup - t0 < maxSec)
            {
                if (dir.Mode == GamePhase.Results) { if (resultsAt < 0) resultsAt = Time.realtimeSinceStartup; else if (Time.realtimeSinceStartup - resultsAt > 2.5) break; }
                else if (dir.Ctx.SbNow >= untilSb) break;
                if (!double.IsNaN(jumpAt) && dir.Ctx.SbNow >= jumpAt) { dir.JumpToFight(); jumpAt = double.NaN; }
                if (pi < pauses.Count && dir.Ctx.SbNow >= pauses[pi])
                {
                    dir.PauseGame(); float tp = Time.realtimeSinceStartup;
                    while (Time.realtimeSinceStartup - tp < 1f) yield return null;
                    dir.Resume(); pi++;
                }
                yield return null;
            }
            GameDirector.BeforeStart = null;
            var file = Path.Combine(OutDir(), $"camlog_{tag}{Environment.GetEnvironmentVariable("CAMLOG_SUFFIX") ?? ""}.csv");
            File.WriteAllText(file, lg.sb.ToString());
            Debug.Log($"[CamLog] {tag}: {file} sb={dir.Ctx.SbNow:0.0} modo={dir.Mode}");
        }

        [UnityTest, Explicit, Timeout(480000)] public IEnumerator CamLog_Piloto() { yield return Run("piloto", 0, 460, 0, 420); }
        [UnityTest, Explicit, Timeout(480000)] public IEnumerator CamLog_Humano10() { yield return Run("humano10", 0, 460, 0.10f, 420); }
        /// <summary>Janela curta (CAMLOG_START/END, padrao 0-30) para tiras e pausas.</summary>
        [UnityTest, Explicit, Timeout(480000)] public IEnumerator CamLog_Janela() { yield return Run("janela", 0, 30, 0, 420); }
    }
}
