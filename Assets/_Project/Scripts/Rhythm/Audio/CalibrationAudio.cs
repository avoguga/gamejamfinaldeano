using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace LevantaBoi.Rhythm
{
    /// <summary>
    /// Sons da pagina CALIBRAR (igual ao protoF main.js startCalib): 4 apitos de contagem, depois a zabumba no grid alternando
    /// forte (batidas pares) e fraca; o toque do jogador = CAL_Toque (tick agudo, diferente da zabumba). Tudo com PlayScheduled
    /// (amostra exata) e ignoreListenerPause. Os WAV CAL_* tem o transiente a 24 amostras (0,5 ms) do inicio: OnsetSec.
    /// Bank ids: cal_apito, cal_zab_forte, cal_zab, cal_toque (sem WAV o SfxBankSO toca um som sintetico).
    /// </summary>
    public sealed class CalibrationAudio : MonoBehaviour
    {
        public SfxBankSO bank;
        public AudioMixerGroup group;
        [Range(0, 2)] public float volume = 1f, apitoGain = 1.6f;
        /// <summary>Atraso do transiente dentro dos WAV CAL_* (24 amostras a 48 kHz). O som "bate" em dsp + OnsetSec.</summary>
        public const double OnsetSec = 24.0 / 48000.0;

        public struct Click { public double dsp; public string id; public bool beat; }

        /// <summary>Plano do metronomo (puro, testado): countIn apitos e depois `beats` zabumbas, uma por batida a partir de dspStart.
        /// beat = true nos cliques que contam para medir o erro do jogador (so a zabumba).</summary>
        public static List<Click> Plan(double dspStart, double spb, int countIn, int beats)
        {
            var L = new List<Click>();
            for (int i = 0; i < countIn; i++) L.Add(new Click { dsp = dspStart + i * spb, id = "cal_apito" });
            for (int i = 0; i < beats; i++) L.Add(new Click { dsp = dspStart + (countIn + i) * spb, id = i % 2 == 0 ? "cal_zab_forte" : "cal_zab", beat = true });
            return L;
        }

        AudioSource[] pool; int next;
        readonly List<double> beatDsp = new();
        public IReadOnlyList<double> BeatDsp => beatDsp;

        /// <summary>Agenda o metronomo e devolve o dsp de cada zabumba (o instante audivel = dsp + OnsetSec).</summary>
        public List<double> StartMetronome(double dspStart, double spb = 0.5, int countIn = 4, int beats = 8)
        {
            Stop(); beatDsp.Clear();
            foreach (var c in Plan(dspStart, spb, countIn, beats))
            {
                Play(c.id, c.dsp - OnsetSec, c.id == "cal_apito" ? apitoGain : 1f);   // compensa o onset: o transiente cai no grid
                if (c.beat) beatDsp.Add(c.dsp);
            }
            return new List<double>(beatDsp);
        }

        /// <summary>Retorno do toque do jogador, agora.</summary>
        public void Tick() => Play("cal_toque", AudioSettings.dspTime + 0.005, 1f);

        public void Stop() { if (pool != null) foreach (var s in pool) if (s) s.Stop(); }

        void Play(string id, double dsp, float g)
        {
            if (!bank) return;
            var (clip, gain) = bank.Get(id); if (!clip) return;
            if (pool == null)
            {
                pool = new AudioSource[16];
                for (int i = 0; i < pool.Length; i++) { var go = new GameObject("Calib_" + i); go.transform.SetParent(transform, false); var s = go.AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = 0; s.ignoreListenerPause = true; s.outputAudioMixerGroup = group; pool[i] = s; }
            }
            var src = pool[next]; next = (next + 1) % pool.Length;
            src.Stop(); src.clip = clip; src.volume = Mathf.Clamp01(volume * gain * g); src.PlayScheduled(dsp);
        }
    }
}
