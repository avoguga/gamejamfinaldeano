using System.Collections.Generic;
using UnityEngine;

namespace LevantaBoi.Feel
{
    /// <summary>
    /// BAQUE VIRADO na tela (JUICE #6): cordoes de bandeirinhas de festa nas bordas do quadro,
    /// fora das areas do HUD e do miolo onde ficam as deixas. Entra caindo com quique (12 fps), quica e
    /// balanca na batida (amplitude pelo hype), tremula no aviso e despenca na saida. Malha propria em espaco de camera
    /// (quads/triangulos PSX FX recortados, sem alfa), refeita no LateUpdate depois do empurrao de camera.
    /// REDUZIR TREMIDA: aparece/some seco e fica parado.
    /// </summary>
    public sealed class FeverFrame
    {
        public const float W = 480f, H = 270f, Depth = 0.6f, Sag = 7f, PenW = 14f, PenH = 15f;
        /// <summary>Entra e sai rapido (pedido do usuario: tela apertada): 0,2 s / 0,45 s.</summary>
        public const float EnterSec = 0.2f, ExitSec = 0.45f;
        public enum State { Hidden, Enter, On, Exit }
        public State St { get; private set; } = State.Hidden;
        float t, warnUntil = -1;
        Mesh mesh; Material mat; Texture2D tex; GameObject go;
        readonly List<Vector3> v = new(); readonly List<Color> c = new(); readonly List<Vector2> uv = new(); readonly List<int> tri = new();
        static readonly Color[] Fitas = { Hex("#C21E3A"), Hex("#F2B822"), Hex("#138A4A"), Hex("#2457D6"), Hex("#E8409A"), Hex("#F1E6CC"), Hex("#FF7A1A"), Hex("#6FA8FF") };
        static readonly Color Cordao = Hex("#3A2A1E");

        public bool Visible => St != State.Hidden;
        public bool Warning => St != State.Hidden && Time.unscaledTime < warnUntil;

        public void Enter() { if (St == State.On || St == State.Enter) return; St = State.Enter; t = 0; warnUntil = -1; }
        public void Warn(float sec) { if (St == State.On || St == State.Enter) warnUntil = Time.unscaledTime + sec; }
        public void Exit() { if (St == State.Hidden || St == State.Exit) return; St = State.Exit; t = 0; }
        public void Hide() { St = State.Hidden; if (mesh) mesh.Clear(); }

