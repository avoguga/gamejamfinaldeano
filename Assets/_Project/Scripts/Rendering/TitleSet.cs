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

        GameObject inst; StageContext stage; bool shown;

        void Start()
        {
            if (!setPrefab) return;
            inst = Instantiate(setPrefab, transform); inst.name = "LargoTitulo";
            inst.transform.position = offset;
            ToPsx(inst);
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
                if (!shown && look) { look.Set(palette, true); shown = true; Debug.Log($"[Titulo] camera {cam} tonho {sp}"); }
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

        Vector3 Find(string socket, Vector3 fallback)
        {
            foreach (var t in inst.GetComponentsInChildren<Transform>(true)) if (t.name == socket) return t.position;
            return inst.transform.TransformPoint(fallback);
        }
    }
}
