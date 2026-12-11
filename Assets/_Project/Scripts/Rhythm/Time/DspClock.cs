using System;

namespace LevantaBoi.Rhythm
{
    /// <summary>
    /// Suaviza o AudioSettings.dspTime (que anda aos saltos de um buffer) usando o relogio de tempo real.
    /// Guarda um deslocamento filtrado off = dsp - rt; a estimativa e rt + off, nunca volta para tras.
    /// Tambem serve para converter o timestamp de uma tecla (tempo real) para o relogio de audio.
    /// </summary>
    public sealed class DspClock
    {
        double off, lastDspRead = double.NaN, lastOut = double.NegativeInfinity;
        bool init;
        public double Smoothing = 0.15;      // peso de cada leitura nova
        public double MaxDrift = 0.050;      // erro acima disso = salto (pausa, troca de dispositivo): reancora

        public void Reset() { init = false; lastDspRead = double.NaN; lastOut = double.NegativeInfinity; }

        /// <summary>Chamar uma vez por quadro com as leituras atuais.</summary>
        public double Update(double dspNow, double realNow)
        {
            double o = dspNow - realNow;
            if (!init) { off = o; init = true; }
            else if (dspNow != lastDspRead)
            {
                double e = o - off;
                if (Math.Abs(e) > MaxDrift) off = o; else off += e * Smoothing;
            }
            lastDspRead = dspNow;
            double t = realNow + off;
            if (t < lastOut) t = lastOut;    // monotonico
            lastOut = t;
            return t;
        }

        public double Now => lastOut;

        /// <summary>Converte um instante em tempo real (ex.: InputAction.CallbackContext.time) para dsp.</summary>
        public double RealToDsp(double real) => real + off;
    }
}
