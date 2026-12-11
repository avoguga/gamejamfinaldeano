using System;
using System.Collections.Generic;

namespace LevantaBoi.Rhythm
{
    /// <summary>
    /// Ajustes de latencia do jogador. audioOffset = quanto o som chega atrasado ao ouvido (fone bluetooth etc.);
    /// inputOffset = quanto a tecla chega atrasada. Ouvido = dsp - outputLatency - audioOffset.
    /// </summary>
    [Serializable]
    public struct LatencySettings
    {
        public double audioOffset, inputOffset;
        public bool brincante;      // modo acessivel: janelas x2
        public const string KeyAudio = "lb.audioOffsetMs", KeyInput = "lb.inputOffsetMs", KeyBrincante = "lb.brincante";
    }

    /// <summary>
    /// Teste de calibracao (B2 §7): o jogador bate junto com 16 cliques; descarta o primeiro compasso e os extremos e
    /// usa a mediana do erro. C# puro.
    /// </summary>
    public sealed class CalibrationSession
    {
        readonly List<double> errs = new();
        public int Discard = 2;
        public int Count => errs.Count;

        public void AddTap(double tapSec, double nearestClickSec) => errs.Add(tapSec - nearestClickSec);

        /// <summary>Mediana dos erros depois de descartar os primeiros e o 1/8 mais distante; NaN se poucos toques.</summary>
        public double Result()
        {
            if (errs.Count - Discard < 4) return double.NaN;
            var l = errs.GetRange(Discard, errs.Count - Discard);
            l.Sort();
            double med = l[l.Count / 2];
            l.Sort((a, b) => Math.Abs(a - med).CompareTo(Math.Abs(b - med)));
            int keep = Math.Max(3, l.Count - Math.Max(1, l.Count / 8));
            l = l.GetRange(0, keep);
            l.Sort();
            return l.Count % 2 == 1 ? l[l.Count / 2] : (l[l.Count / 2 - 1] + l[l.Count / 2]) * 0.5;
        }

        public void Clear() => errs.Clear();
    }
}
