using System.Collections;
using System.IO;
using LevantaBoi.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LevantaBoi.Tests
{
    /// <summary>ARTE: silhueta do Tonho atras de um oclusor de teste (placa entre a camera e ele). Explicito: --filter Xray_Silhueta.</summary>
    public class XrayCaptureTest
    {
        [UnityTest, Explicit, Timeout(200000)]
        public IEnumerator Xray_Silhueta()
        {
            GameDirector.BeforeStart = d => { d.startSb = 200; d.autoPlay = true; d.startOnPress = false; };
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;
            var dir = Object.FindFirstObjectByType<GameDirector>();
            float t0 = Time.realtimeSinceStartup;
            while (dir.Ctx.SbNow < 206 && Time.realtimeSinceStartup - t0 < 120) yield return null;
            var cam = Camera.main; var ton = GameObject.Find("Tonho");
            Assert.IsNotNull(ton, "Tonho");
            Assert.IsNotNull(ton.GetComponent("PSXXrayTarget"), "PSXXrayTarget no Tonho");
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(plate.GetComponent<Collider>());
            plate.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(0.2f, 0.27f, 0.33f) };
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/previa"));
            for (int k = 0; k < 3; k++)
            {
                var chest = ton.transform.position + Vector3.up * 0.7f;
                plate.transform.position = Vector3.Lerp(chest, cam.transform.position, 0.3f);
                plate.transform.LookAt(cam.transform.position);
                plate.transform.localScale = new Vector3(1.4f, 0.9f, 0.1f);
                yield return null;
                if (k < 2) continue;
                var rt = cam.targetTexture; var prev = RenderTexture.active; RenderTexture.active = rt;
                var img = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false); img.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); img.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(outDir, "xray_silhueta.png"), img.EncodeToPNG());
            }
            GameDirector.BeforeStart = null;
        }
    
        /// <summary>ARTE: povo assado balancando na batida (_CrowdWobble + _BeatPhase). Dois quadros em fases opostas. --filter Povo_Balanco.</summary>
        [UnityTest, Explicit, Timeout(200000)]
        public IEnumerator Povo_Balanco()
        {
            GameDirector.BeforeStart = d => { d.startSb = 200; d.autoPlay = true; d.startOnPress = false; };
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;
            var dir = Object.FindFirstObjectByType<GameDirector>();
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/previa"));
            float t0 = Time.realtimeSinceStartup;
            foreach (var (sb, name) in new[] { (207.05, "povo_balanco_a.png"), (207.55, "povo_balanco_b.png"), (208.1, "povo_balanco_c.png") })
            {
                while (dir.Ctx.SbNow < sb && Time.realtimeSinceStartup - t0 < 150) yield return null;
                yield return null;
                Debug.Log($"[Povo] sb={dir.Ctx.SbNow:0.000} beatPhase={Shader.GetGlobalFloat("_BeatPhase"):0.000}");
                var cam = Camera.main; var rt = cam.targetTexture; var prev = RenderTexture.active; RenderTexture.active = rt;
                var img = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false); img.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); img.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(outDir, name), img.EncodeToPNG());
            }
            GameDirector.BeforeStart = null;
        }
}
}
