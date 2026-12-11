using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LevantaBoi.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LevantaBoi.Tests
{
    /// <summary>
    /// BOI-ARTE: auditoria do Boi EM JOGO (piloto automatico, tempo real). Por secao: sequencias de quadros consecutivos
    /// (visao do jogo + close fixo no Boi, grade 4x3) e metricas por quadro (chao, Tonho/povo atravessando, saltos de
    /// pose, fitas explodindo, camera dentro do Boi). Saida em Docs/previa/boi_arte. Explicito: --filter BoiArte_.
    /// </summary>
    public class BoiArteTest
    {
        const int Tiles = 12, Cols = 4, Every = 2;

        sealed class Part { public Transform t; public Vector3[] pts; }

        sealed class Probe
        {
            public readonly StringBuilder log = new();
            public readonly Dictionary<string, int> count = new();
            public readonly Dictionary<string, string> first = new();
            public float minFloor = 9, maxTonInside, minCam = 99, maxRibbon;
            public void Flag(string kind, string msg)
            {
                count[kind] = (count.TryGetValue(kind, out var n) ? n : 0) + 1;
                if (!first.ContainsKey(kind)) first[kind] = msg;
                if (count[kind] <= 40) log.AppendLine(msg);
            }
        }

        static readonly string[] Bones = { "rig", "body", "neck", "neck2", "head", "jaw", "skirtG", "dancer_thL", "dancer_shL", "dancer_thR", "dancer_shR", "tailRibbon.012" };

        static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Docs", "previa", "boi_arte"));

        static T F<T>(object o, string name)
        {
            var f = o.GetType().GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            return f != null ? (T)f.GetValue(o) : default;
        }

        static List<Part> Parts(Transform boi)
        {
            var list = new List<Part>();
            var vis = boi.Find("Visual"); if (!vis) return list;
            foreach (var mf in vis.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = mf.sharedMesh; if (!m) continue;
                Vector3[] pts;
                if (m.isReadable && m.vertexCount > 0) pts = m.vertices;
                else { var b = m.bounds; pts = new Vector3[8]; for (int i = 0; i < 8; i++) pts[i] = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z); }
                list.Add(new Part { t = mf.transform, pts = pts });
            }
            return list;
        }

        static Texture2D Grab(Camera cam, bool hud)
        {
            var rt = cam.targetTexture; if (!rt) return null;
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var img = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            img.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); img.Apply();
            RenderTexture.active = prev;
            if (hud)
            {
                var hudGo = GameObject.Find("HUD");
                if (hudGo) foreach (var ri in hudGo.GetComponentsInChildren<RawImage>())
                        if (ri.texture is Texture2D t && t.width == rt.width && t.height == rt.height && t.isReadable)
                        {
                            var a = img.GetPixels32(); var b = t.GetPixels32();
                            for (int i = 0; i < a.Length; i++) a[i] = Color32.Lerp(a[i], b[i], b[i].a / 255f);
                            img.SetPixels32(a); img.Apply(); break;
                        }
            }
            return img;
        }

        static void Blit(Texture2D grid, Texture2D tile, int idx)
        {
            if (!tile) return;
            int w = tile.width, h = tile.height, cx = idx % Cols, cy = idx / Cols;
            int rows = grid.height / h;
            grid.SetPixels32(cx * w, (rows - 1 - cy) * h, w, h, tile.GetPixels32());
            // marcador do quadro (canto): 1 risco por quadro, para ler a ordem
            for (int k = 0; k <= idx; k++) for (int y = 0; y < 3; y++) grid.SetPixel(cx * w + 2 + k * 3, (rows - 1 - cy) * h + h - 3 - y, Color.white);
            Object.Destroy(tile);
        }

        static IEnumerator Run(string tag, double startSb, double untilSb, double[] seqAt, float maxSec)
        {
            GameDirector.BeforeStart = d => { d.startSb = startSb; d.autoPlay = true; d.startOnPress = false; };
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;
            var dir = Object.FindFirstObjectByType<GameDirector>();
            Assert.IsNotNull(dir);
            Directory.CreateDirectory(OutDir);
            ActorRig boi = null, ton = null; var povo = new List<Transform>();
            foreach (var ar in Object.FindObjectsByType<ActorRig>(FindObjectsSortMode.None))
            {
                if (ar.kind == ActorRig.Kind.Boi) boi = ar; else if (ar.kind == ActorRig.Kind.Tonho) ton = ar; else if (ar.kind == ActorRig.Kind.Povo) povo.Add(ar.transform);
            }
            Assert.IsNotNull(boi, "Boi"); Assert.IsNotNull(ton, "Tonho");
            yield return null;
            var pr = new Probe();
            var parts = Parts(boi.transform);
            var bones = new Dictionary<string, Transform>();
            foreach (var t in boi.GetComponentsInChildren<Transform>(true)) if (System.Array.IndexOf(Bones, t.name) >= 0 && !bones.ContainsKey(t.name)) bones[t.name] = t;
            var lastRot = new Dictionary<string, Quaternion>(); var lastPos = new Dictionary<string, Vector3>();
            Vector3 lastRoot = boi.transform.position; Quaternion lastRootR = boi.transform.rotation; bool hasLast = false;
            string lastMove = "";
            MeshFilter fitas = boi.transform.Find("Fitas")?.GetComponent<MeshFilter>();
            var fv = new List<Vector3>();
            pr.log.AppendLine($"[{tag}] partes={parts.Count} ossos={bones.Count} fitas={(fitas ? fitas.sharedMesh.vertexCount : -1)} legivel={(parts.Count > 0 && parts[0].pts.Length > 8)}");

            int seq = -1, tile = 0, sub = 0; Texture2D gGame = null, gClose = null; Vector3 closeOff = default, closeLook = default; var seqSb = new StringBuilder();
            float t0 = Time.realtimeSinceStartup; int frames = 0;
            var cam = Camera.main;
            while (dir.Ctx.SbNow < untilSb && dir.Mode != GamePhase.Results && Time.realtimeSinceStartup - t0 < maxSec)
            {
                yield return null; frames++;
                double sb = dir.Ctx.SbNow;
                if (!cam || !cam.isActiveAndEnabled) cam = Camera.main;
                var bt = boi.transform; var root = bt.position;
                string move = F<string>(boi, "move") ?? "", idle = boi.DanceIdle ?? "";
                float jumpY = F<float>(boi, "jumpY"); Vector3 pos = F<Vector3>(boi, "pos");
                string st = $"sb{sb:0.00} modo={dir.Mode} mv={move}/{idle}";
                bool hidden = root.y < -20;

                if (!hidden)
                {
                    // pontos do Boi no mundo
                    float minY = 99; Vector3 minP = default; int inTon = 0; float camD = 99; string camPart = "";
                    var tp = ton.transform.position; var tonA = tp + Vector3.up * 0.15f; var tonB = tp + Vector3.up * 1.75f;
                    bool ride = dir.Mode == GamePhase.Cine && sb >= 384 && sb < 416;
                    var cp = cam ? cam.transform.position : Vector3.zero;
                    foreach (var p in parts)
                    {
                        if (!p.t || !p.t.gameObject.activeInHierarchy) continue;
                        var m = p.t.localToWorldMatrix;
                        foreach (var v in p.pts)
                        {
                            var w = m.MultiplyPoint3x4(v);
                            if (w.y < minY) { minY = w.y; minP = w; }
                            if (!ride)
                            {
                                var seg = tonB - tonA; float k = Mathf.Clamp01(Vector3.Dot(w - tonA, seg) / seg.sqrMagnitude);
                                if ((tonA + seg * k - w).sqrMagnitude < 0.28f * 0.28f) inTon++;
                            }
                            float cd = (w - cp).magnitude; if (cd < camD) { camD = cd; camPart = p.t.name; }
                        }
                    }
                    float ground = pos.y - jumpY;     // diretor da corrida soma o pulo em pos e passa jumpY; os outros jumpY = 0
                    float floor = minY - ground;
                    if (jumpY < 0.05f) pr.minFloor = Mathf.Min(pr.minFloor, floor);
                    if (jumpY < 0.05f && floor < -0.06f) pr.Flag("chao", $"{st} CHAO: ponto mais baixo {floor:0.00} u abaixo do chao (parte perto de {minP})");
                    if (jumpY < 0.05f && floor > 0.25f && move != "cai" && idle != "caido") pr.Flag("flutua", $"{st} FLUTUA: ponto mais baixo {floor:0.00} u acima do chao");
                    if (inTon > 0) { pr.maxTonInside = Mathf.Max(pr.maxTonInside, inTon); pr.Flag("tonho", $"{st} TONHO DENTRO: {inTon} pontos do Boi dentro do Tonho (dist raiz {Vector3.Distance(new Vector3(tp.x, 0, tp.z), new Vector3(root.x, 0, root.z)):0.00})"); }
                    if (cam) { pr.minCam = Mathf.Min(pr.minCam, camD); if (camD < 0.8f) pr.Flag("camera", $"{st} CAMERA: {camD:0.00} u de {camPart}"); }
                    if (jumpY > 0.05f) pr.Flag("pulo", $"{st} PULO jumpY={jumpY:0.00} raiz-chao={root.y - ground:0.00} (2x jumpY = {2 * jumpY:0.00})");
                    foreach (var pv in povo)
                    {
                        if (!pv || !pv.gameObject.activeInHierarchy) continue;
                        var d = pv.position - root; d.y = 0;
                        if (d.magnitude < 1.4f) pr.Flag("povo", $"{st} POVO {pv.name} a {d.magnitude:0.00} u da raiz do Boi");
                    }
                    // saltos de pose / raiz
                    if (hasLast)
                    {
                        float dr = Vector3.Distance(root, lastRoot), da = Quaternion.Angle(bt.rotation, lastRootR);
                        if (dr > 0.9f) pr.Flag("teleporte", $"{st} RAIZ pulou {dr:0.00} u num quadro (de {lastRoot} para {root})");
                        if (da > 25f) pr.Flag("giro", $"{st} RAIZ girou {da:0} graus num quadro");
                        foreach (var kv in bones)
                        {
                            if (!lastRot.TryGetValue(kv.Key, out var q0)) continue;
                            float a = Quaternion.Angle(q0, kv.Value.localRotation), dp = Vector3.Distance(lastPos[kv.Key], kv.Value.localPosition);
                            double hit = F<double>(boi, "moveHit");
                            bool contato = (move == "chifrada" || move == "investida" || move == "coice") && sb >= hit - 0.1 && sb < hit + 0.25;   // golpe de 1 quadro do animador (de proposito)
                            if (a > 40f || dp > 0.3f) pr.Flag(contato ? "contato" : "pop",$"{st} POP {kv.Key}: {a:0} graus / {dp:0.00} u num quadro (antes mv={lastMove})");
                        }
                    }
                    if (fitas && fitas.gameObject.activeInHierarchy)
                    {
                        fitas.sharedMesh.GetVertices(fv); float mx = 0; bool nan = false;
                        var m = fitas.transform.localToWorldMatrix;
                        foreach (var v in fv) { if (float.IsNaN(v.x)) { nan = true; break; } var w = m.MultiplyPoint3x4(v); mx = Mathf.Max(mx, (w - root).magnitude); }
                        pr.maxRibbon = Mathf.Max(pr.maxRibbon, mx);
                        if (nan || mx > 4.8f) pr.Flag("fitas", $"{st} FITAS: vertice a {mx:0.00} u da raiz{(nan ? " (NaN)" : "")}");
                    }
                    var vs = boi.transform.Find("Visual");
                    if (vs && (Mathf.Abs(vs.lossyScale.x - 1) > 0.05f || !vs.gameObject.activeInHierarchy)) pr.Flag("escala", $"{st} VISUAL escala={vs.lossyScale} ativo={vs.gameObject.activeInHierarchy}");
                }
                foreach (var kv in bones) { lastRot[kv.Key] = kv.Value.localRotation; lastPos[kv.Key] = kv.Value.localPosition; }
                lastRoot = root; lastRootR = bt.rotation; hasLast = !hidden; lastMove = move + "/" + idle;

                // sequencias de quadros
                if (seq + 1 < seqAt.Length && tile == 0 && sb >= seqAt[seq + 1] && cam)
                {
                    seq++; sub = 0;
                    var rt = cam.targetTexture; int w = rt ? rt.width : 480, h = rt ? rt.height : 270;
                    gGame = new Texture2D(w * Cols, h * (Tiles / Cols), TextureFormat.RGBA32, false);
                    gClose = new Texture2D(w * Cols, h * (Tiles / Cols), TextureFormat.RGBA32, false);
                    var fw = bt.forward; var rgt = bt.right;
                    closeLook = Vector3.up * 1.15f;
                    closeOff = fw * 3.4f + rgt * 4.2f + Vector3.up * 1.6f;   // 3/4 de frente, lado direito do Boi, fixo no mundo
                    seqSb.Clear().Append($"seq{seq:00} pedido sb{seqAt[seq]:0.0}:");
                }
                if (gGame != null && (sub++ % Every) == 0)
                {
                    var g = Grab(cam, true);
                    var p0 = cam.transform.position; var r0 = cam.transform.rotation; float f0 = cam.fieldOfView;
                    cam.transform.position = root + closeOff; cam.transform.LookAt(root + closeLook); cam.fieldOfView = 38;
                    cam.Render();
                    var c = Grab(cam, false);
                    cam.transform.SetPositionAndRotation(p0, r0); cam.fieldOfView = f0;
                    Blit(gGame, g, tile); Blit(gClose, c, tile);
                    seqSb.Append($" [{tile}] sb{sb:0.00} {move}/{idle} t={Time.realtimeSinceStartup - t0:0.00}");
                    tile++;
                    if (tile >= Tiles)
                    {
                        gGame.Apply(); gClose.Apply();
                        string n = $"{tag}_s{seq:00}_sb{seqAt[seq] * 10:0000}";
                        File.WriteAllBytes(Path.Combine(OutDir, n + "_jogo.png"), gGame.EncodeToPNG());
                        File.WriteAllBytes(Path.Combine(OutDir, n + "_close.png"), gClose.EncodeToPNG());
                        Object.Destroy(gGame); Object.Destroy(gClose); gGame = gClose = null; tile = 0;
                        pr.log.AppendLine(seqSb.ToString());
                    }
                }
            }
            GameDirector.BeforeStart = null;
            var sum = new StringBuilder($"[BoiArte] {tag}: quadros={frames} fps={frames / Mathf.Max(0.1f, Time.realtimeSinceStartup - t0):0} sbFim={dir.Ctx.SbNow:0.0} minChao={pr.minFloor:0.00} maxTonhoDentro={pr.maxTonInside} minCamera={pr.minCam:0.00} maxFita={pr.maxRibbon:0.00}");
            foreach (var kv in pr.count) sum.Append($" {kv.Key}={kv.Value}");
            pr.log.Insert(0, sum + "\n");
            foreach (var kv in pr.first) pr.log.Insert(0, "  1o " + kv.Key + ": " + kv.Value + "\n");
            File.WriteAllText(Path.Combine(OutDir, tag + "_log.txt"), pr.log.ToString());
            Debug.Log(sum.ToString());
        }

        /// <summary>Antes/depois do colisor de saia das fitas: mesmo momento da roda, close fixo; 12 quadros sem o colisor e 12 com.</summary>
        [UnityTest, Explicit, Timeout(200000)]
        public IEnumerator BoiArte_FitasSaia()
        {
            GameDirector.BeforeStart = d => { d.startSb = 336; d.autoPlay = true; d.startOnPress = false; };
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;
            var dir = Object.FindFirstObjectByType<GameDirector>();
            ActorRig boi = null; foreach (var ar in Object.FindObjectsByType<ActorRig>(FindObjectsSortMode.None)) if (ar.kind == ActorRig.Kind.Boi) boi = ar;
            Assert.IsNotNull(boi);
            float t0 = Time.realtimeSinceStartup;
            while (dir.Ctx.SbNow < 340 && Time.realtimeSinceStartup - t0 < 60) yield return null;
            var rs = F<RibbonStrips>(boi, "ribbons"); Assert.IsNotNull(rs, "RibbonStrips");
            var fSkirt = typeof(RibbonStrips).GetField("skirt", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var skirt = fSkirt?.GetValue(rs) as Transform;
            Debug.Log($"[BoiArte] fitas: colisor de saia {(skirt ? skirt.name : "AUSENTE")}");
            Directory.CreateDirectory(OutDir);
            var cam = Camera.main;
            foreach (var on in new[] { false, true })
            {
                fSkirt?.SetValue(rs, on ? skirt : null);
                for (int k = 0; k < 40; k++) yield return null;   // as fitas assentam
                var rt = cam.targetTexture; int w = rt.width, h = rt.height;
                var grid = new Texture2D(w * Cols, h * (Tiles / Cols), TextureFormat.RGBA32, false);
                var bt = boi.transform; var off = bt.forward * 3.0f + bt.right * 3.6f + Vector3.up * 1.4f;
                for (int i = 0; i < Tiles; i++)
                {
                    yield return null; yield return null;
                    var p0 = cam.transform.position; var r0 = cam.transform.rotation; float f0 = cam.fieldOfView;
                    cam.transform.position = bt.position + off; cam.transform.LookAt(bt.position + Vector3.up * 1.0f); cam.fieldOfView = 38;
                    cam.Render(); var c = Grab(cam, false);
                    cam.transform.SetPositionAndRotation(p0, r0); cam.fieldOfView = f0;
                    Blit(grid, c, i);
                }
                grid.Apply();
                File.WriteAllBytes(Path.Combine(OutDir, on ? "fitas_saia_depois.png" : "fitas_saia_antes.png"), grid.EncodeToPNG());
                Object.Destroy(grid);
            }
            GameDirector.BeforeStart = null;
            Assert.IsNotNull(skirt, "o Boi deveria ter o colisor de saia nas fitas");
        }

        [UnityTest, Explicit, Timeout(200000)] public IEnumerator BoiArte_Largo() { yield return Run("largo", 97, 131, new[] { 99.4, 103.0, 107.6, 111.6, 115.6, 119.6, 123.9, 127.0 }, 80); }
        [UnityTest, Explicit, Timeout(200000)] public IEnumerator BoiArte_Ladeira() { yield return Run("ladeira", 127, 194, new[] { 129.0, 140.0, 150.0, 157.8, 159.0, 160.4, 172.0, 184.0, 188.0, 192.0 }, 110); }
        [UnityTest, Explicit, Timeout(200000)] public IEnumerator BoiArte_RodaA() { yield return Run("rodaA", 190, 258, new[] { 192.0, 196.0, 200.3, 213.0, 229.0, 241.0, 245.0, 252.0, 254.0, 256.0 }, 120); }
        [UnityTest, Explicit, Timeout(200000)] public IEnumerator BoiArte_RodaB() { yield return Run("rodaB", 256, 306, new[] { 258.0, 262.0, 266.0, 277.0, 285.0, 293.0, 300.5, 302.5 }, 100); }
        [UnityTest, Explicit, Timeout(200000)] public IEnumerator BoiArte_RodaC() { yield return Run("rodaC", 304, 354, new[] { 309.0, 314.0, 325.0, 333.0, 341.0, 347.5, 348.6, 350.5 }, 100); }
        [UnityTest, Explicit, Timeout(200000)] public IEnumerator BoiArte_Levanta() { yield return Run("levanta", 352, 418, new[] { 356.0, 372.0, 381.6, 382.6, 383.8, 386.0, 398.0, 410.0, 415.7 }, 110); }
        [UnityTest, Explicit, Timeout(200000)] public IEnumerator BoiArte_Festa() { yield return Run("festa", 414, 449, new[] { 416.0, 420.0, 428.0, 436.0, 440.0, 442.0, 446.0 }, 80); }
    }
}
