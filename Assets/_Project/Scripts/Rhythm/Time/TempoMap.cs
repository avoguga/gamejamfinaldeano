using System;
using System.Collections.Generic;

namespace LevantaBoi.Rhythm
{
    [Serializable]
    public struct TempoPoint
    {
        public double b, bpm;
        public TempoPoint(double b, double bpm) { this.b = b; this.bpm = bpm; }
    }

    /// <summary>
    /// Mapa de andamento autoral (S.PLAN do protoF): segundos de musica &lt;-&gt; batidas da musica (sb).
    /// Linear por partes; antes do primeiro ponto vale o primeiro andamento. C# puro, testado em EditMode.
    /// </summary>
    public sealed class TempoMap
    {
        readonly double[] b, bpm, sec;   // inicio de cada segmento em batidas e em segundos

        public int Count => b.Length;

        public TempoMap(IList<TempoPoint> plan)
        {
            if (plan == null || plan.Count == 0) plan = new[] { new TempoPoint(0, 120) };
            var list = new List<TempoPoint>(plan);
            list.Sort((x, y) => x.b.CompareTo(y.b));
            int n = list.Count;
            b = new double[n]; bpm = new double[n]; sec = new double[n];
            for (int i = 0; i < n; i++)
            {
                b[i] = list[i].b; bpm[i] = list[i].bpm;
                sec[i] = i == 0 ? b[0] * 60.0 / bpm[0] : sec[i - 1] + (b[i] - b[i - 1]) * 60.0 / bpm[i - 1];
            }
        }

        int SegBySb(double sb) { int i = 0; for (int j = 1; j < b.Length; j++) { if (b[j] <= sb) i = j; else break; } return i; }
        int SegBySec(double s) { int i = 0; for (int j = 1; j < sec.Length; j++) { if (sec[j] <= s) i = j; else break; } return i; }

        /// <summary>Segundos desde sb = 0 ate sb (negativo antes de 0).</summary>
        public double SongToSec(double sb) { int i = SegBySb(sb); return sec[i] + (sb - b[i]) * 60.0 / bpm[i]; }

        public double SecToSong(double s) { int i = SegBySec(s); return b[i] + (s - sec[i]) * bpm[i] / 60.0; }

        public double BpmAt(double sb) => bpm[SegBySb(sb)];

        /// <summary>Segundos por batida em sb.</summary>
        public double SpbAt(double sb) => 60.0 / BpmAt(sb);
    }
}
