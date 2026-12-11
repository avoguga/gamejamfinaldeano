using System.Collections.Generic;
using LevantaBoi.Core;
using UnityEngine;

namespace LevantaBoi.Gameplay
{
    /// <summary>
    /// Cenario provisorio procedural em volta da espinha da pista (porte de TRACK.buildFallbackMesh + o casario de
    /// Maceio), em pedacos de malha com cor por vertice e o shader PSX Lit: paralelepipedo com faixas por batida
    /// (metronomo visual), calcadas, casario colorido com platibanda, postes e fios de bandeirinha (tunel = meia
    /// batida), pilares sob a rua elevada e a roda (arena) com postes, lanternas e o povo em meio-tom.
    /// A arte .glb de unity-assets substitui pecas sem mexer no gameplay.
    /// </summary>
    public sealed class WorldBuilder : MonoBehaviour
    {
        public float chunkTb = 8;
        TrackSampler tr;
        RunChart chart;
        Rhythm.TrackBeatMap map;
        System.Random rng = new(91823);
        static Color H(string h) => LBMath.Hex(h);
        static readonly Color[] Chita = { H("#D7263D"), H("#FFC233"), H("#1B4FBF"), H("#2FBF71"), H("#FF3FA4"), H("#FF7A1A"), H("#7B2CBF") };
        static readonly Color[] Casas = { H("#E8A86A"), H("#D9C4A3"), H("#8E4436"), H("#C26A44"), H("#2E7480"), H("#7473A0"), H("#A08A9A"), H("#F1E6CC"), H("#3F6E45"), H("#B79F86") };

        public void Build(TrackSampler track, Rhythm.TrackBeatMap beatMap, RunChart ch, double sb0, double sb1, IList<SetPieceDef> setPieces)
        {
            tr = track; map = beatMap; chart = ch;
            float tb0 = Mathf.Max(0, (float)map.TB(sb0) - 6), tb1 = Mathf.Min(tr.TbEnd - 1, (float)map.TB(sb1) + 10);
            SetPieceDef tun = null; foreach (var s in setPieces) if (s.id == "bandeirinhas") tun = s;
            float tunA = tun != null ? (float)map.TB(tun.b0) : -1, tunB = tun != null ? (float)map.TB(tun.b1) : -1;
            var mat = PsxMaterials.VertexLit(0, 1);
            var matFacade = PsxMaterials.VertexLit(0.6f, 1);
            for (float a = tb0; a < tb1; a += chunkTb)
            {
                float b = Mathf.Min(tb1, a + chunkTb);
                var ground = new MeshKit(); var houses = new MeshKit(); var props = new MeshKit();
                Road(ground, a, b);
                Houses(houses, a, b);
                Poles(props, a, b, tunA, tunB);
                var root = new GameObject($"Rua_tb{a:000}").transform; root.SetParent(transform, false);
                MeshKit.Spawn("Chao", ground.Build("chao"), mat, root);
                MeshKit.Spawn("Casario", houses.Build("casario"), matFacade, root);
                MeshKit.Spawn("Postes", props.Build("postes"), mat, root);
            }
            Obstacles();
            SetLayer(transform);
        }

