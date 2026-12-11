using System.IO;
using LevantaBoi.Gameplay;
using LevantaBoi.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LevantaBoi.EditorTools
{
    /// <summary>
    /// Previa sem Play Mode: monta o cenario da fatia em modo de edicao e fotografa alguns momentos no RT 480x270
    /// (com o PSXFeature). Para conferir o visual em batch. Saida: Docs/previa/*.png (fora de Assets).
    /// Batch: unity run . -- -executeMethod LevantaBoi.EditorTools.SlicePreview.Shots
    /// </summary>
    public static class SlicePreview
    {
        [MenuItem("LevantaBoi/Previa da Fatia (PNG)")]
        public static void Shots()
        {
            Debug.Log("[Previa] pipeline=" + UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline?.name + " q=" + QualitySettings.GetQualityLevel());
            var scene = EditorSceneManager.OpenScene(SliceSceneBuilder.ScenePath, OpenSceneMode.Single);
            var dir = Object.FindFirstObjectByType<GameDirector>();
            var look = Object.FindFirstObjectByType<ClipLookDriver>();
            var cam = Camera.main;
            var map = dir.timeline.BuildBeatMap();
            var tr = new TrackSampler(dir.timeline, map);
            var chart = RunChart.Compile(dir.timeline, dir.song, dir.clips);
            dir.world.Build(tr, map, chart, 8, 108, dir.timeline.setPieces);
            dir.world.BuildArena(tr.ArenaCenter, out _);
            dir.tonho.EnsureBuilt(); dir.boi.EnsureBuilt();
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/previa"));
            Directory.CreateDirectory(outDir);
            var rt = new RenderTexture(480, 270, 24, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point };
            Shader.SetGlobalVector("_PSX_SnapGrid", new Vector4(240, 135, 1, 0));

            void Chase(string name, double sb, string pal, float back = 11.5f, float up = 3.6f, float x = 0)
            {
                float tb = (float)map.TB(sb);
                var s = tr.Sample(tb);
                dir.tonho.SetPose(s.Lateral(x), s.tangent, 0, 0, 0);
                dir.boi.SetPose(tr.Sample(tb + 4).Lateral(-1.5f), tr.Sample(tb + 4).tangent, 0, 0, 0);
                var a = tr.Sample(tb - back / 4); var b = tr.Sample(tb + 3);
                cam.transform.position = a.pos + a.side * x * 0.25f + Vector3.up * up;
                cam.transform.LookAt(b.pos + b.side * x * 0.25f + Vector3.up * 0.8f);
                cam.fieldOfView = 60;
                Shoot(name, pal);
            }

            void Shoot(string name, string pal)
            {
                look.Set(pal, true);
                cam.backgroundColor = Shader.GetGlobalColor("_PSX_Sky1");
                cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(480, 270, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 480, 270), 0, 0); tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(outDir, name + ".png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                Debug.Log("[Previa] " + name);
            }

            Chase("01_cortejo_sb24", 24, "rua_manha");
            Chase("02_tunel_sb60", 60, "rua_tarde", 9.5f, 2.7f, 1.2f);
            Chase("03_telhados_sb88", 88, "rua_tarde", 14, 5.2f);
            // roda: duelo de frente a frente
            var c = tr.ArenaCenter; var end = tr.Sample(tr.TbEnd - 4); var axis = new Vector3(end.tangent.x, 0, end.tangent.z).normalized;
            dir.tonho.SetPose(c - axis * 3.2f, axis, 0, 0, 0); dir.boi.SetPose(c + axis * 3.2f, -axis, 0, 0, 0);
            var side = new Vector3(axis.z, 0, -axis.x);
            cam.transform.position = c + side * 9.5f + Vector3.up * 3.2f - axis * 2.5f; cam.transform.LookAt(c + Vector3.up * 1.1f); cam.fieldOfView = 40;
            Shoot("04_roda_duelo", "roda_a");
            // close do Tonho (personagem)
            var tp = c - axis * 3.2f;
            cam.transform.position = tp + axis * 3.2f + side * 1.2f + Vector3.up * 1.6f; cam.transform.LookAt(tp + Vector3.up * 1.3f); cam.fieldOfView = 34;
            Shoot("05_tonho_close", "roda_a");
            Object.DestroyImmediate(rt);
            EditorSceneManager.OpenScene(SliceSceneBuilder.ScenePath, OpenSceneMode.Single);   // descarta sem salvar
        }
    }
}
