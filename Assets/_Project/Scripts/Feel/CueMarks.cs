using System.Collections.Generic;
using LevantaBoi.Core;
using UnityEngine;

namespace LevantaBoi.Feel
{
    /// <summary>
    /// PLAYTEST_1 P3/P6: a marca do "AGORA" no proprio objeto. Para cada obstaculo de apertar (pulo, golpe no mascarado,
    /// contra no cesto) um aro no chao em volta dele nasce no aviso (2 batidas antes), fecha em degraus de 1/4 de batida e
    /// acende em cada batida da contagem; na batida do acerto (tempo OUVIDO, cond.Sb) trava e cicla as cores das fitas a
    /// 12 fps por 1/4 de batida (area pequena, sem estrobo de tela). Depois: acerto = abre dourado; erro = cinza e afunda.
    /// REDUZIR MOVIMENTO / REDUZIR FLASHES: tamanho fixo e so troca de cor (creme -> ouro) no acerto.
    /// Nunca muda janela nem relogio: so desenha a partir de hitSb, que o gameplay ja publica.
    /// </summary>
    public sealed class CueMarks
    {
        public const float R0 = 0.95f, RApproach = 2.6f, Thick = 0.24f, Lift = 0.06f, NowBeats = 0.25f;
        public const int Seg = 28;
        enum St { Wait, Ok, Miss }
        sealed class Mark { public Vector3 pos; public double hitSb; public string kind; public St st; public float t; }
        readonly List<Mark> marks = new();
        Mesh mesh; Material mat; Texture2D tex; GameObject go;
        readonly List<Vector3> v = new(); readonly List<Color> c = new(); readonly List<Vector2> uv = new(); readonly List<int> tri = new();
        internal static readonly Color[] Fitas = { Hex("#C21E3A"), Hex("#F2B822"), Hex("#138A4A"), Hex("#2457D6"), Hex("#E8409A"), Hex("#F1E6CC"), Hex("#FF7A1A"), Hex("#6FA8FF") };
        static readonly Color Contorno = Hex("#241A44");
        static readonly Color Creme = Hex("#F2E2C4"), Ouro = Hex("#FFC233"), OuroL = Hex("#FFE58A"), Cinza = Hex("#8A8296");

        public int Count => marks.Count;

        public void Add(Vector3 pos, double hitSb, string kind)
        {
            foreach (var m in marks) if (m.kind == kind && System.Math.Abs(m.hitSb - hitSb) < 0.01) return;
            marks.Add(new Mark { pos = pos, hitSb = hitSb, kind = kind });
        }

        /// <summary>Resolve a marca mais perto de sb (ate 1 batida). kind null = qualquer.</summary>
        public void Resolve(double sb, bool ok, string kind = null)
        {
            Mark best = null; double bd = 1.0;
            foreach (var m in marks)
            {
                if (m.st != St.Wait || (kind != null && m.kind != kind)) continue;
                double d = System.Math.Abs(m.hitSb - sb); if (d < bd) { bd = d; best = m; }
            }
            if (best != null) { best.st = ok ? St.Ok : St.Miss; best.t = 0; }
        }

        public void Clear() { marks.Clear(); if (mesh) mesh.Clear(); }

