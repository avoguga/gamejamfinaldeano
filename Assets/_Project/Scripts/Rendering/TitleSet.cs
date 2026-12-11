using System.Collections.Generic;
using LevantaBoi.Core;
using UnityEngine;

namespace LevantaBoi.Rendering
{
    /// <summary>
    /// Cenario do titulo (UNITY-ASSETS env_largo_titulo: largo com cruzeiro, bancos, postes, igreja heroi e coqueiros) ao
    /// entardecer. Fica longe da rua (offset), so ativo no modo Titulo. Publica no StageContext a camera (socket camera_titulo)
    /// e o lugar do Tonho (spawn_tonho, de frente para a camera); a paleta vira rua_tarde. Ao comecar, some e o clipe manda.
    /// </summary>
    public sealed class TitleSet : MonoBehaviour
    {
        public GameObject setPrefab;
        public ClipLookDriver look;
        public string palette = "rua_tarde";
        public Vector3 offset = new(0, -400, 0);
        public float fov = 46;
        [Tooltip("A igreja estourava no branco com a luz da tarde: escurece a cor base do largo.")]
        public float tint = 0.8f;
        [Header("Entardecer (ARTE)")]
        [Tooltip("Paleta da gradacao e clipe do env (ceu lilas -> laranja do mirante do protoF).")]
        public string duskPalette = "ladeira_sol", duskSkyClip = "mirante";
        public bool dusk = true;
        [Tooltip("Tinta por altura: sombra lilas embaixo (a fachada fica contra o sol) e pessego no alto.")]
        public Color shadeLow = new(0.6f, 0.5f, 0.7f), shadeHigh = new(0.96f, 0.76f, 0.68f);
        public float shadeHeight = 14f;
        [Tooltip("Meio da poca de luz, somada ao chao (valor linear). Verde alto: ambar sobre o chao lilas (so vermelho virava rosa).")]
        public Color poolWarm = new(0.42f, 0.27f, 0.05f);
        public Color sunColor = new(1f, 0.949f, 0.769f), glowColor = new(0.5f, 0.2f, 0.08f), poolColor = new(0.62f, 0.36f, 0.08f);
        const int RoleLantern = 47, RoleChurchW = 52, RoleChurchT = 53;   // env.js R (papel em uv1, V invertido pelo glTFast)

        GameObject inst; StageContext stage; bool shown;

        void Start()
        {
            if (!setPrefab) return;
            inst = Instantiate(setPrefab, transform); inst.name = "LargoTitulo";
            inst.transform.position = offset;
            ToPsx(inst);
            if (dusk) Dusk(inst);
            Debug.Log($"[Titulo] largo em {inst.transform.position}, renderers={inst.GetComponentsInChildren<Renderer>(true).Length}");
        }

        void LateUpdate()
        {
            stage ??= Services.Get<StageContext>();
            if (stage == null || !inst) return;
            bool on = stage.mode == StageContext.Mode.Title;
            if (inst.activeSelf != on) inst.SetActive(on);
            if (on)
            {
                var cam = Find("camera_titulo", new Vector3(0, 1.7f, 14)); var sp = Find("spawn_tonho", new Vector3(0, 0, 5));
                stage.titleOn = true; stage.titleCamPos = cam; stage.titleSpawn = sp;
                var f = cam - sp; f.y = 0; stage.titleFacing = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.back;
                stage.titleCamLook = sp + Vector3.up * 3.4f - f.normalized * 4f;   // Tonho no terco de baixo, igreja atras
                stage.titleCamFov = fov;
                if (!shown && look) { if (dusk) look.Set(duskPalette, true, duskSkyClip); else look.Set(palette, true); shown = true; Debug.Log($"[Titulo] camera {cam} tonho {sp}"); }
            }
            else { stage.titleOn = false; shown = false; }
        }

