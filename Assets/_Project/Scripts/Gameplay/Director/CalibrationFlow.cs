using System;
using System.Collections.Generic;
using LevantaBoi.Core;
using LevantaBoi.Rhythm;
using UnityEngine;

namespace LevantaBoi.Gameplay
{
    /// <summary>
    /// CALIBRAR do titulo (porte do protoF main.js startCalib/calibKey/calibFrame).
    /// Passo 1: 4 apitos de contagem e 8 bumbos a 120 bpm; o jogador bate junto. A mediana do erro, sem os extremos,
    /// vira o AJUSTE DO TEMPO (Latency.inputOffset: o juiz compara tecla - inputOffset com o dsp agendado da nota).
    /// Passo 2: bumbo em loop e um quadrado que pisca; setas mexem o OLHO (Latency.audioOffset, atrasa o que se ve)
    /// ate o piscar cair no bumbo; ESPACO confirma e salva. ESC sai sem mudar nada.
    /// </summary>
    public sealed class CalibrationFlow
    {
        const double Spb = 0.5;
        readonly SongConductor cond; readonly MenuAudio au; readonly CalibState st;
        readonly List<double> beats = new(), errs = new();
        double end, loopT, nextBeat, dspOff = double.NaN, oldInput, oldAudio;

        public CalibrationFlow(SongConductor cond, MenuAudio au, CalibState st) { this.cond = cond; this.au = au; this.st = st; }

        /// <summary>dsp "agora" com resolucao de quadro: o dspTime anda em blocos do buffer, entao segue o tempo real
        /// ancorado no maior (dsp - real) visto recentemente.</summary>
        double Now()
        {
            double real = Time.realtimeSinceStartupAsDouble, o = AudioSettings.dspTime - real;
            dspOff = double.IsNaN(dspOff) || o > dspOff || dspOff - o > 0.05 ? o : dspOff - Time.unscaledDeltaTime * 0.0005;
            return real + dspOff;
        }

        public void Start()
        {
            oldInput = cond.Latency.inputOffset; oldAudio = cond.Latency.audioOffset;
            beats.Clear(); errs.Clear(); dspOff = double.NaN;
            double t0 = AudioSettings.dspTime + 0.6;
            for (int i = 0; i < 4; i++) au?.CalibApito(t0 + i * Spb);
            for (int i = 0; i < 8; i++) { double t = t0 + (4 + i) * Spb; au?.CalibZab(t, i % 2 == 0); beats.Add(t); }
            end = t0 + 12.5 * Spb;
            st.step = 1; st.taps = 0; st.blink = false; Show();
        }

        void Show() { st.inputMs = (int)Math.Round(cond.Latency.inputOffset * 1000); st.olhoMs = (int)Math.Round(cond.Latency.audioOffset * 1000); }

        /// <summary>Um quadro. Devolve true quando acabou (confirmado ou cancelado).</summary>
        public bool Tick(bool tap, bool lf, bool rt, bool ok, bool back)
        {
            double now = Now();
            if (back) { au?.CalibStop(); cond.Latency.inputOffset = oldInput; cond.Latency.audioOffset = oldAudio; return true; }
            if (st.step == 1)
            {
                if (tap)
                {
                    au?.CalibToque();
                    double bd = 1e9; foreach (var b in beats) { double d = now - b; if (Math.Abs(d) < Math.Abs(bd)) bd = d; }
                    if (Math.Abs(bd) < 0.2) { errs.Add(bd); st.taps = errs.Count; }
                }
                if (now > end)
                {
                    var e = new List<double>(errs); e.Sort();
                    if (e.Count >= 4) { e.RemoveAt(0); e.RemoveAt(e.Count - 1); }
                    if (e.Count > 0) cond.Latency.inputOffset = Math.Clamp(Math.Round(e[e.Count / 2], 3), -0.25, 0.25);
                    st.step = 2; loopT = now + 0.3; nextBeat = loopT; Show();
                }
                return false;
            }
            while (nextBeat < now + 0.15) { au?.CalibZab(nextBeat, false); nextBeat += Spb; }
            if (lf || rt) { cond.Latency.audioOffset = Math.Clamp(Math.Round(cond.Latency.audioOffset + (rt ? 0.005 : -0.005), 3), -0.25, 0.25); Show(); }
            double heard = now - cond.OutputLatency - cond.Latency.audioOffset;
            double ph = (heard - loopT) / Spb; ph -= Math.Floor(ph);
            st.blink = heard >= loopT && ph < 0.12;
            if (ok) { cond.SaveLatency(); au?.CalibStop(); return true; }
            return false;
        }
    }
}
