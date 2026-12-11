using System;
using UnityEngine;

namespace LevantaBoi.Rhythm
{
    /// <summary>
    /// Limitador do master (pedido do audio: ~+7 dB de makeup num limitador com teto -1 dBFS, alvo -11 a -14 LUFS).
    /// O mixer do Unity nao tem limitador de verdade, entao ele roda no fim da cadeia, no AudioListener:
    /// lookahead curto (pico VERDADEIRO 4x: a amostra mais 3 pontos interpolados entre amostras por um FIR polifasico Lanczos
    /// de 8 taps, min-filter na janela), ataque dentro do lookahead e soltura exponencial. O pico entre amostras (intersample)
    /// passava antes: +1,3 dBTP no bossC e +1,5 no levanta (medicao do audio).
    /// Precisa ficar no mesmo GameObject do AudioListener.
    /// </summary>
    [RequireComponent(typeof(AudioListener))]
    public sealed class MasterLimiter : MonoBehaviour
    {
        /// <summary>+7 dB pedidos pelo audio, mais os 2 dB de folga dos stems (SongConductor.StemBase) para as alfaias do FEVER.</summary>
        [Range(0, 18)] public float makeupDb = 9f;
        [Range(-6, 0)] public float ceilingDb = -1f;
        [Range(0.5f, 10)] public float lookaheadMs = 2.5f;
        [Range(10, 500)] public float releaseMs = 120f;
        public bool bypass;
        [Tooltip("Deteccao de pico verdadeiro (4x). Desligado = pico por amostra (o de antes).")]
        public bool truePeak = true;

        // FIR polifasico 4x: 3 fases (0,25/0,5/0,75) x 8 taps (Lanczos a = 4). O ponto interpolado fica entre hist[3] e hist[4]
        const int Taps = 8;
        static readonly float[,] Poly = BuildPoly();
        static float[,] BuildPoly()
        {
            var h = new float[3, Taps];
            for (int p = 0; p < 3; p++)
            {
                double t = (p + 1) * 0.25, sum = 0;
                for (int k = 0; k < Taps; k++) { double x = t - (k - 3); double v = Math.Abs(x) < 1e-9 ? 1 : (Math.Sin(Math.PI * x) / (Math.PI * x)) * (Math.Abs(x) < 4 ? Math.Sin(Math.PI * x / 4) / (Math.PI * x / 4) : 0); h[p, k] = (float)v; sum += v; }
                for (int k = 0; k < Taps; k++) h[p, k] = (float)(h[p, k] / sum);   // ganho DC 1
            }
            return h;
        }
        float[] hist = Array.Empty<float>();    // ultimas 8 amostras por canal (anel)
        int hpos;

        /// <summary>Pico verdadeiro (4x) de um canal no ponto mais novo do anel: max(|amostra|, |3 interpolados|), atrasado 4 amostras.</summary>
        static float TruePeakOf(float[] h, int baseIdx, int head)
        {
            float best = 0;
            for (int p = 0; p < 3; p++)
            {
                float y = 0;
                for (int k = 0; k < Taps; k++) y += Poly[p, k] * h[baseIdx + ((head + k) & (Taps - 1))];
                float a = y < 0 ? -y : y; if (a > best) best = a;
            }
            return best;
        }

        /// <summary>Maior reducao de ganho (dB, positivo) desde a ultima leitura. Para debug/teste.</summary>
        public float TakeMaxReductionDb() { float r = maxRedDb; maxRedDb = 0; return r; }

        volatile float maxRedDb;
        float[] delay = Array.Empty<float>();   // amostras intercaladas (len quadros)
        float[] gReq = Array.Empty<float>();    // ganho pedido por quadro, anel de len+1
        long[] dq = Array.Empty<long>();        // fila monotona (quadros) do minimo na janela
        int len, pos, chans, dqHead, dqTail;
        long frame;
        float env = 1, makeup = 2.8184f, ceil = 0.8913f, relCoef;

        int outRate = 48000;   // lido na thread principal: outputSampleRate nao pode ser chamado na thread de audio

        void OnEnable() { outRate = AudioSettings.outputSampleRate; Setup(outRate, 2); }

        void Setup(int rate, int ch)
        {
            if (rate <= 0) rate = 48000;
            chans = ch; len = Mathf.Max(1, Mathf.RoundToInt(lookaheadMs * 0.001f * rate));
            delay = new float[len * ch]; gReq = new float[len + 1]; dq = new long[len + 2]; hist = new float[Taps * ch]; hpos = 0;
            dqHead = dqTail = 0; pos = 0; frame = 0; env = 1;
            relCoef = Mathf.Exp(-1f / (releaseMs * 0.001f * rate));
        }

        void Update() => Refresh();

        internal void Refresh()
        {
            makeup = Mathf.Pow(10, makeupDb / 20f);
            ceil = Mathf.Pow(10, ceilingDb / 20f);
        }

        void OnAudioFilterRead(float[] data, int channels) { if (!bypass) Process(data, channels, outRate); }

        internal void Process(float[] data, int channels, int rate)
        {
            if (channels != chans || delay.Length == 0) Setup(rate, channels);
            float mk = makeup, cl = ceil;
            int frames = data.Length / channels, ring = len + 1, cap = dq.Length;
            float worst = 1;
            for (int f = 0; f < frames; f++)
            {
                int o = f * channels;
                float peak = 0;
                for (int c = 0; c < channels; c++)
                {
                    float x = data[o + c] * mk; data[o + c] = x; float a = x < 0 ? -x : x; if (a > peak) peak = a;
                    if (truePeak) { hist[c * Taps + hpos] = x; }
                }
                if (truePeak)
                {   // hpos+1 = a mais velha do anel (k = 0); os interpolados ficam 4 amostras atras, dentro do lookahead
                    int head = (hpos + 1) & (Taps - 1);
                    for (int c = 0; c < channels; c++) { float tp = TruePeakOf(hist, c * Taps, head); if (tp > peak) peak = tp; }
                    hpos = (hpos + 1) & (Taps - 1);
                }
                float g = peak > cl ? cl / peak : 1f;
                gReq[(int)(frame % ring)] = g;
                // janela [frame-len, frame] (inclui a amostra que sai agora do atraso)
                while (dqTail != dqHead) { int b = (dqTail - 1 + cap) % cap; if (gReq[(int)(dq[b] % ring)] >= g) dqTail = b; else break; }
                dq[dqTail] = frame; dqTail = (dqTail + 1) % cap;
                while (frame - dq[dqHead] > len) dqHead = (dqHead + 1) % cap;
                float gMin = gReq[(int)(dq[dqHead] % ring)];

                env = gMin < env ? gMin : gMin + (env - gMin) * relCoef;   // desce na hora (o lookahead adiantou), sobe com soltura
                if (env < worst) worst = env;

                for (int c = 0; c < channels; c++)
                {
                    int di = pos * channels + c;
                    float y = delay[di] * env; delay[di] = data[o + c];
                    if (y > cl) y = cl; else if (y < -cl) y = -cl;   // rede de seguranca
                    data[o + c] = y;
                }
                pos = (pos + 1) % len; frame++;
            }
            float red = -20f * Mathf.Log10(Mathf.Max(worst, 1e-5f));
            if (red > maxRedDb) maxRedDb = red;
        }
    }
}
