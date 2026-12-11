using System.Collections;
using System.IO;
using LevantaBoi.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LevantaBoi.Tests
{
    /// <summary>CENARIO: capturas das pecas da Levanta/Festa na roda (velas, vaga-lumes, fogos, serpentinas). Explicito.</summary>
    public class CenarioCapturaTest
    {
        [UnityTest, Explicit, Timeout(300000)]
        public IEnumerator Cenario_LevantaFesta() => Run(350, new double[] { 362, 383, 420, 440 }, "cenario");

        /// <summary>Varais (bandeirinhas e roupa) pelas cameras reais: cortejo, tunel (varais 52/56), largo.</summary>
        [UnityTest, Explicit, Timeout(300000)]
        public IEnumerator Cenario_Varais() => Run(36, new double[] { 42, 46, 49.5, 51.5, 53.5, 55.5, 58, 62, 66, 72, 88, 96 }, "varal");

        static IEnumerator Run(double start, double[] at, string prefix)
        {
            GameDirector.BeforeStart = d => { d.startSb = start; d.autoPlay = true; d.startOnPress = false; };
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;
            var dir = Object.FindFirstObjectByType<GameDirector>();
            var wb = Object.FindFirstObjectByType<WorldBuilder>(); if (wb) wb.logFrameTime = true;   // [Quadro] no log (custo do trecho)
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/previa"));
            Directory.CreateDirectory(outDir);
            float t0 = Time.realtimeSinceStartup;
            foreach (var sb in at)
            {
                while (dir.Ctx.SbNow < sb && dir.Mode != GamePhase.Results && Time.realtimeSinceStartup - t0 < 240) yield return null;
                yield return null;
                var cam = Camera.main; var rt = cam.targetTexture; if (!rt) continue;
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var img = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
                img.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); img.Apply(); RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(outDir, $"{prefix}_sb{sb * 10:0000}.png"), img.EncodeToPNG()); Object.Destroy(img);
                Debug.Log($"[CenarioCap] {prefix} sb{sb} real={dir.Ctx.SbNow:0.0} modo={dir.Mode}");
            }
            GameDirector.BeforeStart = null;
            Assert.Pass();
        }
    }
}
