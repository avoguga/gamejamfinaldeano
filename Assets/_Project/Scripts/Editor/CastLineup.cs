using System.IO;
using LevantaBoi.Core;
using LevantaBoi.Gameplay;
using LevantaBoi.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LevantaBoi.EditorTools
{
    /// <summary>
    /// MODELADOR: the whole cast in a line on the roda floor, photographed with the game's PSX pipeline (RT 480x270), so the
    /// models are judged in engine before they are placed in scenes. Tonho, Boi (BoiScale), masc1, masc2, biluca, kel, dede and
    /// 3 povo variants. Shots: roda (high, like the duel cameras), largo (eye level), run (chase camera from behind).
    /// Edit mode (no verlet ribbons: the static *_strip meshes are hidden by ActorRig). Output: Docs/previa/elenco_*.png.
    /// Batch: unity run . -- -executeMethod LevantaBoi.EditorTools.CastLineup.Shots
    /// </summary>
    public static class CastLineup
    {
        static readonly (string id, ActorRig.Kind kind)[] Cast =
        {
            ("masc1", ActorRig.Kind.Mascarado), ("biluca", ActorRig.Kind.Mascarado), ("kel", ActorRig.Kind.Mascarado), ("tonho", ActorRig.Kind.Tonho),
            ("boi", ActorRig.Kind.Boi), ("dede", ActorRig.Kind.Mascarado), ("masc2", ActorRig.Kind.Mascarado),
            ("povo", ActorRig.Kind.Povo), ("povo_leque", ActorRig.Kind.Povo), ("povo_crianca", ActorRig.Kind.Povo),
        };

        [MenuItem("LevantaBoi/Arte/Elenco em fila (PNG)")]
        public static void Shots()
        {
            EditorSceneManager.OpenScene(SliceSceneBuilder.ScenePath, OpenSceneMode.Single);
            var dir = Object.FindFirstObjectByType<GameDirector>();
            var look = Object.FindFirstObjectByType<ClipLookDriver>();
            var cam = Camera.main; cam.allowHDR = false;
            var map = dir.timeline.BuildBeatMap();
            var tr = new TrackSampler(dir.timeline, map);
            var chart = RunChart.Compile(dir.timeline, dir.song, dir.clips);
            dir.world.Build(tr, map, chart, 8, 108, dir.timeline.setPieces);
            dir.world.BuildArena(tr.ArenaCenter, out _);
            dir.tonho.gameObject.SetActive(false); dir.boi.gameObject.SetActive(false);

            var c = tr.ArenaCenter; var end = tr.Sample(tr.TbEnd - 4);
            var axis = new Vector3(end.tangent.x, 0, end.tangent.z).normalized; var side = new Vector3(axis.z, 0, -axis.x);
            var rigs = new ActorRig[Cast.Length];
            float span = 1.25f, x0 = -(Cast.Length - 1) * span * 0.5f;
            for (int i = 0; i < Cast.Length; i++)
            {
                var (id, kind) = Cast[i];
                var go = new GameObject("Elenco_" + id) { hideFlags = HideFlags.DontSave };
                var ar = go.AddComponent<ActorRig>();
                ar.kind = kind; ar.model = CharacterKitBuilder.Model(id); ar.dance = dir.tonho.dance; ar.clips = dir.tonho.clips;
                if (!ar.model) Debug.LogWarning("[Elenco] sem modelo: " + id);
                ar.EnsureBuilt(); rigs[i] = ar;
            }
            void Place(Vector3 facing)
            {
                for (int i = 0; i < rigs.Length; i++)
                {
                    float extra = Cast[i].id == "boi" ? 1.2f : 0f, pre = i > 4 ? 1.2f : 0f;   // the Boi is long: give it room
                    rigs[i].SetPose(c + side * (x0 + i * span + extra * 0.5f + pre * 0.5f - 0.6f), facing, 0, 0, 0);
                }
            }
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/previa"));
            Directory.CreateDirectory(outDir);
            var rt = new RenderTexture(480, 270, 24, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point };
            Shader.SetGlobalVector("_PSX_SnapGrid", new Vector4(240, 135, 1, 0));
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
                Debug.Log("[Elenco] " + name);
            }
            // roda: high three-quarter, like the duel cameras (characters face the camera)
            Place(-axis);
            cam.transform.position = c - axis * 10.5f + Vector3.up * 6.0f; cam.transform.LookAt(c + Vector3.up * 0.7f); cam.fieldOfView = 46;
            Shoot("elenco_roda", "roda_a");
            // largo: eye level, three-quarter
            Place((-axis + side * 0.6f).normalized);
            cam.transform.position = c - axis * 9.5f + Vector3.up * 1.6f; cam.transform.LookAt(c + Vector3.up * 1.0f); cam.fieldOfView = 50;
            Shoot("elenco_largo", "rua_tarde");
            // run: chase camera from behind (backs, hats, ribbons' anchors)
            Place(axis);
            cam.transform.position = c - axis * 8.5f + Vector3.up * 3.6f; cam.transform.LookAt(c + axis * 3f + Vector3.up * 0.8f); cam.fieldOfView = 60;
            Shoot("elenco_corrida", "rua_manha");
            foreach (var r in rigs) if (r) Object.DestroyImmediate(r.gameObject);
            Object.DestroyImmediate(rt);
            EditorSceneManager.OpenScene(SliceSceneBuilder.ScenePath, OpenSceneMode.Single);   // discard without saving
        }
    }
}
