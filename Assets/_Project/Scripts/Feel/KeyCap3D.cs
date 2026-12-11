using System.Collections.Generic;
using LevantaBoi.UI;
using UnityEngine;

namespace LevantaBoi.Feel
{
    /// <summary>
    /// Rodada 5 (momentos de tensao): a tecla 3D do prompt. Tecla PSX gorda (base escura + capa creme chanfrada com a legenda
    /// no topo) que sobe para o quadro perto do Tonho/alvo, pulsa em cada batida da contagem e AFUNDA de verdade quando o
    /// jogador aperta (ouro no acerto, cinza no erro, rosa segurando). Vive no espaco da camera (a ~3 u da lente, na frente
    /// do mundo pela fatia de profundidade do PSX FX), virada para a camera e inclinada 40 graus para o topo ler.
    /// Modelo: procedural com o MESMO contrato das teclas do teclas-3d (no "cap" afunda em -Y, base fixa, pivo na base, topo +Y,
    /// frente +Z). Se existir Resources/Teclas/&lt;nome&gt; (prefab do glb), usa as malhas dele (ver UseModel).
    /// REDUZIR MOVIMENTO: sem subida, sem pulso de escala (so a cor marca a contagem). REDUZIR FLASHES: o AGORA fica em ouro, sem branco.
    /// </summary>
    public sealed class KeyCap3D
    {
        public enum Res { None, Ok, Miss, Hold }
        public const float Tilt = 40f, Dist = 3.2f, ScreenW = 0.2f, Sink = 0.14f, RiseSec = 0.35f;
        static readonly Color Creme = Hex("#F2E2C4"), Contorno = Hex("#241A44"), Ouro = Hex("#FFC233"), OuroL = Hex("#FFE58A"),
            Cinza = Hex("#8A8296"), Rosa = Hex("#E8879C"), Tinta = Hex("#241A44");

        GameObject root; Transform capT, baseT; Mesh capMesh, baseMesh; Material mat; Texture2D tex;
        readonly List<Vector3> v = new(); readonly List<Color> c = new(); readonly List<Vector2> uv = new(); readonly List<int> tri = new();
        readonly List<Color> capBase = new();   // sombreado assado por vertice da capa (multiplica a tinta)
        float W = 1.7f, D = 0.62f;
        string label;
        bool model;

        // estado
        bool visible; float shownAt = -99, resAt = -99; Res res; double hitSb = double.NaN; bool hold;
        Vector2 vpS; bool vpInit;
        public bool Visible => visible;
        public Res Result => res;
        public float ResAt => resAt;
        /// <summary>Viewport (x, y de baixo) do centro da tecla no ultimo quadro (barra de segurar do HUD).</summary>
        public Vector2 Vp => vpS;

