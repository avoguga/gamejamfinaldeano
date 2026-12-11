using System.Collections.Generic;
using System.IO;
using System.Reflection;
using LevantaBoi.Core;
using LevantaBoi.Gameplay;
using LevantaBoi.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LevantaBoi.EditorTools
{
    /// <summary>
    /// ANIMADOR: anim.json (Blender, Tools~/blender/anim/export.py) -> SO_Anim, e folhas de quadros dos passos no motor.
    /// Batch: unity run . -- -executeMethod LevantaBoi.EditorTools.AnimTools.CaptureStrips [-animclips corrida,pisada]
    /// Saida: Docs/previa/anim/strip_&lt;rig&gt;_&lt;passo&gt;.png (fora de Assets).
    /// </summary>
    public static class AnimTools
    {
        public const string AnimPath = "Assets/_Project/ScriptableObjects/Fatia/SO_Anim.asset";
        public const string AnimJson = "Assets/_Project/Data/Import/anim.json";

        [MenuItem("LevantaBoi/Arte/Importar animacao assada (SO_Anim)")]
        static void ImportMenu() { var a = Import(); Debug.Log($"[Anim] {a.clips.Count} clipes, {a.rigs.Count} rigs"); }

        public static AnimClipsSO Import()
        {
            if (!File.Exists(AnimJson)) return null;
            Directory.CreateDirectory(Path.GetDirectoryName(AnimPath));
            var so = AssetDatabase.LoadAssetAtPath<AnimClipsSO>(AnimPath);
            if (!so)
            {
                so = ScriptableObject.CreateInstance<AnimClipsSO>();
                AssetDatabase.CreateAsset(so, AnimPath);
                so = AssetDatabase.LoadAssetAtPath<AnimClipsSO>(AnimPath);
            }
            so.LoadJson(File.ReadAllText(AnimJson));
            EditorUtility.SetDirty(so);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<AnimClipsSO>(AnimPath);
        }

        // ------------------------------------------------------------ folha de quadros no motor
        struct Job { public string rig, name, idle, move; public float speed, from, to, hit, len; public int alt; }

        static readonly Job[] Jobs =
        {
            new Job { rig = "tonho", name = "corrida", idle = "run", speed = 1, from = 0, to = 2 },
            new Job { rig = "tonho", name = "pisada", idle = "pisada", from = 0, to = 2 },
            new Job { rig = "tonho", name = "corte", idle = "pisada", move = "corte", from = 0, to = 1.34f, hit = 0.5f },
            new Job { rig = "tonho", name = "corteB", idle = "pisada", move = "corte", alt = 1, from = 0, to = 1.34f, hit = 0.5f },
            new Job { rig = "tonho", name = "giro", idle = "pisada", move = "giro", from = 0, to = 1.17f, hit = 0.5f },
            new Job { rig = "dede", name = "pisada", idle = "pisada", from = 0, to = 2 },
            new Job { rig = "dede", name = "mascGinga", idle = "mascGinga", from = 0, to = 2 },
            new Job { rig = "dede", name = "mascGolpe", idle = "mascGinga", move = "mascGolpe", from = 0, to = 1.67f, hit = 0.5f, len = 1.5f },
            new Job { rig = "tonho", name = "corteForte", idle = "pisada", move = "corteForte", from = 0, to = 1.17f, hit = 0f, len = 1 },
            new Job { rig = "tonho", name = "tesoura", idle = "pisada", move = "tesoura", from = 0, to = 1.17f, hit = 0.5f },
            new Job { rig = "tonho", name = "estocada", idle = "pisada", move = "estocada", from = 0, to = 2.17f, hit = 1f, len = 2 },
            new Job { rig = "tonho", name = "tropeco", idle = "pisada", move = "tropeco", from = 0, to = 2.17f, len = 2 },
            new Job { rig = "tonho", name = "toureio", idle = "pisada", move = "toureio", from = 0, to = 2.17f, hit = 0.5f, len = 2 },
            new Job { rig = "tonho", name = "mascGolpe", idle = "mascGinga", move = "mascGolpe", from = 0, to = 1.67f, hit = 0.5f, len = 1.5f },
            new Job { rig = "tonho", name = "mascGinga", idle = "mascGinga", from = 0, to = 2 },
            new Job { rig = "boi", name = "bambole", idle = "bambole", from = 0, to = 2 },
            new Job { rig = "boi", name = "correPovo", idle = "run", speed = 1, from = 0, to = 1 },
            new Job { rig = "boi", name = "investida", idle = "bambole", move = "investida", from = 0, to = 1.67f, hit = 0.5f, len = 1.5f },
            new Job { rig = "boi", name = "chifrada", idle = "bambole", move = "chifrada", from = 0, to = 1.17f, hit = 0.5f },
            new Job { rig = "boi", name = "apanha", idle = "bambole", move = "hit", from = 0, to = 1.17f, len = 1 },
            new Job { rig = "boi", name = "cai", idle = "caido", move = "cai", from = 0, to = 1.67f, len = 1.5f },
            new Job { rig = "boi", name = "levanta", idle = "bambole", move = "levanta", from = 0, to = 2.17f, len = 2 },
        };

        public static void CaptureStrips()
        {
            string only = null; var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-animclips") only = "," + args[i + 1] + ",";
            var scene = EditorSceneManager.OpenScene(SliceSceneBuilder.ScenePath, OpenSceneMode.Single);
            var anim = Import();   // depois de abrir a cena: OpenScene(Single) descarta SOs recem-criados
            var dir = Object.FindFirstObjectByType<GameDirector>();
            var look = Object.FindFirstObjectByType<ClipLookDriver>();
            var cam = Camera.main; cam.allowHDR = false;
            var map = dir.timeline.BuildBeatMap();
            var tr = new TrackSampler(dir.timeline, map);
            var chart = RunChart.Compile(dir.timeline, dir.song, dir.clips);
            dir.world.Build(tr, map, chart, 8, 108, dir.timeline.setPieces);
            dir.world.BuildArena(tr.ArenaCenter, out _);
            dir.tonho.clips = anim; dir.boi.clips = anim;
            dir.tonho.EnsureBuilt(); dir.boi.EnsureBuilt();
            var pf = typeof(ActorRig).GetField("player", BindingFlags.NonPublic | BindingFlags.Instance);
            var tp = (DancePlayer)pf.GetValue(dir.tonho);
            var bp = (DancePlayer)pf.GetValue(dir.boi);
            Debug.Log("[Anim] Tonho assado: " + (tp != null && tp.UsesBaked) + " Boi assado: " + (bp != null && bp.UsesBaked) + " clips=" + (anim ? anim.clips.Count : -1) + " rigs=" + (anim ? anim.rigs.Count : -1) + " pisada=" + (anim ? anim.Get("person", "pisada") != null : false) + " rigClips=" + (dir.tonho.clips ? "ok" : "null") + " type=" + tp?.type);

            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/previa/anim"));
            Directory.CreateDirectory(outDir);
            const int W = 200, H = 270;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point };
            Shader.SetGlobalVector("_PSX_SnapGrid", new Vector4(W / 2, H / 2, 1, 0));
            var c = tr.ArenaCenter; var end = tr.Sample(tr.TbEnd - 4); var axis = new Vector3(end.tangent.x, 0, end.tangent.z).normalized;
            var side = new Vector3(axis.z, 0, -axis.x);
            var posT = c - axis * 1f; var posB = c + side * 7f - axis * 2f;   // Boi longe das paredes (na investida ele avanca ~1,2 m)
            dir.tonho.SetPose(posT, axis, 0, 0, 0); dir.boi.SetPose(posB, axis, 0, 0, 0);
            // Dede (mascarado com postura propria, curvado ~20 graus): ator extra so para a captura, longe dos outros
            var posD = c - side * 7f - axis * 2f; DancePlayer dp = null; ActorRig dede = null;
            var dedeModel = CharacterKitBuilder.Model("dede");
            if (dedeModel)
            {
                var dgo = new GameObject("Captura_dede") { hideFlags = HideFlags.DontSave };
                dede = dgo.AddComponent<ActorRig>(); dede.kind = ActorRig.Kind.Mascarado; dede.model = dedeModel; dede.dance = dir.tonho.dance; dede.clips = dir.tonho.clips;
                dede.EnsureBuilt(); dede.SetPose(posD, axis, 0, 0, 0); dp = (DancePlayer)pf.GetValue(dede);
                Debug.Log("[Anim] Dede assado: " + (dp != null && dp.UsesBaked) + " postura=" + dp?.posture);
            }
            else Debug.LogWarning("[Anim] sem modelo dede");
            look.Set("roda_a", true);

            // Em batch, sem player loop, o SkinnedMeshRenderer nao re-esfola entre Render(): a malha esfolada ficava congelada
            // na 1a pose (bracos/pernas parados, so as pecas rigidas mexiam). Troca cada SMR por uma copia assada por quadro.
            var skins = new List<(SkinnedMeshRenderer smr, Mesh mesh)>();
            foreach (var smr in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!smr.transform.IsChildOf(dir.tonho.transform) && !smr.transform.IsChildOf(dir.boi.transform) && !(dede && smr.transform.IsChildOf(dede.transform))) continue;
                var go = new GameObject(smr.name + "_assado"); go.hideFlags = HideFlags.DontSave;
                go.transform.SetParent(smr.transform, false);
                var mesh = new Mesh { name = smr.name + "_assado" };
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = smr.sharedMaterials;
                var mpb = new MaterialPropertyBlock(); smr.GetPropertyBlock(mpb); mr.SetPropertyBlock(mpb);
                smr.enabled = false; skins.Add((smr, mesh));
            }
            void BakeSkins() { foreach (var (smr, mesh) in skins) smr.BakeMesh(mesh, false); }   // sem escala: o filho herda a do SMR

            foreach (var j in Jobs)
            {
                if (only != null && !only.Contains("," + j.name + ",")) continue;
                if (j.rig == "dede" && dp == null) continue;
                bool boi = j.rig == "boi"; var pl = boi ? bp : j.rig == "dede" ? dp : tp; var pos = boi ? posB + axis * 0.5f : j.rig == "dede" ? posD : posT; float k = boi ? 2.0f : 1f;
                var views = new[] { (axis * 3.6f * k + side * 2.2f * k + Vector3.up * 1.0f * k, 34f), (side * 4.4f * k + Vector3.up * 0.9f, 32f), (-axis * 4.2f * k + side * 1.2f * k + Vector3.up * 2.6f * k, 36f) };
                int n = Mathf.RoundToInt((j.to - j.from) * 6);
                var sheet = new Texture2D(W * n, H * views.Length, TextureFormat.RGB24, false);
                for (int f = 0; f < n; f++)
                {
                    double sb = 100 + j.from + f / 6.0 + 1e-4;
                    pl.Apply(sb, 1f / 12, j.idle, j.speed, j.move, 100 + j.from, 100 + j.hit, j.len > 0 ? j.len : 1, j.alt);
                    BakeSkins();
                    for (int v = 0; v < views.Length; v++)
                    {
                        cam.transform.position = pos + views[v].Item1; cam.transform.LookAt(pos + Vector3.up * (boi ? 1.2f : 0.95f)); cam.fieldOfView = views[v].Item2;
                        cam.backgroundColor = Shader.GetGlobalColor("_PSX_Sky1");
                        cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
                        var prev = RenderTexture.active; RenderTexture.active = rt;
                        sheet.ReadPixels(new Rect(0, 0, W, H), f * W, (views.Length - 1 - v) * H); RenderTexture.active = prev;
                    }
                }
                sheet.Apply();
                File.WriteAllBytes(Path.Combine(outDir, "strip_" + j.rig + "_" + j.name + ".png"), sheet.EncodeToPNG());
                Object.DestroyImmediate(sheet);
                Debug.Log("[Anim] strip " + j.name + " " + n + " quadros");
            }
            Object.DestroyImmediate(rt);
            EditorSceneManager.OpenScene(SliceSceneBuilder.ScenePath, OpenSceneMode.Single);   // descarta sem salvar
        }
    }
}