        void Road(MeshKit k, float a, float b)
        {
            const float step = 0.5f, HW = TrackSampler.HW;
            for (float t = a; t < b - 1e-3f; t += step)
            {
                var s0 = tr.Sample(t); var s1 = tr.Sample(t + step);
                bool odd = Mathf.FloorToInt(t) % 2 == 1;
                Color pedra = odd ? H("#5a5560") : H("#4b4752"), calc = odd ? H("#C9B9A0") : H("#B8A88E"), meio = H("#3E3A45");
                // rua em 4 faixas (quadras <= 2 u para o warp afim nao rasgar)
                Vector3 y15 = Vector3.up * 0.15f, y32 = Vector3.up * 0.32f;
                for (int i = 0; i < 4; i++)
                {
                    float x0 = -HW + i * HW / 2, x1 = x0 + HW / 2;
                    k.QuadToward(s0.Lateral(x0) + y15, s0.Lateral(x1) + y15, s1.Lateral(x1) + y15, s1.Lateral(x0) + y15, (i == 1 || i == 2) && Mathf.FloorToInt(t * 2) % 4 == 0 ? meio : pedra, Vector3.up);
                }
                foreach (var sd in new[] { -1, 1 })
                {
                    float xi = sd * HW, xo = sd * (HW + 1.6f);
                    k.QuadToward(s0.Lateral(xi) + y32, s0.Lateral(xo) + y32, s1.Lateral(xo) + y32, s1.Lateral(xi) + y32, calc, Vector3.up);
                    k.QuadToward(s0.Lateral(xi) + y15, s0.Lateral(xi) + y32, s1.Lateral(xi) + y32, s1.Lateral(xi) + y15, calc * 0.8f, -s0.side * sd);   // meio-fio virado para a rua
                }
                // rua elevada: pilares e parede
                if (s0.pos.y > 0.4f && Mathf.FloorToInt(t * 2) % 2 == 0)
                    foreach (var sd in new[] { -1, 1 }) k.Box(s0.Lateral(sd * (HW + 0.9f)) - Vector3.up * (s0.pos.y * 0.5f - 0.15f), new Vector3(0.5f, s0.pos.y, 0.5f), H("#8a6a4a"));
            }
            // chao alem das casas (terreno escuro)
            for (float t = a; t < b - 1e-3f; t += 2)
            {
                var s0 = tr.Sample(t); var s1 = tr.Sample(Mathf.Min(b, t + 2));
                foreach (var sd in new[] { -1, 1 })
                {
                    Vector3 Fl(TrackFrame f, float x) { var p = f.Lateral(x); p.y = Mathf.Min(0, f.pos.y) + 0.0f; return p; }
                    float a0 = sd * (HW + 1.6f), a1 = sd * 40;
                    k.QuadToward(Fl(s0, a0), Fl(s0, a1), Fl(s1, a1), Fl(s1, a0), H("#2E2A55"), Vector3.up);
                }
            }
        }

        void Houses(MeshKit k, float a, float b)
        {
            foreach (var sd in new[] { -1, 1 })
            {
                float t = a + (float)rng.NextDouble() * 0.5f;
                while (t < b)
                {
                    float w = 4 + (float)rng.NextDouble() * 3, h = 4 + (float)rng.NextDouble() * 3.2f, d = 5;
                    float dt = w / TrackSampler.UnitsPerTb;
                    var f = tr.Sample(t + dt * 0.5f);
                    float baseY = Mathf.Min(0.32f, f.pos.y + 0.32f);
                    var ctr = f.pos + f.side * sd * (TrackSampler.HW + 1.6f + d * 0.5f);
                    ctr.y = baseY + h * 0.5f;
                    var rot = Quaternion.LookRotation(-f.side * sd, Vector3.up);   // fachada para a rua
                    Color c = Casas[rng.Next(Casas.Length)];
                    k.Push(Matrix4x4.TRS(ctr, rot, Vector3.one));
                    k.Box(Vector3.zero, new Vector3(w - 0.15f, h, d), c, 1.0f, 0.7f);
                    k.Box(new Vector3(0, h * 0.5f + 0.25f, -d * 0.5f + 0.15f), new Vector3(w - 0.1f, 0.5f, 0.3f), c * 1.12f);              // platibanda
                    k.Box(new Vector3(0, h * 0.5f - 0.05f, -d * 0.5f - 0.02f), new Vector3(w - 0.1f, 0.12f, 0.06f), H("#F1E6CC"));          // friso
                    float doorX = ((float)rng.NextDouble() - 0.5f) * (w - 2.2f);
                    k.Box(new Vector3(doorX, -h * 0.5f + 1.05f, -d * 0.5f - 0.03f), new Vector3(1.0f, 2.1f, 0.06f), H("#1F3B32"));          // porta
                    int nw = Mathf.Max(1, Mathf.FloorToInt((w - 1.5f) / 1.6f));
                    for (int i = 0; i < nw; i++)
                    {
                        float wx = -w * 0.5f + 1.1f + i * (w - 2.2f) / Mathf.Max(1, nw - 1);
                        if (Mathf.Abs(wx - doorX) < 1.0f) continue;
                        k.Box(new Vector3(wx, -h * 0.5f + 1.5f, -d * 0.5f - 0.03f), new Vector3(0.8f, 1.1f, 0.06f), rng.NextDouble() < 0.5 ? H("#163E4E") : H("#2E7480"));
                        if (h > 5.2f) k.Box(new Vector3(wx, -h * 0.5f + 3.8f, -d * 0.5f - 0.03f), new Vector3(0.7f, 0.9f, 0.06f), H("#163E4E"));
                    }
                    k.Reset();
                    t += dt + 0.05f + (float)rng.NextDouble() * 0.25f;
                }
            }
        }

