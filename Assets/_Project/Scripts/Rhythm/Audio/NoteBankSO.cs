using System;
using System.Collections.Generic;
using UnityEngine;

namespace LevantaBoi.Rhythm
{
    /// <summary>
    /// Banco de amostras por altura (as notas da mao). Pega a amostra mais proxima e transpoe por pitch.
    /// Sem amostras, gera um dedilhado sintetico (Karplus-Strong) para o jogo nunca ficar mudo.
    /// </summary>
    [CreateAssetMenu(menuName = "LevantaBoi/Musica/Banco de Notas", fileName = "SO_BancoNotas")]
    public sealed class NoteBankSO : ScriptableObject
    {
        [Serializable] public struct Sample { public int midi; public AudioClip clip; }
        public List<Sample> samples = new();
        [Range(0, 1)] public float volume = 0.8f;

        [NonSerialized] AudioClip synth;

        public (AudioClip clip, float pitch) Get(int midi)
        {
            int best = -1, bd = int.MaxValue;
            for (int i = 0; i < samples.Count; i++) { if (!samples[i].clip) continue; int d = Math.Abs(samples[i].midi - midi); if (d < bd) { bd = d; best = i; } }
            if (best >= 0) return (samples[best].clip, Mathf.Pow(2f, (midi - samples[best].midi) / 12f));
            synth ??= ProceduralAudio.Pluck("Mao_Sintetica_72", 72, 0.9f);
            return (synth, Mathf.Pow(2f, (midi - 72) / 12f));
        }
    }

    /// <summary>Sons gerados em codigo (provisorios ate o audio entregar os WAV).</summary>
    public static class ProceduralAudio
    {
        const int Rate = 48000;

        public static AudioClip Pluck(string name, int midi, float seconds, float bright = 0.5f)
        {
            int n = (int)(Rate * seconds);
            var data = new float[n];
            double f = 440.0 * Math.Pow(2, (midi - 69) / 12.0);
            int period = Math.Max(2, (int)(Rate / f));
            var buf = new float[period];
            var rng = new System.Random(midi * 7919);
            for (int i = 0; i < period; i++) buf[i] = (float)(rng.NextDouble() * 2 - 1);
            float decay = 0.996f;
            for (int i = 0; i < n; i++)
            {
                int j = i % period, k = (i + 1) % period;
                float v = buf[j];
                buf[j] = (v * bright + buf[k] * (1 - bright)) * decay;
                float env = i < 48 ? i / 48f : 1f;
                data[i] = v * 0.5f * env;
            }
            var c = AudioClip.Create(name, n, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }

        public static AudioClip Thump(string name, float hz = 70, float seconds = 0.3f, float noise = 0.1f)
        {
            int n = (int)(Rate * seconds);
            var data = new float[n]; var rng = new System.Random(17);
            double ph = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, env = Mathf.Exp(-t * 14f);
                ph += 2 * Math.PI * (hz * (1 + 1.5f * Mathf.Exp(-t * 40f))) / Rate;
                data[i] = (float)(Math.Sin(ph) * env + (rng.NextDouble() * 2 - 1) * noise * Mathf.Exp(-t * 60f)) * 0.8f;
            }
            var c = AudioClip.Create(name, n, 1, Rate, false); c.SetData(data, 0); return c;
        }

        public static AudioClip Tick(string name, float hz = 2400, float seconds = 0.05f)
        {
            int n = (int)(Rate * seconds);
            var data = new float[n];
            for (int i = 0; i < n; i++) { float t = i / (float)Rate; data[i] = Mathf.Sin(2 * Mathf.PI * hz * t) * Mathf.Exp(-t * 90f) * 0.6f; }
            var c = AudioClip.Create(name, n, 1, Rate, false); c.SetData(data, 0); return c;
        }

        public static AudioClip Noise(string name, float seconds = 0.12f, float decay = 30f, int seed = 3)
        {
            int n = (int)(Rate * seconds);
            var data = new float[n]; var rng = new System.Random(seed);
            for (int i = 0; i < n; i++) { float t = i / (float)Rate; data[i] = (float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-t * decay) * 0.5f; }
            var c = AudioClip.Create(name, n, 1, Rate, false); c.SetData(data, 0); return c;
        }
    }
}
