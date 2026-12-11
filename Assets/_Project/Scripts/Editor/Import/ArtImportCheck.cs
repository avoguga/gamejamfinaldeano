using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace LevantaBoi.EditorTools
{
    /// <summary>
    /// Checks the .glb imported by glTFast (Art/Models/**): every asset loads, triangle count, materials,
    /// and the 14-pivot rig for characters. Writes Tools~/export/unity_import_report.json.
    /// Batch: Unity -batchmode -quit -projectPath . -executeMethod LevantaBoi.EditorTools.ArtImportCheck.Run
    /// </summary>
    public static class ArtImportCheck
    {
        static readonly string[] Rig = { "body", "hips", "chest", "head", "hatPivot", "thighL", "shinL", "footL", "thighR", "shinR", "footR", "uArmL", "fArmL", "handL", "uArmR", "fArmR", "handR" };
        static readonly string[] Crowd = { "body", "armL", "armR" }; // povo* (ActorRig Kind.Povo): palm pivots + 0..n optional hat_*

        [MenuItem("LevantaBoi/Arte/Verificar modelos importados")]
        public static void Run()
        {
            AssetDatabase.Refresh();
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/_Project/Art/Textures/PSX", "Assets/_Project/Art/Textures/LUT" }))
                AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(g), ImportAssetOptions.ForceUpdate); // apply ArtImportPostprocessor
            var sb = new StringBuilder("[\n");
            int bad = 0, n = 0;
            foreach (var path in Directory.GetFiles("Assets/_Project/Art/Models", "*.glb", SearchOption.AllDirectories))
            {
                string p = path.Replace('\\', '/');
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                string name = Path.GetFileNameWithoutExtension(p);
                if (go == null) { bad++; sb.Append($" {{\"name\":\"{name}\",\"error\":\"not imported\"}},\n"); Debug.LogError("[ArtImportCheck] not imported: " + p); continue; }
                int tris = 0; var mats = new HashSet<string>(); int renderers = 0;
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh) tris += mf.sharedMesh.triangles.Length / 3;
                foreach (var sm in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (sm.sharedMesh) tris += sm.sharedMesh.triangles.Length / 3; // skinned cast (modelador)
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) { renderers++; foreach (var m in r.sharedMaterials) if (m) mats.Add(m.name); }
                var missing = new List<string>();
                bool isChar = p.Contains("/Characters/") && !name.StartsWith("povo") && name != "boi";
                bool isCrowd = p.Contains("/Characters/") && name.StartsWith("povo");
                if (isChar || isCrowd) { var all = new HashSet<string>(); foreach (var t in go.GetComponentsInChildren<Transform>(true)) all.Add(t.name); foreach (var k in isChar ? Rig : Crowd) if (!all.Contains(k)) missing.Add(k); }
                if (isCrowd)
                {   // crowd budget = what one instance shows: body + arms + the LARGEST hat_* (ActorRig shows 0 or 1 hat). Ficha povo.md: LOD0 <= 250.
                    int baseTris = 0, hatMax = 0;
                    foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (!mf.sharedMesh) continue; int t = mf.sharedMesh.triangles.Length / 3; bool hat = false;
                        for (var q = mf.transform; q != null && q != go.transform; q = q.parent) if (q.name.StartsWith("hat_")) { hat = true; break; }
                        if (hat) hatMax = Mathf.Max(hatMax, t); else baseTris += t;
                    }
                    if (baseTris + hatMax > 250) missing.Add("budget>250 (visible " + (baseTris + hatMax) + ")");
                }
                bool uv2 = false; foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh && mf.sharedMesh.uv2 != null && mf.sharedMesh.uv2.Length > 0) { uv2 = true; break; }
                if (!uv2) foreach (var sm in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (sm.sharedMesh && sm.sharedMesh.uv2 != null && sm.sharedMesh.uv2.Length > 0) { uv2 = true; break; }
                if (missing.Count > 0) bad++;
                n++;
                sb.Append($" {{\"name\":\"{name}\",\"tris\":{tris},\"renderers\":{renderers},\"materials\":{mats.Count},\"uv1InkRole\":{(uv2 ? "true" : "false")},\"missingPivots\":[{string.Join(",", missing.ConvertAll(s => "\"" + s + "\""))}]}},\n");
            }
            string json = sb.ToString().TrimEnd('\n', ',') + "\n]\n";
            Directory.CreateDirectory("Tools~/export");
            File.WriteAllText("Tools~/export/unity_import_report.json", json);
            Debug.Log($"[ArtImportCheck] {n} models ok, {bad} with problems -> Tools~/export/unity_import_report.json");
        }
    }
}
