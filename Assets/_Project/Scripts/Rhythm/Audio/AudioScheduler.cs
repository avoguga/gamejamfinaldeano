using System;
using System.Collections.Generic;
using LevantaBoi.Core;
using UnityEngine;
using UnityEngine.Audio;

namespace LevantaBoi.Rhythm
{
    /// <summary>
    /// Agenda sons no grid: pool de AudioSources com PlayScheduled e o lookahead do protoF (a cada semicolcheia que
    /// entra na janela de antecedencia, avisa OnGrid(sb, dsp) para quem precisa soar NO tempo).
    /// </summary>
    [DefaultExecutionOrder(-900)]
    public sealed class AudioScheduler : MonoBehaviour
    {
        [SerializeField] int voices = 24;
        [SerializeField] double lookahead = 0.12;
        [SerializeField] AudioMixerGroup sfxGroup, handGroup;

        /// <summary>sb da semicolcheia e o dsp exato em que ela soa.</summary>
        public event Action<double, double> OnGrid;

        SongConductor cond;
        readonly List<AudioSource> pool = new();
        readonly List<double> startAt = new();
        int next;
        double lastGrid = double.NegativeInfinity;

        void Awake()
        {
            Services.Register(this);
            for (int i = 0; i < voices; i++)
            {
                var go = new GameObject("Voz_" + i); go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = 0;
                pool.Add(s); startAt.Add(double.NegativeInfinity);
            }
        }

        void OnDestroy() => Services.Unregister(this);

        void Start()
        {
            cond = Services.Get<SongConductor>();
            if (cond != null) { cond.Seeked += sb => lastGrid = sb - 0.25 - 1e-6; cond.Resumed += OnResumed; }
        }

        public void ResetGrid(double fromSb) => lastGrid = fromSb - 1e-6;

        void Update()
        {
            if (cond == null || !cond.Playing) return;
            double horizonDsp = cond.DspNow + lookahead;
            // rewind pendente (ancora nova no futuro): nao emite a grade da tomada velha com o relogio da nova
            if (cond.Timeline.Last.dsp > horizonDsp) return;
            double horizonSb = cond.Timeline.SbAt(horizonDsp);
            if (double.IsNegativeInfinity(lastGrid)) lastGrid = Math.Floor(cond.Sb * 4) / 4 - 1e-6;
            int guard = 0;
            for (double g = Math.Floor(lastGrid * 4 + 1 + 1e-6) / 4; g <= horizonSb && guard < 64; g += 0.25, guard++)
            {
                lastGrid = g;
                OnGrid?.Invoke(g, cond.DspOfSb(g));
            }
        }

        public enum Bus { Sfx, Hand }

        /// <summary>Toca clip no instante dsp (ja no grid). pitch = razao de playback.</summary>
        public AudioSource PlayAt(AudioClip clip, double dsp, float vol = 1, float pitch = 1, Bus bus = Bus.Sfx, float pan = 0)
        {
            if (!clip) return null;
            int k = next; var s = pool[k]; next = (next + 1) % pool.Count;
            if (!s) return null;
            s.Stop();
            s.clip = clip; s.volume = vol; s.pitch = pitch; s.panStereo = pan;
            s.outputAudioMixerGroup = bus == Bus.Hand ? handGroup : sfxGroup;
            double now = AudioSettings.dspTime;
            startAt[k] = dsp > now ? dsp : now + 0.003;
            s.PlayScheduled(startAt[k]);
            return s;
        }

        // pausa em que o dsp andou d: o que estava agendado e ainda nao tinha soado entra d depois (no mesmo ponto da musica)
        void OnResumed(double pauseDsp, double d)
        {
            for (int i = 0; i < pool.Count; i++)
                if (pool[i] && startAt[i] > pauseDsp) { startAt[i] += d; pool[i].Stop(); pool[i].PlayScheduled(startAt[i]); }
        }
    }
}
