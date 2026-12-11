using System.Collections;
using System.Collections.Generic;
using System.IO;
using LevantaBoi.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LevantaBoi.Tests
{
    /// <summary>
    /// Playtest do usuario (12/2026): (1) nos varais baixos (pulo automatico, sb 52-78) o Tonho tem de estar NO AR sobre cada varal;
    /// (2) a marca 3D de apertar (prancha de chita no chao antes do obstaculo) na corrida, sb 40-95.
    /// Tiras: 10 quadros da camera real (HUD por cima) de -2 a +1 batida em volta de cada obstaculo, em Docs/previa/pulo/.
    /// </summary>
    public class PuloCueCaptureTest
    {
        static readonly double[] Offs = { -2, -1.5, -1, -0.75, -0.5, -0.25, 0, 0.25, 0.5, 1 };

        /// <summary>Medida (nao Explicit): o Tonho sai do chao em todo varal automatico, com o pico perto da batida do varal.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator Varais_PuloAutomatico_NoAr() => Run(46, 80, false, null);

        [UnityTest, Explicit, Timeout(400000)]
        public IEnumerator PuloCue_Tiras() => Run(38, 96, true, null);

        /// <summary>Cestos de frutas da ladeira (sb 140-156): coice do Boi e contra. Explicito (arte dos obstaculos, 12/2026).</summary>
        [UnityTest, Explicit, Timeout(400000)]
        public IEnumerator PuloCue_TirasCesto() => Run(136, 158, true, null);

        /// <summary>Bot que erra (autoMiss alto): mostra a marca cinza de erro e o rebobinar. Explicito.</summary>
        [UnityTest, Explicit, Timeout(400000)]
        public IEnumerator PuloCue_TirasErro() => Run(38, 64, true, 0.9f);

        static IEnumerator Run(double start, double end, bool strips, float? miss)
        {
            GameDirector.BeforeStart = d => { d.startSb = start; d.autoPlay = true; d.startOnPress = false; if (miss.HasValue) { d.autoMiss = miss.Value; d.autoSd = 0; } };
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;
            var dir = Object.FindFirstObjectByType<GameDirector>();
            GameDirector.BeforeStart = null;
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/previa/pulo"));
            Directory.CreateDirectory(outDir);
            var targets = new List<Obstacle>();
            foreach (var o in dir.Ctx.chart.obst) if (o.b >= start + 2 && o.b <= end - 1) targets.Add(o);
            var maxY = new Dictionary<Obstacle, float>(); var peakSb = new Dictionary<Obstacle, double>();
            var frames = new Dictionary<Obstacle, Color32[][]>();
            foreach (var o in targets) { maxY[o] = 0; peakSb[o] = double.NaN; frames[o] = new Color32[Offs.Length][]; }
            int W = 0, H = 0; float t0 = Time.realtimeSinceStartup; string tag = miss.HasValue ? "erro_" : "";
            while (dir.Ctx.SbNow < end && dir.Mode != GamePhase.Results && Time.realtimeSinceStartup - t0 < 300)
            {
                double sb = dir.Ctx.SbNow;
                foreach (var o in targets)
                {
                    if (System.Math.Abs(sb - o.b) < 0.3 && dir.Mode != GamePhase.Rewind && dir.Mode != GamePhase.CountIn) { float y = dir.Run.JumpY; if (y > maxY[o]) { maxY[o] = y; peakSb[o] = sb; } }
                    if (!strips) continue;
                    var fr = frames[o];
                    for (int i = 0; i < Offs.Length; i++)
                        if (fr[i] == null && sb >= o.b + Offs[i] && sb < o.b + Offs[i] + 0.2)
                        {
                            fr[i] = Grab(out W, out H);
                            var go = GameObject.Find($"Obst_{o.kind}_{o.b}"); var ton = dir.tonho ? dir.tonho.transform.position : Vector3.zero;
                            float along = go && go.TryGetComponent<Renderer>(out var rr) ? Vector3.Dot(rr.bounds.center - dir.Run.Pos, dir.Run.Fwd) : float.NaN;
                            Debug.Log($"[PuloCueQ] {o.kind}@{o.b} off={Offs[i]} sb={sb:0.000} tb={dir.Ctx.cond.Tb:0.00} TB(sb)={dir.Ctx.beatMap.TB(sb):0.00} TB(o)={dir.Ctx.beatMap.TB(o.b):0.00} obj-along={along:0.00} jumpY={dir.Run.JumpY:0.00} tonY-runY={ton.y - dir.Run.Pos.y:0.00} t0={dir.Ctx.st.jumpT0:0.00} modo={dir.Mode}");
                            break;
                        }
                }
                yield return null;
            }
            var bad = new List<string>();
            foreach (var o in targets)
            {
                Debug.Log($"[PuloCue] {o.kind}@{o.b} auto={o.auto} estado={o.state} picoY={maxY[o]:0.00} em sb{peakSb[o]:0.00}");
                if (o.auto && maxY[o] < 0.8f) bad.Add($"{o.kind}@{o.b} picoY={maxY[o]:0.00}");
                if (!strips || W == 0) continue;
                var fr = frames[o]; var strip = new Texture2D(W * 5, H * 2, TextureFormat.RGBA32, false);
                var blank = new Color32[W * H];
                for (int i = 0; i < Offs.Length; i++) strip.SetPixels32((i % 5) * W, (1 - i / 5) * H, W, H, fr[i] ?? blank);
                strip.Apply();
                File.WriteAllBytes(Path.Combine(outDir, $"tira_{tag}{o.kind}_sb{o.b:000}.png"), strip.EncodeToPNG()); Object.Destroy(strip);
            }
            Assert.IsEmpty(bad, "varais sem pulo: " + string.Join(", ", bad));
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
            return a;
        }
    }
}
