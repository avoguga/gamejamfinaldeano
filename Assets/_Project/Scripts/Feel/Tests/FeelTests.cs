using System.Collections;
using System.Collections.Generic;
using System.IO;
using LevantaBoi.Core;
using LevantaBoi.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LevantaBoi.Feel.Tests
{
    /// <summary>JUICE: sanidade rapida (sem cena) + tiras de quadros consecutivos nos momentos de impacto (Explicit).</summary>
    public class FeelTests
    {
        // ------------------------------------------------------------ rapidos
        [Test]
        public void Mola_assenta_e_quica_uma_vez()
        {
            var s = new Spring(); s.Kick(0.14f, ActorFeel.SqFreq);
            float peak = 0, minAfter = 0; bool crossed = false;
            for (int i = 0; i < 120; i++) { s.Step(1 / 60f, ActorFeel.SqFreq, ActorFeel.SqDamp); peak = Mathf.Max(peak, s.x); if (s.x < 0) { crossed = true; minAfter = Mathf.Min(minAfter, s.x); } }
            Assert.That(peak, Is.InRange(0.07f, 0.16f), "pico do squash");
            Assert.IsTrue(crossed, "squash quica (passa para o outro lado)");
            Assert.That(Mathf.Abs(minAfter), Is.LessThan(peak), "o quique e menor que o pico");
            Assert.That(Mathf.Abs(s.x), Is.LessThan(0.002f), "assentou em 2 s");
        }

        [Test]
        public void Camera_desfaz_o_empurrao_e_respeita_reduzir_tremida()
        {
            var go = new GameObject("CamTeste"); var cam = go.AddComponent<Camera>(); cam.fieldOfView = 58;
            var fc = new FeelCamera();
            try
            {
                fc.Impulse(Vector3.right, 0.15f); fc.Punch(8, 0.1f, 0.3f);
                for (int i = 0; i < 4; i++) fc.Step(1 / 60f);
                fc.Apply(cam, 1);
                Assert.That(cam.transform.position.x, Is.GreaterThan(0.01f), "empurrao para a direita");
                Assert.That(cam.fieldOfView, Is.LessThan(58f), "zoom de punho fecha o FOV");
                fc.Undo();
                Assert.That(cam.transform.position.magnitude, Is.LessThan(1e-5f), "Undo volta a posicao");
                Assert.That(cam.fieldOfView, Is.EqualTo(58f).Within(1e-3f), "Undo volta o FOV");
                fc.Apply(cam, 0);   // REDUZIR TREMIDA
                Assert.That(cam.transform.position.magnitude, Is.LessThan(1e-6f)); Assert.That(cam.fieldOfView, Is.EqualTo(58f).Within(1e-4f));
                // camera reescrita pelo rig: Undo nao mexe
                fc.Apply(cam, 1); cam.transform.position = new Vector3(5, 0, 0); fc.Undo();
                Assert.That(cam.transform.position.x, Is.EqualTo(5f).Within(1e-5f));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Confete_pelo_selo_cresce_com_o_grau()
        {
            var g = FeelDirector.GradeConfetti;
            Assert.AreEqual(5, g.Length); Assert.AreEqual(0, g[0]); Assert.AreEqual(0, g[1]);
            for (int i = 1; i < g.Length; i++) Assert.That(g[i], Is.GreaterThanOrEqualTo(g[i - 1]));
        }

        [Test]
        public void Espelho_de_chao_fecha_trava_e_respeita_reduzir()
        {
            var far = PressPads.LookAt(1.6, 2, 1, true); var near = PressPads.LookAt(0.6, 2, 1, true); var now = PressPads.LookAt(0.0, 2, 1, true);
            Assert.That(far.r, Is.GreaterThan(near.r), "o aro fecha conforme a batida chega");
            Assert.That(near.r, Is.GreaterThan(PressPads.R0), "so trava na borda no AGORA");
            Assert.IsFalse(far.now); Assert.IsTrue(now.now, "na batida do acerto: AGORA");
            Assert.AreEqual(PressPads.R0, now.r, 1e-5, "AGORA: aro na borda do espelho");
            Assert.That(near.flutter, Is.GreaterThan(far.flutter), "a bandeirola tremula mais rapido perto da batida");
            Assert.IsTrue(PressPads.LookAt(1.0, 2, 1, true).beat, "acende na batida da contagem");
            var rm = PressPads.LookAt(1.6, 2, 0, true); var rm2 = PressPads.LookAt(0.6, 2, 0, true);
            Assert.AreEqual(rm.r, rm2.r, 1e-5, "REDUZIR MOVIMENTO: tamanho fixo");
            Assert.AreEqual(0, rm.flutter, "REDUZIR MOVIMENTO: bandeirola parada");
            Assert.AreNotEqual(rm.ring, PressPads.LookAt(0.0, 2, 0, true).ring, "mas a cor muda no AGORA");
            Assert.AreNotEqual(Color.white, PressPads.LookAt(0.0, 2, 1, false).ring, "REDUZIR FLASHES: sem branco no AGORA");
        }

        [Test]
        public void Estilhaco_pelo_julgamento()
        {
            Assert.AreEqual(10, FeelDirector.ShardsOf(Judgement.Espelho)); Assert.AreEqual(5, FeelDirector.ShardsOf(Judgement.Bom));
            Assert.AreEqual(0, FeelDirector.ShardsOf(Judgement.Raspou)); Assert.AreEqual(0, FeelDirector.ShardsOf(Judgement.Miss));
        }

        [Test]
        public void Rebobinar_dura_menos_de_meio_segundo()
        {
            var r = new RewindFx(); Assert.IsFalse(r.Active);
            r.Play(2f); Assert.IsTrue(r.Active);
            float t = 0, kMax = 0; int n = 0;
            while (r.Active && n++ < 200) { r.Build(null, 1 / 60f, 1); t += 1 / 60f; kMax = Mathf.Max(kMax, r.K); }
            Assert.That(t, Is.LessThanOrEqualTo(0.5f + 1e-3f), "regra: efeito < 0,5 s (mesmo pedindo 2 s)");
            Assert.That(kMax, Is.GreaterThan(0.9f)); Assert.AreEqual(0f, r.K);
        }

        // ------------------------------------------------------------ tiras (cena real, piloto automatico)
        sealed class Shot { public string name; public int left, every, n, k; public List<Texture2D> frames = new(); }

        static IEnumerator Run(double startSb, double untilSb, float maxSec, System.Action<GameEventsSO, System.Action<string, int, int>> hook)
        {
            var shots = new List<Shot>(); var counts = new Dictionary<string, int>();
            void Want(string name, int n, int every)
            {
                counts[name] = (counts.TryGetValue(name, out var c) ? c : 0) + 1; if (counts[name] > 2) return;   // 2 tiras por tipo
                shots.Add(new Shot { name = name + "_" + counts[name], left = n, n = n, every = every });
            }
            GameDirector.BeforeStart = d => { d.startSb = startSb; d.autoPlay = true; d.startOnPress = false; hook(d.events, Want); };
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;
            var dir = Object.FindFirstObjectByType<GameDirector>(); Assert.IsNotNull(dir);
            Assert.IsNotNull(Object.FindFirstObjectByType<FeelDirector>(), "FeelDirector ligou sozinho");
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/previa/juice")); Directory.CreateDirectory(outDir);
            float t0 = Time.realtimeSinceStartup; int frame = 0; float hypeMax = 0;
            var fpsLog = new List<float>();
            while (dir.Ctx.SbNow < untilSb && dir.Mode != GamePhase.Results && Time.realtimeSinceStartup - t0 < maxSec)
            {
                yield return null; frame++;
                if (frame == 700) { var fd = Object.FindFirstObjectByType<FeelDirector>(); if (fd) { fd.rewind.Play(); Want("rebobinar", 14, 2); } }   // VHS na mao (o piloto nao falha)
                hypeMax = Mathf.Max(hypeMax, Feel.Hype); fpsLog.Add(Time.unscaledDeltaTime);
                foreach (var s in shots) { if (s.left > 0 && s.k % s.every == 0) { s.frames.Add(Grab()); s.left--; } s.k++; }
                for (int i = shots.Count - 1; i >= 0; i--) if (shots[i].left == 0) { Strip(shots[i], outDir); shots.RemoveAt(i); }
            }
            foreach (var s in shots) if (s.frames.Count > 0) Strip(s, outDir);
            GameDirector.BeforeStart = null;
            fpsLog.Sort(); float p95 = fpsLog.Count > 0 ? fpsLog[(int)(fpsLog.Count * 0.95f)] : 0;
            Debug.Log($"[Juice] sb={dir.Ctx.SbNow:0.0} hype_max={hypeMax:0.00} quadros={frame} dt_p95={p95 * 1000:0.0} ms tipos={string.Join(" ", counts)}");
            Assert.That(hypeMax, Is.GreaterThan(0.05f), "o FeelDirector ouviu o barramento (hype subiu com os acertos)");
        }

        static Texture2D Grab()
        {
            var cam = Camera.main; var rt = cam ? cam.targetTexture : null; if (!rt) return null;
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var img = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            img.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); img.Apply(); RenderTexture.active = prev;
            var hudGo = GameObject.Find("HUD");
            if (hudGo) foreach (var ri in hudGo.GetComponentsInChildren<RawImage>()) if (ri.texture is Texture2D t && t.width == rt.width && t.height == rt.height && t.isReadable)
            { var a = img.GetPixels32(); var b = t.GetPixels32(); for (int i = 0; i < a.Length; i++) a[i] = Color32.Lerp(a[i], b[i], b[i].a / 255f); img.SetPixels32(a); img.Apply(); break; }
            return img;
        }

        static void Strip(Shot s, string dir)
        {
            s.frames.RemoveAll(f => f == null); if (s.frames.Count == 0) return;
            int w = s.frames[0].width, h = s.frames[0].height;
            var o = new Texture2D(w * s.frames.Count, h, TextureFormat.RGBA32, false);
            for (int i = 0; i < s.frames.Count; i++) { o.SetPixels32(i * w, 0, w, h, s.frames[i].GetPixels32()); Object.Destroy(s.frames[i]); }
            o.Apply(); File.WriteAllBytes(Path.Combine(dir, $"tira_{s.name}.png"), o.EncodeToPNG()); Object.Destroy(o);
            s.frames.Clear();
        }

        [UnityTest, Explicit, Timeout(200000)]
        public IEnumerator Juice_Tiras_Rua()
        {
            yield return Run(20, 100, 60, (e, want) =>
            {
                e.Fever += f => { if (f.kind == "on") want("fever_on", 12, 10); };   // 2 s: as bandeirinhas entram no proximo tempo 1
                e.RunGolpe += a => { if (a.ok && !string.IsNullOrEmpty(a.target)) want("masc", 10, 1); };
                e.RunCollect += n => { if (n.gold) want("fita_ouro", 8, 1); };
                e.RunJump += _ => want("pulo", 8, 3);
                e.RunObstacleWarn += o => { if (o.press) want("aro_" + o.kind, 14, 4); };
                e.Reward += t => { if (t == "LINHA!") want("linha", 6, 2); };
            });
        }

        [UnityTest, Explicit, Timeout(200000)]
        public IEnumerator Juice_Tiras_Duelo()
        {
            yield return Run(190, 232, 40, (e, want) =>
            {
                e.FightJudge += j => { if (j.j == Judgement.Espelho && !j.wrong && j.act != "dir" && j.act != "dirAny") want("duelo_espelho", 10, 1); };
                e.Fight += f => { if (f.kind == "finisher") want("corte", 10, 3); };
                e.Fever += f => { if (f.kind == "on") want("duelo_fever", 12, 10); };
            });
        }
    }
}