        void Poles(MeshKit k, float a, float b, float tunA, float tunB)
        {
            const float HW = TrackSampler.HW;
            for (float t = Mathf.Ceil(a * 2) / 2; t < b; t += 0.5f)
            {
                bool tun = t >= tunA && t < tunB;
                if (!tun && Mathf.Abs(t % 2) > 0.01f) continue;
                var s = tr.Sample(t);
                if (Mathf.RoundToInt(t * 2) % 4 == 0)
                    foreach (var sd in new[] { -1, 1 }) k.Box(s.Lateral(sd * (HW + 0.8f)) + Vector3.up * 1.95f, new Vector3(0.16f, 3.6f, 0.16f), H("#343B42"));
                float hgt = tun ? 2.4f : 3.4f; const int K = 9;
                var rot = Quaternion.LookRotation(s.tangent, Vector3.up);
                for (int q = 0; q < K; q++)
                {
                    float u = (q + 0.5f) / K, x = (u - 0.5f) * 2 * (HW + 0.8f);
                    var p = s.Lateral(x) + Vector3.up * (hgt - Mathf.Sin(u * Mathf.PI) * 0.45f);
                    var c = Chita[(q + Mathf.RoundToInt(t * 2)) % Chita.Length];
                    k.Push(Matrix4x4.TRS(p, rot, Vector3.one));
                    k.Tri(new Vector3(-0.17f, 0, 0), new Vector3(0.17f, 0, 0), new Vector3(0, -0.4f, 0), c);
                    k.Tri(new Vector3(0.17f, 0, 0), new Vector3(-0.17f, 0, 0), new Vector3(0, -0.4f, 0), c * 0.8f);
                    k.Reset();
                }
            }
        }

        void Obstacles()
        {
            if (chart == null) return;
            var mat = PsxMaterials.VertexLit(0, 1);
            foreach (var o in chart.obst)
            {
                if (o.kind == "masc") continue;   // o mascarado e um ator (ActorRig)
                float tb = (float)map.TB(o.b);
                var s = tr.Sample(tb);
                var k = new MeshKit();
                k.Push(Matrix4x4.TRS(s.Lateral(o.x) + Vector3.up * 0.15f, Quaternion.LookRotation(s.tangent, Vector3.up), Vector3.one));
                switch (o.kind)
                {
                    case "banco":
                        k.Box(new Vector3(0, 0.45f, 0), new Vector3(o.w * 2, 0.12f, 0.6f), H("#8E4436"));
                        k.Box(new Vector3(0, 0.8f, 0.27f), new Vector3(o.w * 2, 0.5f, 0.08f), H("#C26A44"));
                        foreach (var sx in new[] { -0.7f, 0.7f }) k.Box(new Vector3(sx * o.w, 0.2f, 0), new Vector3(0.1f, 0.4f, 0.5f), H("#3A1E16"));
                        break;
                    case "varal":
                        foreach (var sd in new[] { -1, 1 }) k.Box(new Vector3(sd * (TrackSampler.HW + 0.5f), 0.6f, 0), new Vector3(0.12f, 1.2f, 0.12f), H("#5A3424"));
                        k.Box(new Vector3(0, 0.95f, 0), new Vector3(TrackSampler.HW * 2 + 1, 0.04f, 0.04f), H("#F1E6CC"));
                        for (int i = 0; i < 7; i++) k.Box(new Vector3(-3f + i, 0.7f, 0), new Vector3(0.55f, 0.5f, 0.03f), Chita[i % Chita.Length]);
                        break;
                    case "platibanda":
                        k.Box(new Vector3(0, 0.35f, 0), new Vector3(TrackSampler.HW * 2, 0.7f, 0.4f), H("#E8A86A"));
                        k.Box(new Vector3(0, 0.75f, 0), new Vector3(TrackSampler.HW * 2 + 0.2f, 0.12f, 0.5f), H("#F1E6CC"));
                        break;
                    default:
                        k.Box(new Vector3(0, 0.5f, 0), new Vector3(o.w * 2, 1f, 1f), H("#8F7A6E"));
                        break;
                }
                MeshKit.Spawn($"Obst_{o.kind}_{o.b}", k.Build(o.kind), mat, transform);
            }
        }

