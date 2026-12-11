using System;
using System.Collections.Generic;
using LevantaBoi.Core;

namespace LevantaBoi.Rhythm
{
    [Serializable]
    public struct SpeedKey { public double b, v, ramp; public SpeedKey(double b, double v, double ramp) { this.b = b; this.v = v; this.ramp = ramp; } }

    [Serializable]
    public struct SlowWindow { public double bar, bars, timeScale; public SlowWindow(double bar, double bars, double ts) { this.bar = bar; this.bars = bars; timeScale = ts; } }

    /// <summary>
    /// O relogio do mundo do B2: tb = TB(sb). Fora do foco dTB/dsb = velocidade da pista; no foco, x timeScale
    /// (rampa de entrada 1/4 de batida, saida 1/2). Pre-calculado em tabela (passo 1/32), monotonico e inversivel.
    /// Porte direto de js/game/timeline.js.
    /// </summary>
    public sealed class TrackBeatMap
    {
        public const double Step = 1.0 / 32, Sb0 = -16, Sb1 = 480;
        readonly int n;
        readonly float[] tbTab, tsTab;
        readonly List<SpeedKey> speed;
        readonly List<SlowWindow> slows;

        public TrackBeatMap(IList<SpeedKey> speedKeys, IList<SlowWindow> slowWindows)
        {
            speed = new List<SpeedKey>(speedKeys ?? Array.Empty<SpeedKey>());
            if (speed.Count == 0) speed.Add(new SpeedKey(0, 1, 0));
            slows = new List<SlowWindow>(slowWindows ?? Array.Empty<SlowWindow>());
            n = (int)Math.Ceiling((Sb1 - Sb0) / Step) + 1;
            tbTab = new float[n]; tsTab = new float[n];
            double tb = 0;
            for (int i = 0; i < n; i++)
            {
                double sb = Sb0 + i * Step, fm = FocusMul(sb), r = BaseSpeed(sb) * fm;
                tsTab[i] = (float)fm; tbTab[i] = (float)tb; tb += r * Step;
            }
        }

        public double BaseSpeed(double sb)
        {
            double v = speed[0].v;
            for (int i = 1; i < speed.Count; i++)
            {
                var k = speed[i]; if (sb < k.b) break;
                double r = k.ramp > 0 ? k.ramp : 0.01;
                v = LBMath.Lerp(v, k.v, LBMath.Smooth((sb - k.b) / r));
            }
            return v;
        }

        public double FocusMul(double sb)
        {
            double m = 1;
            foreach (var f in slows)
            {
                double end = f.bar + f.bars * 2;
                if (sb < f.bar || sb > end + 0.5) continue;
                double k = sb < f.bar + 0.25 ? LBMath.Smooth((sb - f.bar) / 0.25) : sb < end ? 1 : 1 - LBMath.Smooth((sb - end) / 0.5);
                m = Math.Min(m, LBMath.Lerp(1, f.timeScale, k));
            }
            return m;
        }

        double Idx(double sb) => LBMath.Clamp((sb - Sb0) / Step, 0, n - 1.001);

        public double TB(double sb) { double f = Idx(sb); int i = (int)f; double k = f - i; return tbTab[i] + (tbTab[i + 1] - tbTab[i]) * k; }

        /// <summary>Fator de camera lenta do mundo em sb (1 = normal, 0,1 = foco).</summary>
        public double TS(double sb) => tsTab[(int)Math.Round(Idx(sb))];

        /// <summary>Primeira sb que alcanca tb (paradas devolvem o inicio da parada).</summary>
        public double SB(double tb)
        {
            if (tb <= tbTab[0]) return Sb0;
            int lo = 0, hi = n - 1;
            while (hi - lo > 1) { int m = (lo + hi) >> 1; if (tbTab[m] < tb) lo = m; else hi = m; }
            double d = tbTab[hi] - tbTab[lo], k = d > 1e-9 ? (tb - tbTab[lo]) / d : 0;
            return Sb0 + (lo + k) * Step;
        }
    }
}
