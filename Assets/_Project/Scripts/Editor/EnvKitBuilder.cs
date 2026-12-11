using System.IO;
using LevantaBoi.Core;
using LevantaBoi.Gameplay;
using UnityEditor;
using UnityEngine;

namespace LevantaBoi.EditorTools
{
    /// <summary>
    /// Monta/atualiza o SO_EnvKit: carrega cada .glb de cenario (glTFast), mede os limites pelas malhas
    /// (sharedMesh.bounds com as matrizes dos nos, relativo a raiz) e preenche as entradas.
    /// Uso no montador da cena: world.kit = EnvKitBuilder.BuildKit();
    /// </summary>
    public static class EnvKitBuilder
    {
        public const string AssetPath = "Assets/_Project/ScriptableObjects/Fatia/SO_EnvKit.asset";
        const string M = "Assets/_Project/Art/Models/";

        static readonly (string id, string path)[] Items =
        {
            ("casa_porta", M + "Env/env_casa_porta.glb"),
            ("casa_meia", M + "Env/env_casa_meia.glb"),
            ("casa_orn", M + "Env/env_casa_orn.glb"),
            ("casa_sobrado", M + "Env/env_casa_sobrado.glb"),
            ("casa_laje", M + "Env/env_casa_laje.glb"),
            ("casa_esquina", M + "Env/env_casa_esquina.glb"),
            ("casa_azulejo", M + "Env/env_casa_azulejo.glb"),
            ("casa_esquina_esq", M + "Env/env_casa_esquina_esq.glb"),
            ("roda_velas", M + "Env/env_roda_velas.glb"),
            ("bandeirinhas_seg6", M + "Env/env_bandeirinhas_seg6.glb"),
            ("estandarte", M + "Env/env_estandarte.glb"),
            ("vagalumes_fita", M + "Env/env_vagalumes_fita.glb"),
            ("fogos_estouro", M + "Env/env_fogos_estouro.glb"),
            ("fogos_chuveiro", M + "Env/env_fogos_chuveiro.glb"),
            ("serpentinas", M + "Env/env_serpentinas.glb"),
            ("sobrado3", M + "Env/env_sobrado3.glb"),
            ("vela", M + "Env/env_vela.glb"),
            ("lanterna_papel", M + "Env/env_lanterna_papel.glb"),
            ("igreja", M + "Env/env_igreja.glb"),
            ("coqueiro", M + "Env/env_coqueiro.glb"),
            ("poste", M + "Env/env_poste.glb"),
            ("arco_bandeirinhas", M + "Env/env_arco_bandeirinhas.glb"),
            ("arco_portal", M + "Env/env_arco_portal.glb"),
            ("cordao_lanternas", M + "Env/env_cordao_lanternas.glb"),
            ("banco", M + "Props/prop_banco.glb"),
            ("carroca", M + "Props/prop_carroca.glb"),
            ("cesto", M + "Props/prop_cesto.glb"),
            ("platibanda", M + "Props/prop_platibanda.glb"),
            ("povo", M + "Characters/povo.glb"),
            ("povo_leque", M + "Characters/povo_leque.glb"),
            ("povo_crianca", M + "Characters/povo_crianca.glb"),
            ("povo_idoso", M + "Characters/povo_idoso.glb"),
            ("povo_vaqueiro", M + "Characters/povo_vaqueiro.glb"),
        };

        [MenuItem("LevantaBoi/Montar Kit de Cenario (SO_EnvKit)")]
        public static void Menu() { var k = BuildKit(); Selection.activeObject = k; }