        /// <summary>A roda: chao de terra batida, 8 postes no raio 12,5 com lanternas e fios, e o povo em volta.</summary>
        public void BuildArena(Vector3 c, out List<ActorRig> crowd)
        {
            crowd = new List<ActorRig>();
            var k = new MeshKit();
            k.Cylinder(c + Vector3.down * 0.05f, 0.2f, 16, 16, 24, H("#8F7A6E"), true);
            k.Cylinder(c + Vector3.up * 0.15f, 0.02f, 9.5f, 9.5f, 24, H("#B79F86"), true);
            for (int i = 0; i < 8; i++)
            {
                float a = (22.5f + i * 45) * Mathf.Deg2Rad; var p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 12.5f;
                k.Box(p + Vector3.up * 2.4f, new Vector3(0.22f, 4.8f, 0.22f), H("#343B42"));
                k.Box(p + Vector3.up * 4.6f, new Vector3(0.35f, 0.45f, 0.35f), H("#FFC86B"));
                float a2 = (22.5f + (i + 3) * 45) * Mathf.Deg2Rad; var p2 = c + new Vector3(Mathf.Cos(a2), 0, Mathf.Sin(a2)) * 12.5f;
                for (int q = 1; q < 14; q++)
                {
                    float u = q / 14f; var fp = Vector3.Lerp(p, p2, u) + Vector3.up * (4.4f - Mathf.Sin(u * Mathf.PI) * 0.8f);
                    var rot = Quaternion.LookRotation(p2 - p, Vector3.up);
                    k.Push(Matrix4x4.TRS(fp, rot, Vector3.one));
                    k.Tri(new Vector3(0, 0, -0.17f), new Vector3(0, 0, 0.17f), new Vector3(0, -0.4f, 0), Chita[(q + i) % Chita.Length]);
                    k.Tri(new Vector3(0, 0, 0.17f), new Vector3(0, 0, -0.17f), new Vector3(0, -0.4f, 0), Chita[(q + i) % Chita.Length] * 0.8f);
                    k.Reset();
                }
            }
            var arena = new GameObject("Roda").transform; arena.SetParent(transform, false);
            MeshKit.Spawn("Chao_Roda", k.Build("roda"), PsxMaterials.VertexLit(0, 1), arena);
            var lamp = MeshKit.Spawn("Lanternas_Brilho", BuildLampGlow(c), PsxMaterials.Lit(Color.white, 1), arena);
            for (int ring = 0; ring < 2; ring++)
            {
                int n = ring == 0 ? 22 : 30; float r = ring == 0 ? 13.6f : 15.2f;
                for (int i = 0; i < n; i++)
                {
                    float a = (i + ring * 0.5f) * Mathf.PI * 2 / n; var p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r;
                    var go = new GameObject("Povo_" + ring + "_" + i); go.transform.SetParent(arena, false);
                    var rig = go.AddComponent<ActorRig>(); rig.kind = ActorRig.Kind.Povo; rig.tint = Color.Lerp(Color.white, Chita[(i + ring) % Chita.Length], 0.35f); rig.DanceIdle = "pisada"; rig.Speed01 = 0.5f;
                    rig.SetPose(p, (c - p).normalized, 0, 0, 0);
                    crowd.Add(rig);
                }
            }
            SetLayer(arena);
        }

        /// <summary>Cenario na camada 8: o QTE esconde essa camada (fundo chapado, B1).</summary>
        public int sceneryLayer = 8;
        void SetLayer(Transform t) { foreach (var c in t.GetComponentsInChildren<Transform>(true)) c.gameObject.layer = sceneryLayer; }

        Mesh BuildLampGlow(Vector3 c)
        {
            var k = new MeshKit();
            for (int i = 0; i < 8; i++) { float a = (22.5f + i * 45) * Mathf.Deg2Rad; var p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 12.5f; k.Box(p + Vector3.up * 4.6f, new Vector3(0.25f, 0.32f, 0.25f), H("#FFE2A0")); }
            return k.Build("lanternas");
        }
    }
}
