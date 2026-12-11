using System.Collections.Generic;
using UnityEngine;

namespace LevantaBoi.Feel
{
    /// <summary>
    /// Estilhaco de espelho no acerto (JUICE, PLAYTEST_1): losangos que saem do ponto do acerto em leque e piscam no ciclo do
    /// espelho da roupa (branco, claro, azul apagado, ouro; degrau de 12 fps), caem e encolhem em ~0,35 s. ESPELHO = 10,
    /// BOM = 5, RASPOU = 0. Billboard na camera, PSX FX recortado (sem alfa). REDUZIR FLASHES: sem o branco, so ouro/claro.
    /// </summary>
    public sealed class MirrorShards
    {
        public const int Max = 160;
        struct S { public Vector3 p, v; public float t, life, size; public int ph; }
        readonly List<S> ps = new();
        Mesh mesh; Material mat; Texture2D tex; GameObject go;
        readonly List<Vector3> v = new(); readonly List<Color> c = new(); readonly List<Vector2> uv = new(); readonly List<int> tri = new();
        static readonly Color[] Ciclo = { Color.white, new(0.86f, 0.9f, 0.95f), new(0.43f, 0.66f, 1f), new(1f, 0.78f, 0.25f) };
        static readonly Color[] CicloSuave = { new(1f, 0.9f, 0.55f), new(0.86f, 0.9f, 0.95f), new(1f, 0.78f, 0.25f) };
        System.Random rnd = new(11);

        public int Count => ps.Count;

        public void Burst(Vector3 at, int n, Camera cam)
        {
            if (n <= 0 || !cam) return;
            for (int i = 0; i < n && ps.Count < Max; i++)
            {
                float a = (i + (float)rnd.NextDouble() * 0.7f) / n * Mathf.PI * 2;
                var d = cam.transform.right * Mathf.Cos(a) + cam.transform.up * (Mathf.Sin(a) * 0.9f + 0.35f);
                ps.Add(new S { p = at, v = d * (3.2f + (float)rnd.NextDouble() * 2.5f), life = 0.28f + (float)rnd.NextDouble() * 0.14f, size = 0.26f + (float)rnd.NextDouble() * 0.12f, ph = rnd.Next(4) });
            }
        }

        public void Clear() { ps.Clear(); if (mesh) mesh.Clear(); }

        public void Ensure(Transform parent, Shader sh)
        {
            if (mesh || !sh) return;
            tex = new Texture2D(16, 16, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Feel_Losango" };
            var px = new Color32[256];
            for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++)
            {
                float fx = Mathf.Abs(x - 7.5f), fy = Mathf.Abs(y - 7.5f); bool on = fx * 1.4f + fy <= 8f;
                byte g = (byte)(fx * 1.4f + fy < 3.5f ? 255 : 215);   // miolo mais claro (facetado)
                px[y * 16 + x] = on ? new Color32(g, g, g, 255) : new Color32(0, 0, 0, 0);
            }
            tex.SetPixels32(px); tex.Apply();
            mat = new Material(sh) { name = "Feel_Estilhacos", renderQueue = 3012 };
            mat.SetTexture("_BaseMap", tex); mat.SetFloat("_FogK", 0.2f); mat.SetFloat("_Exact", 1);   // ARTE: cores exatas (fitas/espelho batem com o HUD e o brilho do chapeu)
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One); mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
            mesh = new Mesh { name = "Feel_Estilhacos" }; mesh.MarkDynamic();
            go = new GameObject("Feel_MirrorShards") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
        }

        public void Destroy() { if (go) Object.Destroy(go); if (mesh) Object.Destroy(mesh); if (mat) Object.Destroy(mat); if (tex) Object.Destroy(tex); }

        public void Build(Camera cam, float dt, bool flashOk)
        {
            if (!mesh) return;
            v.Clear(); c.Clear(); uv.Clear(); tri.Clear();
            go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity; go.transform.localScale = Vector3.one;
            for (int i = ps.Count - 1; i >= 0; i--)
            {
                var s = ps[i]; s.t += dt;
                if (s.t >= s.life) { ps.RemoveAt(i); continue; }
                s.v.y -= 9f * dt; s.v *= Mathf.Max(0, 1 - 2.2f * dt); s.p += s.v * dt; ps[i] = s;
                if (!cam) continue;
                float k = s.t / s.life, sz = s.size * (1 - k * 0.7f);
                var cyc = flashOk ? Ciclo : CicloSuave;
                var col = cyc[(Mathf.FloorToInt(s.t * 12f) + s.ph) % cyc.Length].linear;
                Vector3 ax = cam.transform.right * sz, ay = cam.transform.up * sz * 1.3f;
                int b = v.Count;
                v.Add(s.p - ax - ay); v.Add(s.p + ax - ay); v.Add(s.p + ax + ay); v.Add(s.p - ax + ay);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
                c.Add(col); c.Add(col); c.Add(col); c.Add(col);
                tri.Add(b); tri.Add(b + 2); tri.Add(b + 1); tri.Add(b); tri.Add(b + 3); tri.Add(b + 2);
            }
            mesh.Clear(); mesh.SetVertices(v); mesh.SetColors(c); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            if (cam) mesh.bounds = new Bounds(cam.transform.position, Vector3.one * 600);
        }
    }
}
