using System;
using LevantaBoi.Core;
using LevantaBoi.Rhythm;
using UnityEngine;

namespace LevantaBoi.Gameplay
{
    /// <summary>
    /// A rua como espinha amostrada por batida de pista (porte de js/game/track.js). pos = base (rumo integrado das
    /// curvas) + ondulacao lateral presa ao compasso + altura; 1 tb ~ 4 u. O protoF e destro (three.js); aqui o eixo Z e
    /// espelhado na saida, entao "lado" continua sendo a direita do corredor. C# puro (testavel).
    /// </summary>
    public sealed class TrackSampler
    {
        public const float DT = 0.25f, HW = 3.8f, UnitsPerTb = 4f;
        int n;
        Vector3[] P, T, SD;
        float[] BK, CV;
        public float TbStart => 0;
        public float TbEnd { get; private set; }
        public float MinRadius { get; private set; }
        public double MinRadiusAtSb { get; private set; }
        public Vector3 ArenaCenter { get; private set; }

        readonly ChartDataSO tl;
        readonly TrackBeatMap map;

        public TrackSampler(ChartDataSO tl, TrackBeatMap map, double endSb = 196, float arenaX = 583f)
        {
            this.tl = tl; this.map = map;
            Build(endSb, arenaX);
        }

        double CurveLat(double sb)
        {
            double z = 0;
            foreach (var c in tl.curves)
            {
                if (sb < c.b0 - 1 || sb > c.b1 + 1) continue;
                double w = LBMath.Smoother((sb - c.b0) / 4) * (1 - LBMath.Smoother((sb - (c.b1 - 4)) / 4));
                z += c.amp * Math.Cos(2 * Math.PI * (sb - c.b0) / c.period) * w * ((int)Math.Floor(c.b0 / 2) % 2 == 1 ? -1 : 1);
            }
            return z;
        }

        double Heading(double sb) { double h = 0; foreach (var t in tl.turns) h += t.deg * Math.PI / 180 * LBMath.Smoother((sb - t.b) / (t.bars * 2)); return h; }

        double Height(double sb)
        {
            var K = tl.height; double h = K[0].h;
            for (int i = 1; i < K.Count; i++)
            {
                if (sb < K[i].b) { var a = K[i - 1]; var b = K[i]; return LBMath.Lerp(a.h, b.h, LBMath.Smooth((sb - a.b) / (b.b - a.b))); }
                h = K[i].h;
            }
            return h;
        }

        void Build(double endSb, float arenaX)
        {
            double tbEnd = map.TB(endSb) + 4;
            n = (int)Math.Ceiling(tbEnd / DT) + 2;
            P = new Vector3[n]; T = new Vector3[n]; SD = new Vector3[n]; BK = new float[n]; CV = new float[n];
            double bx = 0, bz = 0;
            double jb0 = map.TB(tl.jump.b0), jb1 = map.TB(tl.jump.b1), jh0 = Height(tl.jump.b0);
            var px = new double[n]; var py = new double[n]; var pz = new double[n];
            for (int i = 0; i < n; i++)
            {
                double tb = i * DT, sb = map.SB(tb), th = Heading(sb), lat = CurveLat(sb), h = Height(sb);
                if (tb >= jb0) { double u = LBMath.Clamp((tb - jb0) / Math.Max(0.1, jb1 - jb0), 0, 1); h = LBMath.Lerp(jh0, 0, u) + tl.jump.arc * Math.Sin(Math.PI * u) * (1 - u * 0.3); }
                px[i] = bx - Math.Sin(th) * lat; py[i] = h; pz[i] = bz + Math.Cos(th) * lat;
                bx += Math.Cos(th) * UnitsPerTb * DT; bz += Math.Sin(th) * UnitsPerTb * DT;
            }
            int e = Math.Max(0, n - 1 - (int)Math.Round(4 / DT));
            double ox = arenaX - 10 - px[e], oz = -pz[e];
            for (int i = 0; i < n; i++) P[i] = new Vector3((float)(px[i] + ox), (float)py[i], (float)-(pz[i] + oz));   // espelha Z
            double prevTh = double.NaN;
            for (int i = 0; i < n; i++)
            {
                int a = Math.Max(0, i - 1), b = Math.Min(n - 1, i + 1);
                var t = (P[b] - P[a]).normalized; T[i] = t;
                var flat = new Vector3(t.x, 0, t.z).normalized;
                SD[i] = new Vector3(flat.z, 0, -flat.x);   // direita no espaco canhoto da Unity
                double th = Math.Atan2(-t.z, t.x), k = 0;   // rumo no espaco do protoF (curvatura positiva = vira para a direita)
                if (!double.IsNaN(prevTh)) { double d = th - prevTh; while (d > Math.PI) d -= 2 * Math.PI; while (d < -Math.PI) d += 2 * Math.PI; k = d / (UnitsPerTb * DT); }
                prevTh = th; CV[i] = (float)k;
            }
            float kMax = 0; int kAt = 0; for (int i = 4; i < n - 4; i++) { float k = Mathf.Abs(CV[i]); if (k > kMax) { kMax = k; kAt = i; } }
            MinRadius = kMax > 1e-6f ? 1 / kMax : 1e9f; MinRadiusAtSb = map.SB(kAt * DT);
            for (int i = 0; i < n; i++) { float s = 0; for (int j = -3; j <= 3; j++) s += CV[Math.Clamp(i + j, 0, n - 1)]; BK[i] = Mathf.Clamp(s / 7f * 2.4f, -0.21f, 0.21f); }
            TbEnd = (n - 1) * DT;
            ArenaCenter = new Vector3(arenaX, 0, 0);
        }

        public TrackFrame Sample(float tb)
        {
            float f = Mathf.Clamp(tb / DT, 0, n - 1.0001f); int i = (int)f, j = i + 1; float k = f - i;
            return new TrackFrame
            {
                pos = Vector3.LerpUnclamped(P[i], P[j], k),
                tangent = Vector3.LerpUnclamped(T[i], T[j], k).normalized,
                side = Vector3.LerpUnclamped(SD[i], SD[j], k).normalized,
                bank = Mathf.LerpUnclamped(BK[i], BK[j], k),
                curvature = Mathf.LerpUnclamped(CV[i], CV[j], k),
            };
        }

        public Vector3 Lateral(float tb, float x) { var s = Sample(tb); return s.pos + s.side * x; }
    }
}