        public static EnvKitSO BuildKit()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
            var kit = AssetDatabase.LoadAssetAtPath<EnvKitSO>(AssetPath);
            if (!kit)
            {
                kit = ScriptableObject.CreateInstance<EnvKitSO>();
                AssetDatabase.CreateAsset(kit, AssetPath);
            }
            // preserva ajustes manuais (peso, yaw) das entradas que ja existem
            var old = new System.Collections.Generic.Dictionary<string, EnvKitSO.Entry>();
            foreach (var e in kit.entries) if (e != null && !string.IsNullOrEmpty(e.id)) old[e.id] = e;
            kit.entries.Clear();
            foreach (var (id, path) in Items)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!go) { Debug.LogWarning("[EnvKit] faltando: " + path); continue; }
                var b = Measure(go);
                old.TryGetValue(id, out var prev);
                kit.entries.Add(new EnvKitSO.Entry
                {
                    id = id, prefab = go,
                    width = b.size.x, depth = Mathf.Max(0, -b.min.z), height = b.max.y,
                    boundsMin = b.min, boundsMax = b.max,
                    yawOffset = prev != null ? prev.yawOffset : 0,
                    weight = prev != null ? prev.weight : 1,
                });
                Debug.Log($"[EnvKit] {id}: w={b.size.x:0.00} d={-b.min.z:0.00} h={b.max.y:0.00} min={b.min} max={b.max}");
            }
            LoadPatterns(kit);
            MeasureFlip(kit);
            kit.palettes = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Project/Data/Import/palettes.json");
            if (!kit.palettes) Debug.LogWarning("[EnvKit] palettes.json nao encontrado: o cenario fica com as cores assadas");
            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<EnvKitSO>(AssetPath);
        }

        /// <summary>Padroes pintados (patterns.json do unity-assets): textura, ladrilho em u e luminancia media.</summary>
        static void LoadPatterns(EnvKitSO kit)
        {
            const string dir = "Assets/_Project/Art/Textures/Env/";
            kit.patterns = new Texture2D[10]; kit.patMean = new float[10]; kit.patTile = new Vector2[10];
            var ja = AssetDatabase.LoadAssetAtPath<TextAsset>(dir + "patterns.json");
            if (!ja) { Debug.LogWarning("[EnvKit] patterns.json nao encontrado"); return; }
            var pats = LevantaBoi.Core.MiniJson.Parse(ja.text).AsObj().Get("patterns").AsObj();
            foreach (var kv in pats)
            {
                var p = kv.Value.AsObj(); int id = (int)p.Num("id", 0); if (id <= 0 || id >= 10) continue;
                string file = p.Str("file"); var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + file);
                if (!tex) { Debug.LogWarning("[EnvKit] padrao faltando: " + file); continue; }
                kit.patterns[id] = tex;
                var tl = p.Get("tile_u").AsList();
                kit.patTile[id] = tl != null && tl.Count >= 2 ? new Vector2(System.Convert.ToSingle(tl[0]), System.Convert.ToSingle(tl[1])) : Vector2.one;
                var tmp = new Texture2D(2, 2); tmp.LoadImage(File.ReadAllBytes(dir + file));
                double sum = 0; var px = tmp.GetPixels(); foreach (var c in px) sum += c.grayscale;
                kit.patMean[id] = px.Length > 0 ? (float)(sum / px.Length) : 1; Object.DestroyImmediate(tmp);
                Debug.Log($"[EnvKit] padrao {id} {kv.Key}: tile={kit.patTile[id]} media={kit.patMean[id]:0.00}");
            }
        }

        /// <summary>Qual leitura do V (v ou 1-v) poe os papeis de cor (uv1.y) e os ids de padrao (uv2.y) nas faixas validas (papeis 0..66, ids 0..9).</summary>
        static void MeasureFlip(EnvKitSO kit)
        {
            int rv = 0, rf = 0, pv = 0, pf = 0;
            foreach (var id in new[] { "casa_porta", "casa_meia", "casa_azulejo", "sobrado3" })
            {
                var e = kit.Get(id); if (e == null) continue;
                foreach (var mf in e.prefab.GetComponentsInChildren<MeshFilter>(true))
                {
                    var m = mf.sharedMesh; if (!m || !m.isReadable) continue;
                    var u1 = new System.Collections.Generic.List<Vector2>(); m.GetUVs(1, u1);
                    var u2 = new System.Collections.Generic.List<Vector2>(); m.GetUVs(2, u2);
                    foreach (var u in u1) { int a = Mathf.RoundToInt(u.y * 255), b = Mathf.RoundToInt((1 - u.y) * 255); if (a <= 66) rv++; if (b <= 66) rf++; }
                    foreach (var u in u2) { int a = Mathf.RoundToInt(u.y * 255), b = Mathf.RoundToInt((1 - u.y) * 255); if (a <= 9) pv++; if (b <= 9) pf++; }
                }
            }
            kit.flipRoles = rf > rv;
            Debug.Log($"[EnvKit] V do glTFast: papeis v={rv} 1-v={rf} -> flipRoles={kit.flipRoles}; ids de padrao v={pv} 1-v={pf} (o shader usa 1-v)");
        }

        /// <summary>Limites no espaco da raiz do prefab (sem instanciar).</summary>
        static Bounds Measure(GameObject root)
        {
            var w2l = root.transform.worldToLocalMatrix;
            bool any = false; var bb = new Bounds();
            void Add(Mesh m, Matrix4x4 l2w)
            {
                if (!m) return;
                var mb = m.bounds; var mat = w2l * l2w;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = mat.MultiplyPoint3x4(c);
                    if (!any) { bb = new Bounds(p, Vector3.zero); any = true; } else bb.Encapsulate(p);
                }
            }
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true)) Add(mf.sharedMesh, mf.transform.localToWorldMatrix);
            foreach (var sr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) Add(sr.sharedMesh, sr.transform.localToWorldMatrix);
            return bb;
        }
    }
}
