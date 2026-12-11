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
        public IEnumerator Cenario_LevantaFesta()
        {
            GameDirector.BeforeStart = d => { d.startSb = 350; d.autoPlay = true; d.startOnPress = false; };
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;
            var dir = Object.FindFirstObjectByType<GameDirector>();
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/previa"));
            Directory.CreateDirectory(outDir);
            double[] at = { 362, 383, 420, 440 };
            float t0 = Time.realtimeSinceStartup;
            foreach (var sb in at)
            {
                while (dir.Ctx.SbNow < sb && dir.Mode != GamePhase.Results && Time.realtimeSinceStartup - t0 < 240) yield return null;
                yield return null;
                var cam = Camera.main; var rt = cam.targetTexture; if (!rt) continue;
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var img = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
                img.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); img.Apply(); RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(outDir, $"cenario_sb{sb:000}.png"), img.EncodeToPNG()); Object.Destroy(img);
                Debug.Log($"[CenarioCap] sb{sb} real={dir.Ctx.SbNow:0.0} modo={dir.Mode}");
            }
            GameDirector.BeforeStart = null;
            Assert.Pass();
        }
    }
}