        // materiais do glTFast -> PSX Lit (cor de vertice quando a malha tem; textura e cor base do glTF), como o cenario da rua
        void ToPsx(GameObject root)
        {
            var sh = Shader.Find("LevantaBoi/PSX Lit"); if (!sh) return;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mf = r.GetComponent<MeshFilter>(); bool vc = mf && mf.sharedMesh && mf.sharedMesh.colors32 != null && mf.sharedMesh.colors32.Length > 0;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i]; var m = new Material(sh) { name = "PSX_Titulo_" + (src ? src.name : "x") };
                    if (src)
                    {
                        string tp = src.HasProperty("baseColorTexture") ? "baseColorTexture" : src.HasProperty("_BaseMap") ? "_BaseMap" : null;
                        var tex = tp != null ? src.GetTexture(tp) : null; if (tex) m.SetTexture("_BaseMap", tex);
                        Color col = src.HasProperty("baseColorFactor") ? src.GetColor("baseColorFactor") : src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : Color.white;
                        var bc = (vc && !tex ? Color.white : col) * tint; bc.a = 1; m.SetColor("_BaseColor", bc);
                        if (src.name.Contains("chama") || src.name.Contains("lanterna") || src.name.Contains("_unlit")) { m.SetFloat("_Unlit", 1); m.SetFloat("_Emission", 1); }
                    }
                    m.SetFloat("_Affine", 1); m.SetFloat("_SnapK", 1);
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // ------------------------------------------------------------ entardecer (pedido do lider, menu_titulo.png)
        // Malha: tinta por altura (lanterna intacta). Sol atras das torres (disco chapado + halo somado no ceu) e poca de luz quente
        // somada no chao embaixo de cada lanterna. Tudo no PSX FX (cor de vertice, recorte/soma do PS1, sem alfa).
        void Dusk(GameObject root)
        {
            var lanterns = new List<Vector3>(); var church = new Bounds(); bool hasChurch = false; float yMin = float.MaxValue;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var src = mf.sharedMesh; if (!src || !src.isReadable) continue;
                int n = src.vertexCount; var cols = new List<Color>(n); src.GetColors(cols); if (cols.Count != n) { cols.Clear(); for (int i = 0; i < n; i++) cols.Add(Color.white); }
                var uv1 = new List<Vector2>(n); src.GetUVs(1, uv1); var v = src.vertices; var tr = mf.transform;
                var world = new Vector3[n]; for (int i = 0; i < n; i++) { world[i] = tr.TransformPoint(v[i]); yMin = Mathf.Min(yMin, world[i].y); }
                for (int i = 0; i < n; i++)
                {
                    int role = uv1.Count == n ? Mathf.RoundToInt((1 - uv1[i].y) * 255) : -1;
                    if (role == RoleLantern) { lanterns.Add(world[i]); continue; }
                    if (role == RoleChurchW || role == RoleChurchT) { if (!hasChurch) { church = new Bounds(world[i], Vector3.zero); hasChurch = true; } else church.Encapsulate(world[i]); }
                }
                float y0 = root.transform.position.y;
                for (int i = 0; i < n; i++)
                {
                    int role = uv1.Count == n ? Mathf.RoundToInt((1 - uv1[i].y) * 255) : -1; if (role == RoleLantern) continue;
                    float k = Mathf.Clamp01((world[i].y - y0) / shadeHeight); k = k * k * (3 - 2 * k);
                    var t = Color.Lerp(shadeLow, shadeHigh, k).linear; var c = cols[i]; cols[i] = new Color(c.r * t.r, c.g * t.g, c.b * t.b, c.a);
                }
                var m = Instantiate(src); m.name = src.name + "_entardecer"; m.SetColors(cols); mf.sharedMesh = m;
            }
            var fx = Shader.Find("LevantaBoi/PSX FX"); if (!fx) return;
            Material Mat(bool add) { var m = new Material(fx) { name = add ? "PSX_Titulo_Soma" : "PSX_Titulo_Sol" }; m.SetFloat("_SrcBlend", 1); m.SetFloat("_DstBlend", add ? 1 : 0); m.SetFloat("_FogK", 0); m.SetFloat("_SnapK", 1); m.renderQueue = add ? 3010 : 3000; return m; }
            var camPos = Find("camera_titulo", new Vector3(0, 1.7f, 14));
            if (hasChurch)
            {   // sol entre as torres, bem atras da igreja (o casario e a igreja o tapam pela profundidade)
                var aim = new Vector3(church.center.x, church.min.y + church.size.y * 0.6f, church.center.z);
                var dir = (aim - camPos).normalized; var pos = camPos + dir * 140f; float r = church.size.x * 0.15f * 140f / Mathf.Max(1, (aim - camPos).magnitude);
                Disc("sol_halo", pos + dir * 1f, -dir, r * 2.1f, glowColor.linear, Color.black, Mat(true), 20);
                Disc("sol", pos, -dir, r, sunColor.linear, sunColor.linear, Mat(false), 20);
            }
            // pocas: agrupa os vertices de lanterna em celulas de 1,5 u
            var groups = new Dictionary<Vector2Int, (Vector3 sum, int n)>();
            foreach (var p in lanterns) { var key = new Vector2Int(Mathf.RoundToInt(p.x / 1.5f), Mathf.RoundToInt(p.z / 1.5f)); groups.TryGetValue(key, out var g); groups[key] = (g.sum + p, g.n + 1); }
            var addM = Mat(true); int li = 0;
            float groundY = Find("spawn_tonho", new Vector3(0, 0, 5)).y;   // o Tonho pisa no chao do largo (yMin pegava a base da malha, abaixo do piso)
            foreach (var g in groups.Values)
            {
                var c = g.sum / g.n; if (li++ > 4) break;
                Disc("poca_lanterna", new Vector3(c.x, groundY + 0.04f, c.z), Vector3.up, 3.4f, poolWarm, Color.black, addM, 16);
                Disc("brilho_lanterna", c, (camPos - c).normalized, 0.55f, poolColor.linear * 1.2f, Color.black, addM, 10);
            }
            Debug.Log($"[Titulo] entardecer: igreja={hasChurch} {church.center} lanternas={groups.Count} yMin={yMin:0.00} chao={groundY:0.00}");
        }

