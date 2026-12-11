using System.Collections.Generic;
using UnityEngine;

namespace LevantaBoi.Feel
{
    /// <summary>
    /// REBOBINAR estilo fita VHS (pedido do usuario: falha critica volta 2-4 batidas, como o Sayonara Wild Hearts). Menos de
    /// 0,5 s: faixas de tracking escuras rolando pela tela, riscos de velocidade (branco/ciano/magenta) correndo para tras
    /// (para a esquerda) e, no pos (FeelDirector), dessatura + tinta azulada + _PSX_Rewind (scanlines/rasgo do arte).
    /// Malha propria em espaco de camera, PSX FX recortado. REDUZIR MOVIMENTO: nada corre; so a troca de cor do pos.
    /// </summary>
    public sealed class RewindFx
    {
        public const float W = 480f, H = 270f, Depth = 0.55f, Dur = 0.45f;
        float t = 99, dur = Dur;
        Mesh mesh; Material mat; Texture2D tex; GameObject go;
        readonly List<Vector3> v = new(); readonly List<Color> c = new(); readonly List<Vector2> uv = new(); readonly List<int> tri = new();
        struct Streak { public float y, x0, len, speed; public int col; }
        readonly Streak[] streaks = new Streak[22];
        static readonly Color[] Cols = { new(1, 1, 1), new(0.294f, 0.941f, 0.784f), new(0.91f, 0.251f, 0.604f), new(0.435f, 0.659f, 1f) };
        static readonly Color Banda = new(0.141f, 0.102f, 0.267f), BandaL = new(0.43f, 0.66f, 1f);
        System.Random rnd = new(3);

        public bool Active => t < dur;
        /// <summary>Envelope 0..1 (sobe em 2 quadros, segura, cai no ultimo terco).</summary>
        public float K { get { if (t >= dur) return 0; if (t < 0.035f) return t / 0.035f; float r = (dur - t) / (dur * 0.33f); return Mathf.Clamp01(r); } }
        public float T => t;

        public void Play(float seconds = Dur)
        {
            t = 0; dur = Mathf.Clamp(seconds, 0.2f, 0.5f);   // regra: efeito < 0,5 s
            for (int i = 0; i < streaks.Length; i++)
                streaks[i] = new Streak { y = 30 + (float)rnd.NextDouble() * 210, x0 = (float)rnd.NextDouble() * 600, len = 30 + (float)rnd.NextDouble() * 110, speed = 1300 + (float)rnd.NextDouble() * 900, col = rnd.Next(Cols.Length) };
        }

        public void Stop() { t = 99; if (mesh) mesh.Clear(); }

        public void Ensure(Transform parent, Shader sh)
        {
            if (mesh || !sh) return;
            tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "Feel_Branco3" };
            var px = new Color32[16]; for (int i = 0; i < 16; i++) px[i] = new Color32(255, 255, 255, 255); tex.SetPixels32(px); tex.Apply();
            mat = new Material(sh) { name = "Feel_Rebobinar", renderQueue = 3030 };
            mat.SetTexture("_BaseMap", tex); mat.SetFloat("_FogK", 0); mat.SetFloat("_SnapK", 0); mat.SetFloat("_Exact", 1);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One); mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
            mesh = new Mesh { name = "Feel_Rebobinar" }; mesh.MarkDynamic();
            go = new GameObject("Feel_RewindFx") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
        }

        public void Destroy() { if (go) Object.Destroy(go); if (mesh) Object.Destroy(mesh); if (mat) Object.Destroy(mat); if (tex) Object.Destroy(tex); }

        /// <summary>dt em tempo real (o rebobinar acontece com a musica parada/arrastando).</summary>
        public void Build(Camera cam, float dt, float motionK)
        {
            t += dt;   // o relogio anda mesmo sem malha (sem shader o efeito nao pode ficar ligado para sempre)
            if (!mesh) return;
            v.Clear(); c.Clear(); uv.Clear(); tri.Clear();
            if (!Active || !cam || motionK <= 0) { mesh.Clear(); return; }
            go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity; go.transform.localScale = Vector3.one;
            float tq = Mathf.Floor(t * 30f) / 30f;   // 30 fps: fita, nao fumaca
            Vector3 P(float x, float y) => cam.ViewportToWorldPoint(new Vector3(x / W, 1f - y / H, Depth));
            void Q(float x0, float y0, float x1, float y1, Color col) { int b = v.Count; v.Add(P(x0, y0)); v.Add(P(x1, y0)); v.Add(P(x1, y1)); v.Add(P(x0, y1)); var lc = col.linear; for (int k = 0; k < 4; k++) { c.Add(lc); uv.Add(new Vector2(0.5f, 0.5f)); } tri.Add(b); tri.Add(b + 1); tri.Add(b + 2); tri.Add(b); tri.Add(b + 2); tri.Add(b + 3); }
            // 2 faixas de tracking subindo rapido (de baixo para cima, como fita voltando)
            for (int i = 0; i < 4; i++)   // SPEC_UI_GAME §6: 4 linhas de varredura
            {
                float y = H - Mathf.Repeat(tq * 900f + i * 72f, H + 20);
                Q(0, y, W, y + 4, Banda); Q(0, y + 4, W, y + 5, BandaL);
            }
            // riscos correndo para a esquerda (para tras)
            float k2 = Mathf.Clamp01(K * 1.4f);
            foreach (var s in streaks)
            {
                float x = Mathf.Repeat(s.x0 - tq * s.speed, W + 160) - 80;
                float len = s.len * k2; if (len < 2) continue;
                Q(x, s.y, x + len, s.y + 1.5f, Cols[s.col]);
            }
            mesh.Clear(); mesh.SetVertices(v); mesh.SetColors(c); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            mesh.bounds = new Bounds(cam.transform.position, Vector3.one * 100);
        }
    }
}
