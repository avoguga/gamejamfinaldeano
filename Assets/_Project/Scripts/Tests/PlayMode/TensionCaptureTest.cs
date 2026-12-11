using System.Collections;
using System.Collections.Generic;
using System.IO;
using LevantaBoi.Core;
using LevantaBoi.Gameplay;
using LevantaBoi.Rhythm;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LevantaBoi.Tests
{
    /// <summary>
    /// Rodada 5 (momentos de tensao). Medida (na suite): banco 44 e mascarado 60 com o piloto: a contagem comeca, as tarjas fecham,
    /// a musica rala, a camera lenta liga, a tecla vence e a banda volta. Tiras (Explicit): 12 quadros da camera real (HUD por cima)
    /// de cada momento de tecla da corrida, acerto e erro, em Docs/previa/tensao/ (tira_ok_* e tira_erro_*).
    /// Quadros: 8 pelo relogio da musica (-4 .. 0 batida) e 4 pelo relogio real depois do julgamento (+0,1 .. +1,2 s).
    /// </summary>
    public class TensionCaptureTest
    {
        static readonly double[] Pre = { -4, -3.4, -2.8, -2.2, -1.6, -1.0, -0.5, -0.12 };
        static readonly float[] Post = { 0.08f, 0.3f, 0.65f, 1.2f };

        [UnityTest, Timeout(240000)]
        public IEnumerator Tensao_BancoEMascarado_Medida() => Run(38, 64, false, false);

        [UnityTest, Explicit, Timeout(600000)]
        public IEnumerator Tensao_Tiras_Acerto_Rua() => Run(38, 101, true, false);

        [UnityTest, Explicit, Timeout(600000)]
        public IEnumerator Tensao_Tiras_Acerto_Ladeira() => Run(134, 189, true, false);

        [UnityTest, Explicit, Timeout(600000)]
        public IEnumerator Tensao_Tiras_Erro_Rua() => Run(38, 101, true, true);

        [UnityTest, Explicit, Timeout(600000)]
        public IEnumerator Tensao_Tiras_Erro_Ladeira() => Run(134, 189, true, true);

        sealed class Cap { public string id, obj, tag; public double hitSb, startSb; public Color32[][] fr = new Color32[Pre.Length + Post.Length][]; public float resT = -1; public bool started, ok, miss, saved; public float maxK, maxDuck; public bool slow; public float duckAfter = -1; }

        static IEnumerator Run(double start, double end, bool strips, bool fail)
        {
            var caps = new Dictionary<string, Cap>(); var order = new List<Cap>(); Cap cur = null;
            var failed = new HashSet<string>(); int scoreBeforeFail = -1, scoreAfterFail = -1; bool sawRewind = false;
            GameDirector.BeforeStart = d =>
            {
                d.startSb = start; d.autoPlay = true; d.startOnPress = false; d.autoMiss = 0; d.autoSd = 0;
                d.events.Tension += e =>
                {
                    if (e.kind == "start")
                    {
                        if (!caps.TryGetValue(e.id, out var c) || c.resT >= 0)
                        {   // erro: a 1a tentativa e "erro", a volta depois do rebobinar e "erro_volta"
                            bool again = c != null;
                            c = new Cap { id = e.id, obj = e.obj, tag = fail ? (again ? "erro_volta" : "erro") : "ok" }; caps[e.id] = c; order.Add(c);
                        }
                        c.hitSb = e.hitSb; c.startSb = e.startSb; c.started = true; cur = c;
                    }
                    else if ((e.kind == "ok" || e.kind == "miss" || e.kind == "end") && cur != null && cur.id == e.id && cur.resT < 0)
                    { cur.ok = e.kind == "ok"; cur.miss = e.kind == "miss"; cur.resT = Time.realtimeSinceStartup; }
                };
                d.events.CpFail += e => { if (scoreBeforeFail < 0) scoreBeforeFail = d.Ctx.st.score; failed.Add(e.id); };
                d.events.CpRewind += e => { sawRewind = true; };
            };
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;
            var dir = Object.FindFirstObjectByType<GameDirector>();
            GameDirector.BeforeStart = null;
            if (fail)
            {   // o piloto erra a 1a tentativa de cada momento de tensao (obstaculo) e o foco inteiro; acerta o resto
                dir.Ctx.botSkipOverride = k => k is Obstacle o ? o.tension && !failed.Contains(o.id) : k is FocusSystem.Prompt;
            }
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/previa/tensao"));
            Directory.CreateDirectory(outDir);
            var stage = Services.Get<StageContext>();
            int W = 0, H = 0; float t0 = Time.realtimeSinceStartup;
            while (dir.Ctx.SbNow < end && dir.Mode != GamePhase.Results && Time.realtimeSinceStartup - t0 < 420)
            {
                double sb = dir.Ctx.SbNow; bool rw = dir.Mode == GamePhase.Rewind || dir.Mode == GamePhase.CountIn;
                if (cur != null && !cur.saved)
                {
                    if (cur.resT < 0 && !rw)
                    {
                        cur.maxK = Mathf.Max(cur.maxK, stage.tensionK); cur.maxDuck = Mathf.Max(cur.maxDuck, HitDuck.TensionK);
                        if (HitStop.Slow) cur.slow = true;
                    }
                    if (cur.resT >= 0 && cur.duckAfter < 0 && Time.realtimeSinceStartup - cur.resT > 0.35f) cur.duckAfter = HitDuck.TensionK;
                    if (strips)
                    {
                        for (int i = 0; i < Pre.Length; i++)
                            if (cur.fr[i] == null && cur.resT < 0 && !rw && sb >= cur.hitSb + Pre[i] && sb < cur.hitSb + Pre[i] + 0.3) { cur.fr[i] = Grab(out W, out H); break; }
                        if (cur.resT >= 0)
                            for (int i = 0; i < Post.Length; i++)
                                if (cur.fr[Pre.Length + i] == null && Time.realtimeSinceStartup - cur.resT >= Post[i]) { cur.fr[Pre.Length + i] = Grab(out W, out H); break; }
                    }
                    if (cur.resT >= 0 && Time.realtimeSinceStartup - cur.resT > Post[^1] + 0.1f)
                    {
                        if (strips && W > 0) Save(cur, outDir, W, H);
                        cur.saved = true;
                        Debug.Log($"[Tensao] {cur.id} ({cur.obj}) {(cur.ok ? "ACERTO" : cur.miss ? "ERRO" : "passou")} tarjaMax={cur.maxK:0.00} musicaRala={cur.maxDuck:0.00} lenta={cur.slow} ralaDepois={cur.duckAfter:0.00}");
                    }
                }
                if (fail && scoreBeforeFail >= 0 && scoreAfterFail < 0 && dir.Mode == GamePhase.CountIn) scoreAfterFail = dir.Ctx.st.score;
                yield return null;
            }
            foreach (var c in order) if (!c.saved && strips && W > 0) Save(c, outDir, W, H);
            Assert.IsNotEmpty(order, "nenhum momento de tensao no trecho");
            foreach (var c in order)
            {
                if (c.obj == "foco" || !c.started || c.resT < 0) continue;
                Assert.Greater(c.maxK, 0.95f, c.id + ": as tarjas fecham");
                Assert.Greater(c.maxDuck, 0.9f, c.id + ": a musica fica rala");
                if (!GameOptions.ReduceShake) Assert.IsTrue(c.slow, c.id + ": camera lenta visual");
            }
            if (!fail)
            {
                foreach (var c in order) if (c.obj != "foco" && c.resT >= 0) { Assert.IsTrue(c.ok, c.id + ": o piloto vence a tecla"); Assert.Less(c.duckAfter, 0.05f, c.id + ": a banda volta inteira"); }
            }
            else
            {
                Assert.IsTrue(sawRewind, "errou e rebobinou");
                Debug.Log($"[Tensao] placar antes da falha {scoreBeforeFail}, na contagem {scoreAfterFail}");
            }
        }

        static void Save(Cap c, string outDir, int W, int H)
        {
            int n = c.fr.Length, cols = 6, rows = (n + cols - 1) / cols;
            var strip = new Texture2D(W * cols, H * rows, TextureFormat.RGBA32, false);
            var blank = new Color32[W * H];
            for (int i = 0; i < n; i++) strip.SetPixels32((i % cols) * W, (rows - 1 - i / cols) * H, W, H, c.fr[i] ?? blank);
            strip.Apply();
            string nm = c.id.Replace("@", "_sb").Replace(".", "_");
            File.WriteAllBytes(Path.Combine(outDir, $"tira_{c.tag}_{c.obj}_{nm}.png"), strip.EncodeToPNG()); Object.Destroy(strip);
        }

        static Color32[] Grab(out int w, out int h)
        {
            var cam = Camera.main; var rt = cam ? cam.targetTexture : null; w = h = 0;
            if (!rt) return null;
            w = rt.width; h = rt.height;
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var img = new Texture2D(w, h, TextureFormat.RGBA32, false);
            img.ReadPixels(new Rect(0, 0, w, h), 0, 0); img.Apply(); RenderTexture.active = prev;
            var a = img.GetPixels32(); Object.Destroy(img);
            var hudGo = GameObject.Find("HUD");
            if (hudGo) foreach (var ri in hudGo.GetComponentsInChildren<UnityEngine.UI.RawImage>())
                    if (ri.texture is Texture2D t && t.width == w && t.height == h && t.isReadable)
                    { var b = t.GetPixels32(); for (int i = 0; i < a.Length; i++) a[i] = Color32.Lerp(a[i], b[i], b[i].a / 255f); break; }
            for (int i = 0; i < a.Length; i++) a[i].a = 255;   // o RT guarda a mascara de cor exata no alfa
            return a;
        }
    }
}
