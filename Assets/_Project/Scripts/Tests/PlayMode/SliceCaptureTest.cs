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
            double[] at = { 24, 40, 60, 84, 88, 92, 97.2, 98.5, 196, 200.5, 205, 209 };
            float t0 = Time.realtimeSinceStartup;
            var povo = new System.Collections.Generic.List<Transform>();
            foreach (var ar in Object.FindObjectsByType<LevantaBoi.Gameplay.ActorRig>(FindObjectsSortMode.None)) if (ar.kind == LevantaBoi.Gameplay.ActorRig.Kind.Povo) povo.Add(ar.transform);
            float duelMin = float.MaxValue; double duelMinSb = 0; string duelMinWho = "-"; int duelFrames = 0;
            foreach (var sb in at)
            {
                while (dir.Ctx.SbNow < sb && dir.Mode != GamePhase.Results && Time.realtimeSinceStartup - t0 < 240)
                {
                    if (dir.Mode == GamePhase.Fight && Camera.main)
                    {   // camera do duelo x povo da roda (regra: > 4.5 u em todo quadro)
                        duelFrames++; var cp = Camera.main.transform.position;
                        foreach (var t in povo) { if (!t) continue; float d = Vector3.Distance(t.position + Vector3.up, cp); if (d < duelMin) { duelMin = d; duelMinSb = dir.Ctx.SbNow; duelMinWho = t.name; } }
                    }
                    yield return null;
                }
                yield return null;
                var camT = Camera.main.transform;
                var stc = LevantaBoi.Core.Services.Get<LevantaBoi.Core.StageContext>();
                if (stc != null && dir.Mode == GamePhase.Run)
                {   // REV_ARTE 15: Tonho com 18-21% da altura da tela nas perseguicoes
                    var a0 = Camera.main.WorldToViewportPoint(stc.playerPos); var a1 = Camera.main.WorldToViewportPoint(stc.playerPos + Vector3.up * 2.26f);
                    Debug.Log($"[Tonho] sb{sb} altura={(a1.y - a0.y) * 100:0.0}% centro=({(a0.x + a1.x) * 50:0},{(a0.y + a1.y) * 50:0})");
                }
                if (sb == 60) LogCovering(Camera.main, new Vector2(0.4f, 0.5f), sb);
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
            while (dir.Mode != GamePhase.Results && Time.realtimeSinceStartup - t0 < 270) yield return null;
            float tr = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - tr < 1.5f) yield return null;   // estandarte desenrola
            Save(Path.Combine(outDir, "jogo_resultado.png"));
            GameDirector.BeforeStart = null;
            Debug.Log($"[Duelo] povo={povo.Count} quadros={duelFrames} menor distancia camera-povo={duelMin:0.00} u em sb{duelMinSb:0.0} ({duelMinWho})");
            Assert.Pass();
        }

        internal static void Save(string path)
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
    
        /// <summary>Lista todo renderer cujo retangulo na tela cobre o ponto vp (diagnostico do borrao azul do sb 60).</summary>
        static void LogCovering(Camera cam, Vector2 vp, double sb)
        {
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                var b = r.bounds; Vector2 mn = new(9, 9), mx = new(-9, -9); bool front = false;
                for (int i = 0; i < 8; i++)
                {
                    var c = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                    var v = cam.WorldToViewportPoint(c); if (v.z > 0.05f) front = true; else continue;
                    mn = Vector2.Min(mn, v); mx = Vector2.Max(mx, v);
                }
                if (!front || vp.x < mn.x || vp.x > mx.x || vp.y < mn.y || vp.y > mx.y) continue;
                if (b.size.magnitude > 150) continue;   // ceu/chao gigantes
                var t = r.transform; string path = t.name; for (var q = t.parent; q != null; q = q.parent) path = q.name + "/" + path;
                Debug.Log($"[Cobre] sb{sb} {path} size={b.size} d={Vector3.Distance(cam.transform.position, b.ClosestPoint(cam.transform.position)):0.0} mat={(r.sharedMaterial ? r.sharedMaterial.name : "-")}");
            }
        }
}
}