        public void Ensure(Transform parent, Shader sh, string lbl = "ESPAÇO")
        {
            if (!sh) return;
            if (root && label == lbl) return;
            if (!root)
            {
                root = new GameObject("Tecla3D_Tensao") { hideFlags = HideFlags.DontSave };   // "Tecla": a guarda da lente do CameraRig nao esconde
                root.transform.SetParent(parent, false);
                baseT = Child("base", out baseMesh); capT = Child("cap", out capMesh);
                mat = new Material(sh) { name = "Feel_Tecla3D", renderQueue = 3100 };
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One); mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
                mat.SetFloat("_ZWrite", 1); mat.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off); mat.SetFloat("_ZSlab", 0.02f);
                mat.SetFloat("_Exact", 2); mat.SetFloat("_FogK", 0); mat.SetFloat("_SnapK", 1);
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = mat;
                root.SetActive(false);
                model = UseModel(lbl);
            }
            label = lbl;
            if (!model) { BuildLegend(lbl); BuildMeshes(); }
        }

        Transform Child(string n, out Mesh m)
        {
            var go = new GameObject(n) { hideFlags = HideFlags.DontSave }; go.transform.SetParent(root.transform, false);
            m = new Mesh { name = "Feel_Tecla_" + n }; m.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>(); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            return go.transform;
        }

        /// <summary>
        /// Tecla do teclas-3d (Docs/IMPORT_ASSETS.md 8.1; copia em Resources/Teclas/tecla_&lt;id&gt;.glb para carregar em runtime):
        /// tecla_&lt;id&gt; &gt; base, cap &gt; (rim = aro dourado do AGORA, contorno = casco invertido de tinta). Instancia a hierarquia,
        /// troca os materiais pelo PSX FX (mesma textura, cor de vertice do glb, Cull Back para o casco funcionar, fatia de profundidade)
        /// e afunda o no "cap" 0,147 u (35% do cap). Sem o arquivo, fica a procedural.
        /// </summary>
        GameObject modelGo; Renderer capR; GameObject rimGo; Vector3 capRest; Material matModel;
        bool UseModel(string lbl)
        {
            var name = lbl == "ESPAÇO" ? "tecla_espaco" : lbl == "ESC" ? "tecla_esc" : lbl == "←" ? "tecla_esquerda" : lbl == "→" ? "tecla_direita" : null;
            var pf = name != null ? Resources.Load<GameObject>("Teclas/" + name) : null;
            if (!pf) return false;
            modelGo = Object.Instantiate(pf, root.transform, false); modelGo.name = "Tecla_" + name;
            modelGo.transform.localPosition = Vector3.zero; modelGo.transform.localRotation = Quaternion.identity; modelGo.transform.localScale = Vector3.one;
            Texture tx = FindTex(pf); if (tx) tx.filterMode = FilterMode.Point;
            matModel = new Material(mat) { name = "Feel_Tecla3D_glb" };
            matModel.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);
            matModel.SetTexture("_BaseMap", tx ? tx : Texture2D.whiteTexture);
            foreach (var r in modelGo.GetComponentsInChildren<Renderer>(true)) { r.sharedMaterial = matModel; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
            foreach (var t in modelGo.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (n == "cap") capT = t;
                else if (n == "rim") rimGo = t.gameObject;
            }
            foreach (var a in modelGo.GetComponentsInChildren<Animation>(true)) a.enabled = false;   // o "press" e nosso (no relogio da musica)
            foreach (var a in modelGo.GetComponentsInChildren<Animator>(true)) a.enabled = false;
            if (!capT) { Object.Destroy(modelGo); return false; }
            capRest = capT.localPosition;
            var capMf = capT.GetComponent<MeshFilter>(); capR = capT.GetComponent<Renderer>();
            if (capMf && capMf.sharedMesh)
            {
                capMesh = Object.Instantiate(capMf.sharedMesh); capMf.sharedMesh = capMesh;
                capBase.Clear(); capMesh.GetColors(capBase);
                if (capBase.Count != capMesh.vertexCount) { capBase.Clear(); for (int i = 0; i < capMesh.vertexCount; i++) capBase.Add(Color.white); }
                for (int i = 0; i < capBase.Count; i++) capBase[i] = capBase[i].gamma;   // Tint multiplica em gama e volta para linear
                var b = capMesh.bounds; W = Mathf.Max(0.3f, b.size.x); D = Mathf.Max(0.3f, b.size.z);
            }
            if (rimGo) rimGo.SetActive(false);
            baseT.gameObject.SetActive(false);
            sinkU = 0.147f;
            return true;
        }
        float sinkU = Sink;

        static Texture FindTex(GameObject pf)
        {
            foreach (var r in pf.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                {
                    if (!m) continue;
                    if (m.HasProperty("baseColorTexture") && m.GetTexture("baseColorTexture")) return m.GetTexture("baseColorTexture");
                    if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap")) return m.GetTexture("_BaseMap");
                    if (m.mainTexture) return m.mainTexture;
                }
            return null;
        }

        // ------------------------------------------------------------ legenda e malhas procedurais
        // atlas: legenda em cima (linhas 0..lh-1 a partir do topo da imagem), 1 texel branco no canto de baixo para as outras faces
        Vector2 whiteUv; Rect legendUv;
        void BuildLegend(string lbl)
        {
            var f = BitmapFont.Jogo13; bool bf = f != null && f.Loaded;
            int tw = bf ? f.TextW(lbl) : PixelFont.TextW(lbl), th = bf ? f.CapH : 7;
            int pad = 4, w = Mathf.NextPowerOfTwo(tw + pad * 2), lh = th + pad * 2, h = Mathf.NextPowerOfTwo(lh + 2);
            var s = new PixelSprite(w, h);
            for (int i = 0; i < s.px.Length; i++) s.px[i] = new Color32(255, 255, 255, 255);
            int x0 = (w - tw) / 2;
            if (bf) f.Draw(s, lbl, x0, pad, (Color32)Tinta); else PixelFont.Draw(s, lbl, x0, pad, (Color32)Tinta);
            if (tex) Object.Destroy(tex);
            tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Feel_TeclaLegenda" };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[(h - 1 - y) * w + x] = s.px[y * w + x];   // PixelSprite tem y para baixo
            tex.SetPixels32(px); tex.Apply();
            mat.SetTexture("_BaseMap", tex);
            // a legenda ocupa a faixa de cima (topo da imagem = v 1); a largura util e a do texto + margem, na proporcao da tecla
            float uw = (float)(tw + pad * 2) / w, vh = (float)lh / h;
            float aspectKey = W / D, aspectTx = (tw + pad * 2f) / lh;
            // estica a legenda para caber no topo sem deformar: sobra vira margem branca
            float u0 = (w - tw - pad * 2) / 2f / w, du = uw, dv = vh;
            if (aspectKey > aspectTx) { float need = du * aspectKey / aspectTx; u0 -= (need - du) / 2; du = need; }
            else { float need = dv * aspectTx / aspectKey; dv = need; }
            legendUv = new Rect(u0, 1 - vh - (dv - vh) / 2, du, dv);   // centrada; o que passa de 0..1 prende na margem branca
            whiteUv = new Vector2(0.5f / w, 0.5f / h);
        }

        void BuildMeshes()
        {
            // base: caixa escura um pouco maior que a capa
            v.Clear(); c.Clear(); uv.Clear(); tri.Clear();
            Frustum(W + 0.16f, D + 0.16f, W + 0.12f, D + 0.12f, 0f, 0.12f, Contorno, Contorno * 1.6f, false);
            for (int i = 0; i < c.Count; i++) c[i] = c[i].linear;   // projeto em Linear: cor de vertice nao e convertida
            Fill(baseMesh);
            // capa: chanfrada (topo 0,12 menor), de 0,08 a 0,34; legenda no topo
            v.Clear(); c.Clear(); uv.Clear(); tri.Clear();
            Frustum(W, D, W - 0.14f, D - 0.14f, 0.08f, 0.34f, Color.white, Color.white, true);
            Fill(capMesh);
            capBase.Clear(); capBase.AddRange(c);
        }

        void Fill(Mesh m) { m.Clear(); m.SetVertices(v); m.SetColors(c); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateBounds(); }

        /// <summary>Tronco de piramide: base wb x db em y0, topo wt x dt em y1. Sombreado assado: topo 1, frente 0,8, lados 0,64, tras 0,5.</summary>
        void Frustum(float wb, float db, float wt, float dt, float y0, float y1, Color top, Color side, bool legend)
        {
            Vector3 B(int sx, int sz) => new(sx * wb / 2, y0, sz * db / 2);
            Vector3 T(int sx, int sz) => new(sx * wt / 2, y1, sz * dt / 2);
            void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color col, Vector2 ua, Vector2 ub, Vector2 ud, Vector2 ue)
            {
                int i = v.Count; v.Add(a); v.Add(b); v.Add(d); v.Add(e);
                c.Add(col); c.Add(col); c.Add(col); c.Add(col); uv.Add(ua); uv.Add(ub); uv.Add(ud); uv.Add(ue);
                tri.Add(i); tri.Add(i + 1); tri.Add(i + 2); tri.Add(i); tri.Add(i + 2); tri.Add(i + 3);
            }
            var wu = whiteUv;
            // laterais (ordem horaria vista de fora: Cull Back do Unity = frente horaria)
            Quad(B(-1, 1), T(-1, 1), T(1, 1), B(1, 1), side * 0.8f, wu, wu, wu, wu);      // frente (+Z, para o jogador)
            Quad(B(1, -1), T(1, -1), T(-1, -1), B(-1, -1), side * 0.5f, wu, wu, wu, wu);  // tras
            Quad(B(1, 1), T(1, 1), T(1, -1), B(1, -1), side * 0.64f, wu, wu, wu, wu);     // +X
            Quad(B(-1, -1), T(-1, -1), T(-1, 1), B(-1, 1), side * 0.64f, wu, wu, wu, wu); // -X
            // topo: u cresce para -X (o +X local da tecla aponta para a ESQUERDA da camera), v 1 na borda de tras (-Z)
            var L = legendUv;
            Vector2 U(int sx, int sz) => legend ? new Vector2(L.x + L.width * (sx < 0 ? 1 : 0), L.y + L.height * (sz < 0 ? 1 : 0)) : wu;
            Quad(T(-1, 1), T(-1, -1), T(1, -1), T(1, 1), top, U(-1, 1), U(-1, -1), U(1, -1), U(1, 1));
        }

        // ------------------------------------------------------------ estado
        public void Arm(double sb, bool holdKey)
        {
            if (!visible) { visible = true; shownAt = Time.unscaledTime; vpInit = false; }
            res = Res.None; hitSb = sb; hold = holdKey; resAt = -99;
        }

        public void Press(bool ok, bool holdKey = false) { res = ok ? (holdKey ? Res.Hold : Res.Ok) : Res.Miss; resAt = Time.unscaledTime; }
        public void HoldDone() { if (res == Res.Hold) { res = Res.Ok; resAt = Time.unscaledTime; } }
        public void Hide() { visible = false; res = Res.None; if (root) root.SetActive(false); }

        /// <summary>Por quadro. vpWant = onde a tecla quer ficar (viewport, y de baixo); k = batidas ate a tecla (NaN = sem contagem).</summary>
        public void Build(Camera cam, double sb, Vector2 vpWant, float motionK, bool flashOk, float dt, float spb)
        {
            if (!root || !cam) return;
            float now = Time.unscaledTime, ra = now - resAt;
            if (visible && (res == Res.Ok && ra > 0.5f || res == Res.Miss && ra > 0.85f)) visible = false;
            if (!visible) { if (root.activeSelf) root.SetActive(false); return; }
            if (!root.activeSelf) root.SetActive(true);
            // posicao: segue o alvo com mola curta; sobe de baixo do quadro ao aparecer
            if (!vpInit || motionK <= 0) { vpS = vpWant; vpInit = true; } else vpS = Vector2.Lerp(vpS, vpWant, 1 - Mathf.Exp(-dt / 0.12f));
            float ap = Mathf.Clamp01((now - shownAt) / RiseSec); ap = Mathf.Floor(ap * 8) / 8f;   // degraus (PSX)
            float rise = motionK > 0 ? 1 - (1 - ap) * (1 - ap) : 1;
            var vp = new Vector2(vpS.x, Mathf.Lerp(-0.25f, vpS.y, rise));
            var t = cam.transform;
            var p = cam.ViewportToWorldPoint(new Vector3(vp.x, vp.y, Dist));
            float a = Tilt * Mathf.Deg2Rad;
            var up = (-t.forward * Mathf.Cos(a) + t.up * Mathf.Sin(a)).normalized;
            var fw = (-t.forward * Mathf.Sin(a) - t.up * Mathf.Cos(a)).normalized;
            float worldW = 2 * Dist * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad / 2) * cam.aspect;
            float scale = ScreenW * worldW / Mathf.Max(0.3f, W) * (label == "ESPAÇO" ? 1 : 0.55f) * (model ? 1.15f : 1f);
            // contagem: pulso de escala logo depois de cada batida inteira (REDUZIR MOVIMENTO: so a cor)
            double k = hitSb - sb; float ph = (float)(sb - System.Math.Floor(sb));
            bool counting = res == Res.None && !double.IsNaN(hitSb) && k > 0.06;
            bool beat = counting && ph < 0.25f && k < 4.5;
            bool agora = res == Res.None && !double.IsNaN(hitSb) && k <= 0.06 && k > -0.3;
            float pulse = beat && motionK > 0 ? 1 + 0.12f * (1 - Mathf.Floor(ph / 0.25f * 4) / 4f) : 1;
            float s = scale * Mathf.Lerp(0.6f, 1, rise) * pulse;
            if (res == Res.Ok && motionK > 0) s *= ra < 0.2f ? 1.12f : Mathf.Max(0, 1.12f - (ra - 0.2f) / 0.3f * 1.12f);
            if (res == Res.Miss && motionK > 0 && ra > 0.55f) s *= Mathf.Max(0, 1 - (ra - 0.55f) / 0.3f);
            root.transform.SetPositionAndRotation(p, Quaternion.LookRotation(fw, up));
            root.transform.localScale = Vector3.one * s;
            // a capa afunda (fisico): acerto/erro/segurando; volta quando rearma
            bool down = res != Res.None;
            float sink = down ? Sink : 0;
            if (model) { capT.localPosition = capRest - new Vector3(0, down ? sinkU : 0, 0); if (rimGo) rimGo.SetActive(agora || res == Res.Ok || res == Res.Hold); }
            else capT.localPosition = new Vector3(0, -sink, 0);
            // cor da capa
            Color tint = model ? Color.white : Creme;   // a tecla do glb ja vem creme: as cores viram multiplicadores
            if (beat) tint = OuroL;
            if (agora) tint = flashOk ? Color.Lerp(Ouro, Color.white, 0.35f) : Ouro;
            if (res == Res.Ok) tint = Ouro; else if (res == Res.Miss) tint = Cinza; else if (res == Res.Hold) tint = Rosa;
            if (!counting && !agora && res == Res.None && hold) tint = Rosa;
            if (model && tint != Color.white) tint = Color.Lerp(Color.white, tint, 0.85f) * 1.05f;
            Tint(tint);
        }

        Color lastTint = new(-1, 0, 0, 0);
        void Tint(Color t)
        {
            if (t == lastTint || capBase.Count == 0) return;
            lastTint = t;
            c.Clear(); foreach (var b in capBase) c.Add((b * t).linear);
            capMesh.SetColors(c);
        }

        public void Destroy() { if (matModel) Object.Destroy(matModel); if (root) Object.Destroy(root); if (capMesh) Object.Destroy(capMesh); if (baseMesh) Object.Destroy(baseMesh); if (mat) Object.Destroy(mat); if (tex) Object.Destroy(tex); }

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var col); return col; }
    }
}