        void Disc(string name, Vector3 pos, Vector3 normal, float r, Color center, Color edge, Material mat, int seg)
        {   // leque em 2 aneis (o meio da poca em degrau, como as pocas gouraud do protoF)
            var go = new GameObject(name); go.transform.SetParent(inst.transform, false); go.transform.position = pos; go.transform.rotation = Quaternion.LookRotation(normal);
            var vs = new List<Vector3> { Vector3.zero }; var cs = new List<Color> { center }; var tris = new List<int>();
            for (int ring = 1; ring <= 2; ring++)
                for (int i = 0; i < seg; i++) { float a = i * Mathf.PI * 2 / seg, rr = r * ring / 2f; vs.Add(new Vector3(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr, 0)); cs.Add(ring == 1 ? Color.Lerp(center, edge, 0.45f) : edge); }
            for (int i = 0; i < seg; i++) { int a = 1 + i, b = 1 + (i + 1) % seg; tris.AddRange(new[] { 0, a, b }); int a2 = a + seg, b2 = b + seg; tris.AddRange(new[] { a, a2, b2, a, b2, b }); }
            var m = new Mesh { name = name }; m.SetVertices(vs); m.SetColors(cs); m.SetTriangles(tris, 0); m.SetUVs(0, new List<Vector2>(new Vector2[vs.Count])); m.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = m; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        Vector3 Find(string socket, Vector3 fallback)
        {
            foreach (var t in inst.GetComponentsInChildren<Transform>(true)) if (t.name == socket) return t.position;
            return inst.transform.TransformPoint(fallback);
        }
    }
}