        public void Ensure(Transform parent, Shader sh)
        {
            if (mesh || !sh) return;
            tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "Feel_Branco" };
            var px = new Color32[16]; for (int i = 0; i < 16; i++) px[i] = new Color32(255, 255, 255, 255); tex.SetPixels32(px); tex.Apply();
            mat = new Material(sh) { name = "Feel_Bandeirinhas", renderQueue = 3020 };
            mat.SetTexture("_BaseMap", tex); mat.SetFloat("_FogK", 0); mat.SetFloat("_Exact", 1);   // ARTE: cores exatas (fitas/espelho batem com o HUD e o brilho do chapeu)
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One); mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
            mesh = new Mesh { name = "Feel_Bandeirinhas" }; mesh.MarkDynamic();
            go = new GameObject("Feel_FeverFrame") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
        }

        public void Destroy()
        {
            if (go) Object.Destroy(go); if (mesh) Object.Destroy(mesh); if (mat) Object.Destroy(mat); if (tex) Object.Destroy(tex);
        }

        /// <summary>
        /// Tres cordoes fora das areas do HUD (ui-ux, grade 480x270): em cima so no vao x 196-334 (y &lt; 30; a etiqueta fica em
        /// 0-200 e o placar em 330-480), e dois tocos curtos nas bordas esquerda/direita so no terco de cima (y 66-90). So no BAQUE VIRADO.
        /// </summary>
        static readonly (Vector2 a, Vector2 b, Vector2 hang, int n)[] Cordoes =
        {
            (new Vector2(196, 2), new Vector2(334, 2), new Vector2(0, 1), 5),
            (new Vector2(2, 66), new Vector2(2, 90), new Vector2(1, 0), 2),
            (new Vector2(478, 66), new Vector2(478, 90), new Vector2(-1, 0), 2),
        };

        /// <summary>sb = batida da musica, hype 0..1, motionK 0/1. hidden = forca esconder neste quadro (sol, resultado).</summary>
        public void Build(Camera cam, float dt, double sb, float hype, float motionK, bool hidden)
        {
            if (!mesh) return;
            t += dt;
            if (St == State.Enter && (t >= EnterSec || motionK <= 0)) St = State.On;
            if (St == State.Exit && (t >= ExitSec || motionK <= 0)) { Hide(); return; }
            if (St == State.Hidden || hidden || !cam) { mesh.Clear(); return; }

            v.Clear(); c.Clear(); uv.Clear(); tri.Clear();
            go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity; go.transform.localScale = Vector3.one;
            float tq = Mathf.Floor(t * 12f) / 12f;   // entrada/saida a 12 fps
            float enterK = 1;
            if (St == State.Enter) { float k = Mathf.Clamp01(tq / EnterSec); enterK = 1 + 2.70158f * Mathf.Pow(k - 1, 3) + 1.70158f * Mathf.Pow(k - 1, 2); }   // easeOutBack
            bool warn = Time.unscaledTime < warnUntil;
            float amp = (0.4f + 0.6f * Mathf.Clamp01(hype)) * motionK;
            int beatI = Mathf.FloorToInt((float)sb); float ph = (float)(sb - System.Math.Floor(sb));
            int quarterI = Mathf.FloorToInt((float)(sb * 4));
            Vector3 P(Vector2 q) => cam.ViewportToWorldPoint(new Vector3(q.x / W, 1f - q.y / H, Depth));
            int ci = 0;
            foreach (var (a, b, hang, n) in Cordoes)
            {
                var along = (b - a).normalized;
                var drop = -hang * 32f * (1 - enterK);   // entra vindo de fora da tela
                Vector2 S(float u) => Vector2.Lerp(a, b, u) + hang * (Sag * 4 * u * (1 - u)) + drop;
                float fallStr = St == State.Exit ? 0.5f * 2200f * Mathf.Max(0, tq - 0.1f) * Mathf.Max(0, tq - 0.1f) : 0;
                var fs = new Vector2(0, fallStr);
                for (int k = 0; k < 12; k++)
                {
                    Vector2 p0 = S(k / 12f) + fs, p1 = S((k + 1) / 12f) + fs;
                    Quad(P(p0), P(p1), P(p1 + hang * 2), P(p0 + hang * 2), Cordao);
                }
                for (int i = 0; i < n; i++, ci++)
                {
                    float u = (i + 0.5f) / n;
                    float ang = 0, hop = 0;
                    if (motionK > 0)
                    {
                        int sgn = ((warn ? quarterI : beatI) + ci) % 2 == 0 ? 1 : -1;
                        ang = sgn * (warn ? 16f : 9f) * amp;        // balanca no tempo (degrau)
                        hop = ph < 0.25f && !warn ? 2f * amp : 0;    // quica no 1o quarto da batida
                    }
                    Vector2 fall = Vector2.zero; float fr = 0;
                    if (St == State.Exit)
                    {
                        float tt = Mathf.Max(0, tq - ci * 0.01f);
                        fall = new Vector2(0, 0.5f * 2600f * tt * tt); fr = (ci % 2 == 0 ? 1 : -1) * 260f * tt;
                    }
                    var col = Fitas[ci % Fitas.Length]; if (warn) col = Color.Lerp(col, Hex("#8A8296"), 0.55f);
                    var top = S(u) + hang * (1 - hop) + fall;
                    float r = (ang + fr) * Mathf.Deg2Rad, cs = Mathf.Cos(r), sn = Mathf.Sin(r);
                    Vector2 Rot(Vector2 d) => new(d.x * cs - d.y * sn, d.x * sn + d.y * cs);
                    Vector2 L = top + Rot(-along * PenW * 0.5f), Rr = top + Rot(along * PenW * 0.5f), tip = top + Rot(hang * PenH);
                    Vector2 L2 = L + Rot(hang * 3), R2 = Rr + Rot(hang * 3);
                    Tri(P(L), P(Rr), P(tip), col);
                    Quad(P(L), P(Rr), P(R2), P(L2), col * 0.72f);   // bainha mais escura
                }
            }
            mesh.Clear(); mesh.SetVertices(v); mesh.SetColors(c); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            mesh.bounds = new Bounds(cam.transform.position, Vector3.one * 100);
        }

        void Tri(Vector3 a, Vector3 b, Vector3 d, Color col)
        {
            int i = v.Count; v.Add(a); v.Add(b); v.Add(d);
            var lc = col.linear; c.Add(lc); c.Add(lc); c.Add(lc); uv.Add(new Vector2(0.5f, 0.5f)); uv.Add(new Vector2(0.5f, 0.5f)); uv.Add(new Vector2(0.5f, 0.5f));
            tri.Add(i); tri.Add(i + 1); tri.Add(i + 2);
        }

        void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color col)
        {
            int i = v.Count; v.Add(a); v.Add(b); v.Add(d); v.Add(e);
            var lc = col.linear; for (int k = 0; k < 4; k++) { c.Add(lc); uv.Add(new Vector2(0.5f, 0.5f)); }
            tri.Add(i); tri.Add(i + 1); tri.Add(i + 2); tri.Add(i); tri.Add(i + 2); tri.Add(i + 3);
        }

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var col); return col; }
    }
}
