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
            float t0 = Time.realtimeSinceStartup; bool fixedSet = false; Vector3 fixedPos = default; Quaternion fixedRot = default;
            foreach (var (sb, name) in new[] { (207.05, "povo_balanco_a.png"), (207.55, "povo_balanco_b.png"), (208.1, "povo_balanco_c.png") })
            {
                while (dir.Ctx.SbNow < sb && Time.realtimeSinceStartup - t0 < 150) yield return null;
                yield return null;
                Debug.Log($"[Povo] sb={dir.Ctx.SbNow:0.000} beatPhase={Shader.GetGlobalFloat("_BeatPhase"):0.000}");
                var cam = Camera.main;
                if (!fixedSet) { fixedPos = cam.transform.position; fixedRot = cam.transform.rotation; fixedSet = true; }
                cam.transform.SetPositionAndRotation(fixedPos, fixedRot); cam.Render();   // camera parada: so o povo mexe
                var rt = cam.targetTexture; var prev = RenderTexture.active; RenderTexture.active = rt;
                var img = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false); img.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); img.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(outDir, name), img.EncodeToPNG());
            }
            GameDirector.BeforeStart = null;
        }

        /// <summary>ARTE (REV_ARTE #16): quadro "CORTOU O SOL!" no fim natural do foco 'salto' (bar 184, autoPlay). --filter Sol_Quadro.</summary>
        [UnityTest, Explicit, Timeout(240000)]
        public IEnumerator Sol_Quadro()
        {
            GameDirector.BeforeStart = d => { d.startSb = 160; d.autoPlay = true; d.startOnPress = false; };
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;
            var dir = Object.FindFirstObjectByType<GameDirector>();
            System.Reflection.FieldInfo sunF = null;
            foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies()) { var t = asm.GetType("LevantaBoi.Rendering.PSXFeature"); if (t != null) { sunF = t.GetField("Sun"); break; } }
            Assert.IsNotNull(sunF, "PSXFeature.Sun");
            dir.events.FocusEnter += e => Debug.Log($"[Sol] enter {e.id} sb={e.sb:0.0}");
            dir.events.FocusExit += e => Debug.Log($"[Sol] exit {e.id} ok={e.ok} sb={e.sb:0.0}");
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/previa"));
            float t0 = Time.realtimeSinceStartup;
            while (((Vector4)sunF.GetValue(null)).w < 0.5f && dir.Ctx.SbNow < 194 && Time.realtimeSinceStartup - t0 < 180) yield return null;
            if (((Vector4)sunF.GetValue(null)).w < 0.5f)
            {   // sem o foco natural na fatia: dispara na mao (PSXVfx.SunFrame) para checar o visual
                Debug.Log("[Sol] foco salto nao saiu ate sb 194; disparo manual");
                var vfx = Object.FindFirstObjectByType(System.Type.GetType("LevantaBoi.Rendering.PSXVfx, " + sunF.DeclaringType.Assembly.FullName));
                Assert.IsNotNull(vfx, "PSXVfx");
                vfx.GetType().GetMethod("SunFrame").Invoke(vfx, new object[] { 3f, 0.3f });
                for (int k = 0; k < 2; k++) yield return null;
            }
            Debug.Log($"[Sol] sb={dir.Ctx.SbNow:0.000} sun={(Vector4)sunF.GetValue(null)}");
            Assert.Greater(((Vector4)sunF.GetValue(null)).w, 0.5f, "o quadro do sol nao disparou (foco salto ok?)");
            for (int k = 0; k < 3; k++) yield return null;
            Save(Camera.main, Path.Combine(outDir, "sol_quadro.png"));
            float t1 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t1 < 1.3f) yield return null;
            Save(Camera.main, Path.Combine(outDir, "sol_depois.png"));
            GameDirector.BeforeStart = null;
        }

        /// <summary>ARTE (REV_ARTE #21): troca de paleta em dissolve Bayer. Forca ClipLookDriver.Set(nova, false) e fotografa no meio do blend. --filter Wipe_Paleta.</summary>
        [UnityTest, Explicit, Timeout(200000)]
        public IEnumerator Wipe_Paleta()
        {
            GameDirector.BeforeStart = d => { d.startSb = 30; d.autoPlay = true; d.startOnPress = false; };
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;
            var dir = Object.FindFirstObjectByType<GameDirector>();
            float t0 = Time.realtimeSinceStartup; while (dir.Ctx.SbNow < 36 && Time.realtimeSinceStartup - t0 < 120) yield return null;
            System.Type lt = null; foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies()) { lt = asm.GetType("LevantaBoi.Rendering.ClipLookDriver"); if (lt != null) break; }
            var drv = Object.FindFirstObjectByType(lt); Assert.IsNotNull(drv, "ClipLookDriver");
            var bl = lt.GetField("blendSeconds"); bl.SetValue(drv, 4f);
            lt.GetMethod("Set", new[] { typeof(string), typeof(bool), typeof(string) }).Invoke(drv, new object[] { "ladeira_sol", false, "mirante" });
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/previa"));
            var cam = Camera.main; var pos = cam.transform.position; var rot = cam.transform.rotation;
            foreach (var (wait, name) in new[] { (1.6f, "wipe_meio.png"), (3.2f, "wipe_fim.png") })
            {
                float t1 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t1 < wait - (name == "wipe_fim.png" ? 1.6f : 0)) yield return null;
                Debug.Log($"[Wipe] {name} wipe={Shader.GetGlobalVector("_PSX_Wipe")}");
                cam.transform.SetPositionAndRotation(pos, rot); cam.Render(); Save(cam, Path.Combine(outDir, name));
            }
            bl.SetValue(drv, 1f);
            GameDirector.BeforeStart = null;
        }

        /// <summary>ARTE (REV_ARTE #20): brilho dos espelhos do Tonho na batida (fases 0 e 1). --filter Espelho_Brilho.</summary>
        [UnityTest, Explicit, Timeout(200000)]
        public IEnumerator Espelho_Brilho()
        {
            GameDirector.BeforeStart = d => { d.startSb = 56; d.autoPlay = true; d.startOnPress = false; };
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;
            var dir = Object.FindFirstObjectByType<GameDirector>();
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/previa"));
            float t0 = Time.realtimeSinceStartup;
            foreach (var (sb, name) in new[] { (60.56, "espelho_a.png"), (62.01, "espelho_b.png"), (62.2, "espelho_c.png") })
            {
                while (dir.Ctx.SbNow < sb && Time.realtimeSinceStartup - t0 < 150) yield return null;
                yield return new WaitForEndOfFrameShim();
                System.Type vt = null; foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies()) { vt = asm.GetType("LevantaBoi.Rendering.PSXVfx"); if (vt != null) break; }
                var vfx = Object.FindFirstObjectByType(vt); var mir = vt.GetField("mirrors", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(vfx) as System.Collections.ICollection;
                Debug.Log($"[Espelho] {name} sb={dir.Ctx.SbNow:0.000} beat={Shader.GetGlobalFloat("_BeatPhase"):0.000} espelhos={mir?.Count}");
                Save(Camera.main, Path.Combine(outDir, name));
            }
            GameDirector.BeforeStart = null;
        }
        class WaitForEndOfFrameShim : CustomYieldInstruction { int f = Time.frameCount; public override bool keepWaiting => Time.frameCount == f; }

        /// <summary>ARTE (polimento): abertura como fim de tarde. Quadros em sb 12, 20, 30, 40. --filter Abertura_Tarde.</summary>
        [UnityTest, Explicit, Timeout(200000)]
        public IEnumerator Abertura_Tarde()
        {
            GameDirector.BeforeStart = d => { d.startSb = 0; d.autoPlay = true; d.startOnPress = false; };
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;
            var dir = Object.FindFirstObjectByType<GameDirector>();
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/previa/secoes"));
            float t0 = Time.realtimeSinceStartup;
            foreach (var sb in new[] { 12.0, 20.0, 30.0, 40.0 })
            {
                while (dir.Ctx.SbNow < sb && Time.realtimeSinceStartup - t0 < 150) yield return null;
                yield return null;
                Save(Camera.main, Path.Combine(outDir, $"abertura_sb{(int)(sb * 10):0000}.png"));
            }
            GameDirector.BeforeStart = null;
        }

        /// <summary>ARTE: gancho _PSX_Rewind do pos (JUICE, rebobinar VHS): linhas + rasgo, 3 quadros. --filter Rebobinar_VHS.</summary>
        [UnityTest, Explicit, Timeout(200000)]
        public IEnumerator Rebobinar_VHS()
        {
            GameDirector.BeforeStart = d => { d.startSb = 36; d.autoPlay = true; d.startOnPress = false; };
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;
            var dir = Object.FindFirstObjectByType<GameDirector>();
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/previa"));
            float t0 = Time.realtimeSinceStartup;
            while (dir.Ctx.SbNow < 44 && Time.realtimeSinceStartup - t0 < 150) yield return null;
            var id = Shader.PropertyToID("_PSX_Rewind");
            var looks = new[] { new Vector4(0, 0, 0, 0), new Vector4(1, 0.1f, 6, 0.4f), new Vector4(1, 0.45f, 6, 0.4f), new Vector4(1, 0.3f, 0, 0.4f) };
            for (int k = 0; k < looks.Length; k++)
            {
                Shader.SetGlobalVector(id, looks[k]); yield return null; yield return null;
                Save(Camera.main, Path.Combine(outDir, $"rebobinar_{k}.png"));
            }
            Shader.SetGlobalVector(id, Vector4.zero);
            GameDirector.BeforeStart = null;
        }

        /// <summary>ARTE: espelhos (papel 15) cintilando em 4 quadros na batida. Camera parada perto do chapeu, _BeatPhase forcado
        /// por quadro (mesmo frame: so o brilho muda). Tonho e, se houver, Zefa. --filter Espelho_Cintila.</summary>
        [UnityTest, Explicit, Timeout(200000)]
        public IEnumerator Espelho_Cintila()
        {
            GameDirector.BeforeStart = d => { d.startSb = 36; d.autoPlay = true; d.startOnPress = false; };
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;
            var dir = Object.FindFirstObjectByType<GameDirector>();
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/previa"));
            float t0 = Time.realtimeSinceStartup;
            while (dir.Ctx.SbNow < 44 && Time.realtimeSinceStartup - t0 < 150) yield return null;
            yield return null;
            var cam = Camera.main; var pos0 = cam.transform.position; var rot0 = cam.transform.rotation; float fov0 = cam.fieldOfView;
            foreach (var who in new[] { "Tonho", "Zefa" })
            {
                Transform hat = null;
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                    if (t.name == "hat" && t.root.name.StartsWith(who)) { hat = t; break; }
                if (!hat) { Debug.Log($"[Cintila] sem chapeu de {who}"); continue; }
                var b = new Bounds(hat.position, Vector3.zero); foreach (var r in hat.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                var fwd = hat.root.forward; fwd.y = 0; if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward; fwd.Normalize();
                cam.transform.position = b.center + fwd * 2.2f + Vector3.up * 0.15f; cam.transform.LookAt(b.center); cam.fieldOfView = 30;
                for (int k = 0; k < 4; k++)
                {
                    Shader.SetGlobalFloat("_BeatPhase", 44f + k * 0.5f);
                    cam.Render(); Save(cam, Path.Combine(outDir, $"cintila_{who.ToLowerInvariant()}_{k}.png"));
                }
                Debug.Log($"[Cintila] {who} chapeu {b.center} tam {b.size}");
            }
            cam.transform.SetPositionAndRotation(pos0, rot0); cam.fieldOfView = fov0;
            GameDirector.BeforeStart = null;
        }

        static void Save(Camera cam, string path)
        {
            var rt = cam.targetTexture; var prev = RenderTexture.active; RenderTexture.active = rt;
            var img = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false); img.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); img.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(path, img.EncodeToPNG());
        }
}
}