        public void Ensure(Transform parent, Shader sh)
        {
            if (mesh || !sh) return;
            tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "Feel_Branco2" };
            var px = new Color32[16]; for (int i = 0; i < 16; i++) px[i] = new Color32(255, 255, 255, 255); tex.SetPixels32(px); tex.Apply();
            mat = new Material(sh) { name = "Feel_Marcas", renderQueue = 3005 };
            mat.SetTexture("_BaseMap", tex); mat.SetFloat("_FogK", 0.15f);
            mat.SetFloat("_SnapK", 0); mat.SetFloat("_Exact", 1);   // ARTE: sem snap (aro nao vira tracejado a 480x270) e cor exata (sem gradacao)
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One); mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
            mesh = new Mesh { name = "Feel_Marcas" }; mesh.MarkDynamic();
            go = new GameObject("Feel_CueMarks") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
        }

        public void Destroy() { if (go) Object.Destroy(go); if (mesh) Object.Destroy(mesh); if (mat) Object.Destroy(mat); if (tex) Object.Destroy(tex); }

        /// <summary>Cor/raio de uma marca ainda esperando, em funcao das batidas que faltam (k) — publico para teste.</summary>
        public static (float r, Color col, bool now) Look(double k, float motionK, bool flashOk, float time)
        {
            if (k <= 0.06 && k > -NowBeats)
            {   // AGORA: trava no raio final; cicla as cores das fitas a 12 fps (ou so ouro, sem movimento/flash)
                if (motionK <= 0 || !flashOk) return (R0, Ouro, true);
                int f = Mathf.FloorToInt(time * 12f); return (R0 * 1.08f, Fitas[((f % Fitas.Length) + Fitas.Length) % Fitas.Length], true);
            }
            float kq = Mathf.Floor((float)k * 4f) / 4f;   // fecha em degraus de 1/4 de batida
            float r = motionK > 0 ? R0 + (RApproach - R0) * Mathf.Clamp01(kq / 2f) : R0;
            float ph = (float)(k - System.Math.Floor(k));   // logo depois de cada batida inteira da contagem (k = 2, 1): acende
            bool beat = ph > 0.875f || ph < 0.0001f;
            return (r, beat ? OuroL : Creme, false);
        }

        public void Build(Camera cam, float dt, double sb, float motionK, bool flashOk, bool hidden)
        {
            if (!mesh) return;
            v.Clear(); c.Clear(); uv.Clear(); tri.Clear();
            go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity; go.transform.localScale = Vector3.one;
            for (int i = marks.Count - 1; i >= 0; i--)
            {
                var m = marks[i]; double k = m.hitSb - sb;
                if (m.st != St.Wait) m.t += dt;
                bool gone = m.st == St.Ok ? m.t > 0.25f : m.st == St.Miss ? m.t > 0.35f : k < -0.6;
                if (gone || k > 2.6) { if (gone) marks.RemoveAt(i); continue; }
                if (hidden || !cam) continue;
                float r; Color col;
                if (m.st == St.Ok) { float q = Mathf.Floor(m.t * 12f) / 12f / 0.25f; r = motionK > 0 ? Mathf.Lerp(R0, 2.4f, q) : R0; col = q < 0.5f ? Ouro : OuroL; }
                else if (m.st == St.Miss) { float q = Mathf.Floor(m.t * 12f) / 12f / 0.35f; r = motionK > 0 ? Mathf.Lerp(R0, 0.3f, q) : R0; col = Cinza; }
                else if (k < -NowBeats) { r = R0; col = Cinza; }   // passou sem aperto (o dano/erro resolve; senao some)
                else { var l = Look(k, motionK, flashOk, Time.unscaledTime); r = l.r; col = l.col; if (l.now) { Ring(m.pos, r + 0.32f, Thick * 0.7f + 0.12f, Contorno); Ring(m.pos, r + 0.32f, Thick * 0.7f, col * 0.8f); } }
                Ring(m.pos, r, Thick + 0.12f, Contorno);   // contorno escuro por baixo (como o do HUD)
                Ring(m.pos, r, Thick, col);
            }
            mesh.Clear(); mesh.SetVertices(v); mesh.SetColors(c); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            if (cam) mesh.bounds = new Bounds(cam.transform.position, Vector3.one * 600);
        }

        void Ring(Vector3 p, float r, float w, Color col)
        {
            var lc = col.linear; int b = v.Count;
            for (int s = 0; s <= Seg; s++)
            {
                float a = s * Mathf.PI * 2 / Seg; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(p + d * (r - w * 0.5f) + Vector3.up * Lift); v.Add(p + d * (r + w * 0.5f) + Vector3.up * Lift);
                c.Add(lc); c.Add(lc); uv.Add(new Vector2(0.5f, 0.5f)); uv.Add(new Vector2(0.5f, 0.5f));
                if (s < Seg) { int i = b + s * 2; tri.Add(i); tri.Add(i + 1); tri.Add(i + 3); tri.Add(i); tri.Add(i + 3); tri.Add(i + 2); }
            }
        }

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var col); return col; }
    }
}
