using System.Collections;
using System.IO;
using LevantaBoi.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LevantaBoi.Tests
{
    /// <summary>
    /// Captura de quadros EM JOGO (piloto automatico): RT 480x270 do PSX + HUD por cima, em Docs/previa/jogo_*.png.
    /// Explicito: rodar com --filter Fatia_Capturas.
    /// </summary>
    public class SliceCaptureTest
    {
        [UnityTest, Explicit, Timeout(300000)]
        public IEnumerator Fatia_Capturas()
        {
            GameDirector.BeforeStart = d => { d.startSb = 20; d.autoPlay = true; d.startOnPress = false; };
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;
            var dir = Object.FindFirstObjectByType<GameDirector>();
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/previa"));
            Directory.CreateDirectory(outDir);
            double[] at = { 24, 40, 60, 88, 97.2, 98.5, 196, 200.5, 205, 209 };
            float t0 = Time.realtimeSinceStartup;
            foreach (var sb in at)
            {
                while (dir.Ctx.SbNow < sb && dir.Mode != GamePhase.Results && Time.realtimeSinceStartup - t0 < 240) yield return null;
                yield return null;
                var camT = Camera.main.transform;
                foreach (var ar in Object.FindObjectsByType<LevantaBoi.Gameplay.ActorRig>(FindObjectsSortMode.None))
                {
                    float d = Vector3.Distance(ar.transform.position + Vector3.up, camT.position);
                    var vis = ar.transform.Find("Visual");
                    if (d < 8) Debug.Log($"[PertoRig] sb{sb} {ar.name} kind={ar.kind} d={d:0.0} vis={(vis ? vis.gameObject.activeSelf + " s=" + vis.localScale.x.ToString("0.00") : "-")}");
                }
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    if (r.enabled && r.gameObject.activeInHierarchy && r.bounds.SqrDistance(camT.position) < 16 && r.bounds.size.magnitude > 1.5f)
                        Debug.Log($"[Perto] sb{sb} {r.transform.parent?.parent?.name}/{r.transform.parent?.name}/{r.name} size={r.bounds.size} d={Mathf.Sqrt(r.bounds.SqrDistance(camT.position)):0.0}");
                Save(Path.Combine(outDir, $"jogo_sb{sb:000.0}.png".Replace(',', '_')));
            }
            GameDirector.BeforeStart = null;
            Assert.Pass();
        }

        static void Save(string path)
        {
            var cam = Camera.main; var rt = cam.targetTexture;
            if (!rt) return;
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var img = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            img.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); img.Apply();
            RenderTexture.active = prev;
            // HUD: textura de software 480x270 do Hud (se existir)
            Texture2D hud = null;
            var hudGo = GameObject.Find("HUD");
            if (hudGo) foreach (var ri in hudGo.GetComponentsInChildren<RawImage>()) if (ri.texture is Texture2D t && t.width == rt.width && t.height == rt.height && t.isReadable) { hud = t; break; }
            if (hud)
            {
                var a = img.GetPixels32(); var b = hud.GetPixels32();
                for (int i = 0; i < a.Length; i++) a[i] = Color32.Lerp(a[i], b[i], b[i].a / 255f);
                img.SetPixels32(a); img.Apply();
            }
            File.WriteAllBytes(path, img.EncodeToPNG());
            Object.Destroy(img);
        }
    }
}
