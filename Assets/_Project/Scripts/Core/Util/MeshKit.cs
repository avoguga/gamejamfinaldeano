using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LevantaBoi.Core
{
    /// <summary>
    /// Construtor de malha low-poly com cor por vertice (normais chapadas por face, como no PSX). Usado no cenario
    /// procedural e nos personagens provisorios; tudo vira uma malha so por peca/pedaco (poucas chamadas de desenho).
    /// </summary>
    public sealed class MeshKit
    {
        readonly List<Vector3> v = new(); readonly List<Vector3> n = new(); readonly List<Color> c = new(); readonly List<Vector2> uv = new(); readonly List<int> t = new();
        public Matrix4x4 M = Matrix4x4.identity;
        public int VertexCount => v.Count;

        public MeshKit Push(Matrix4x4 m) { M = m; return this; }
        public void Reset() => M = Matrix4x4.identity;

        public void Quad(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Color col, bool twoSided = false)
        {
            a = M.MultiplyPoint3x4(a); b = M.MultiplyPoint3x4(b); cc = M.MultiplyPoint3x4(cc); d = M.MultiplyPoint3x4(d);
            var nn = Vector3.Cross(b - a, d - a).normalized;
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(cc); v.Add(d);
            for (int k = 0; k < 4; k++) { n.Add(nn); c.Add(col); }
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
            t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);   // horario visto de fora (frente na Unity)
            if (twoSided) { var m = M; M = Matrix4x4.identity; Quad(d, cc, b, a, col); M = m; }
        }

        /// <summary>Quad com a face da frente virada para 'toward' (inverte a ordem se precisar).</summary>
        public void QuadToward(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Color col, Vector3 toward)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, cc - a), toward) >= 0) Quad(a, b, cc, d, col); else Quad(d, cc, b, a, col);
        }

        public void Tri(Vector3 a, Vector3 b, Vector3 cc, Color col)
        {
            a = M.MultiplyPoint3x4(a); b = M.MultiplyPoint3x4(b); cc = M.MultiplyPoint3x4(cc);
            var nn = Vector3.Cross(b - a, cc - a).normalized; int i = v.Count;
            v.Add(a); v.Add(b); v.Add(cc); for (int k = 0; k < 3; k++) { n.Add(nn); c.Add(col); uv.Add(Vector2.zero); }
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
        }

        /// <summary>Caixa centrada em ctr com tamanho s. top/side permitem degrade (topo mais claro, base com AO).</summary>
        public void Box(Vector3 ctr, Vector3 s, Color col, float topLift = 1.08f, float bottomAO = 0.8f)
        {
            Vector3 h = s * 0.5f;
            Vector3 p000 = ctr + new Vector3(-h.x, -h.y, -h.z), p100 = ctr + new Vector3(h.x, -h.y, -h.z), p110 = ctr + new Vector3(h.x, h.y, -h.z), p010 = ctr + new Vector3(-h.x, h.y, -h.z);
            Vector3 p001 = ctr + new Vector3(-h.x, -h.y, h.z), p101 = ctr + new Vector3(h.x, -h.y, h.z), p111 = ctr + new Vector3(h.x, h.y, h.z), p011 = ctr + new Vector3(-h.x, h.y, h.z);
            var top = col * topLift; top.a = 1; var bot = col * bottomAO; bot.a = 1;
            QuadGrad(p001, p101, p111, p011, bot, col);   // +z
            QuadGrad(p100, p000, p010, p110, bot, col);   // -z
            QuadGrad(p101, p100, p110, p111, bot, col);   // +x
            QuadGrad(p000, p001, p011, p010, bot, col);   // -x
            Quad(p010, p011, p111, p110, top);            // topo
            Quad(p000, p100, p101, p001, bot);            // base
        }

        void QuadGrad(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Color low, Color high)
        {
            int i = v.Count; Quad(a, b, cc, d, high);
            c[i] = low; c[i + 1] = low;
        }

        public void Cylinder(Vector3 baseCtr, float height, float r0, float r1, int sides, Color col, bool caps = true, float bottomAO = 0.85f)
        {
            var lo = col * bottomAO; lo.a = 1;
            for (int k = 0; k < sides; k++)
            {
                float a0 = k * Mathf.PI * 2 / sides, a1 = (k + 1) * Mathf.PI * 2 / sides;
                Vector3 d0 = new(Mathf.Cos(a0), 0, Mathf.Sin(a0)), d1 = new(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                Vector3 b0 = baseCtr + d0 * r0, b1 = baseCtr + d1 * r0, t0 = baseCtr + d0 * r1 + Vector3.up * height, t1 = baseCtr + d1 * r1 + Vector3.up * height;
                int i = v.Count; Quad(b1, b0, t0, t1, col); c[i] = lo; c[i + 1] = lo;
                if (caps)
                {
                    if (r1 > 0.001f) Tri(baseCtr + Vector3.up * height, t1, t0, col);
                    if (r0 > 0.001f) Tri(baseCtr, b0, b1, lo);
                }
            }
        }

        public void Sphere(Vector3 ctr, float r, int seg, Color col)
        {
            int rings = Mathf.Max(3, seg / 2);
            for (int y = 0; y < rings; y++)
                for (int x = 0; x < seg; x++)
                {
                    Vector3 P(int xx, int yy) { float th = yy * Mathf.PI / rings, ph = xx * Mathf.PI * 2 / seg; return ctr + new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph)) * r; }
                    var a = P(x, y); var b = P(x + 1, y); var cc = P(x + 1, y + 1); var d = P(x, y + 1);
                    int i0 = v.Count;
                    Quad(a, b, cc, d, col);
                    // normais lisas na esfera (rosto/cabeca)
                    var mc = M.MultiplyPoint3x4(ctr);
                    n[i0] = (M.MultiplyPoint3x4(a) - mc).normalized; n[i0 + 1] = (M.MultiplyPoint3x4(b) - mc).normalized;
                    n[i0 + 2] = (M.MultiplyPoint3x4(cc) - mc).normalized; n[i0 + 3] = (M.MultiplyPoint3x4(d) - mc).normalized;
                }
        }

        public Mesh Build(string name)
        {
            var m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        public void Clear() { v.Clear(); n.Clear(); c.Clear(); uv.Clear(); t.Clear(); M = Matrix4x4.identity; }

        public static GameObject Spawn(string name, Mesh mesh, Material mat, Transform parent)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return go;
        }
    }
}
