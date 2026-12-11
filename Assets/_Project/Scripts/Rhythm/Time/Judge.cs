using System;
using LevantaBoi.Core;

namespace LevantaBoi.Rhythm
{
    /// <summary>Janelas de julgamento em segundos (GM.WIN do protoF). Brincante dobra tudo.</summary>
    [Serializable]
    public struct JudgeWindows
    {
        public double espelho, bom, raspou, contra, dodgeEarly, dodgeLate;

        public static JudgeWindows Default => new() { espelho = 0.045, bom = 0.090, raspou = 0.140, contra = 0.075, dodgeEarly = 0.30, dodgeLate = 0.12 };

        /// <summary>Janelas do Momento de Foco (GM.WINF, B1 §4.2): um pouco mais largas.</summary>
        public static JudgeWindows Focus => new() { espelho = 0.060, bom = 0.110, raspou = 0.160, contra = 0.075, dodgeEarly = 0.30, dodgeLate = 0.12 };

        public JudgeWindows Scaled(double k) => new() { espelho = espelho * k, bom = bom * k, raspou = raspou * k, contra = contra * k, dodgeEarly = dodgeEarly * k, dodgeLate = dodgeLate * k };

        /// <summary>Erro (s) -> julgamento; Miss se fora de todas as janelas.</summary>
        public Judgement Judge(double err)
        {
            double a = Math.Abs(err);
            return a <= espelho ? Judgement.Espelho : a <= bom ? Judgement.Bom : a <= raspou ? Judgement.Raspou : Judgement.Miss;
        }
    }

    /// <summary>
    /// Quantizador do som do jogador (GM.quantize): perto ou antes de uma colcheia = nela; atrasado mais de 30 ms =
    /// proxima semicolcheia (R1: 60 ms). Assim o som da mao sempre cai no grid.
    /// </summary>
    public static class Quantizer
    {
        public const double LateNow = 0.060;   // R1: ate 60 ms atrasado ainda soa na nota da grade

        /// <param name="sbPressed">batida ouvida do aperto</param>
        /// <param name="toSec">converte sb em segundos (no mesmo relogio de sbPressed)</param>
        /// <param name="pressSec">instante do aperto nesse relogio</param>
        public static (double sb, double err) Quantize(double sbPressed, Func<double, double> toSec, double pressSec, double minSb = double.NegativeInfinity)
        {
            double e8 = Math.Round(sbPressed * 2) / 2;
            double err = pressSec - toSec(e8);
            double tgt = err <= LateNow ? e8 : Math.Ceiling(sbPressed * 4 + 1e-6) / 4;
            while (tgt < minSb) tgt += 0.25;
            return (tgt, err);
        }

        public static double NextGrid(double sb, double div) => Math.Ceiling(sb * div - 1e-9) / div;
        public static double NextBar(double sb, int beatsPerBar = 2) => Math.Ceiling(sb / beatsPerBar - 1e-9) * beatsPerBar;
    }
}
