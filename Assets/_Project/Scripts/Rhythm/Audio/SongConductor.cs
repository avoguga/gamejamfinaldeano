using System;
using LevantaBoi.Core;
using UnityEngine;
using UnityEngine.Audio;

namespace LevantaBoi.Rhythm
{
    /// <summary>
    /// O maestro: um relogio so (AudioSettings.dspTime). Toca os stems por PlayScheduled em dois decks (A/B) para
    /// o rewind trocar de posicao sem corte, e publica sb (batida da musica, ouvida) e tb (batida do mundo).
    /// Roda antes de todo mundo (DefaultExecutionOrder -1000). Sem stems o relogio anda do mesmo jeito.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class SongConductor : MonoBehaviour
    {
        [SerializeField] SongDataSO song;
        [SerializeField] AudioMixerGroup stemsGroup;
        [Tooltip("Atraso do primeiro PlayScheduled (s). Folga para o audio preparar os buffers.")]
        [SerializeField] double startDelay = 0.25;
        [Tooltip("Quantos buffers de DSP somam a latencia de saida estimada.")]
        [SerializeField] float outputBuffers = 2f;

        public SongDataSO Song => song;
        public TempoMap Tempo { get; private set; }
        public SongTimeline Timeline { get; private set; }
        public TrackBeatMap TrackMap { get; set; }
        public DspClock Clock { get; } = new();
        public LatencySettings Latency;

        /// <summary>dsp agora (suavizado). Para agendar som: sempre &gt; Now.</summary>
        public double DspNow { get; private set; }
        /// <summary>dsp que o jogador esta OUVINDO agora (descontada a latencia de saida e a calibracao).</summary>
        public double DspHeard { get; private set; }
        public double OutputLatency { get; private set; }
        public double Sb { get; private set; }
        public double Tb { get; private set; }
        public double TimeScaleWorld { get; private set; } = 1;
        public bool Playing { get; private set; }
        public JudgeWindows Windows => Latency.brincante ? JudgeWindows.Default.Scaled(2) : JudgeWindows.Default;

        /// <summary>Disparado quando a musica pula (rewind/seek). Argumento: sb de destino.</summary>
        public event Action<double> Seeked;

        AudioSource[] deckA = Array.Empty<AudioSource>(), deckB = Array.Empty<AudioSource>();
        bool onA = true;

        void Awake()
        {
            Services.Register(this);
            Latency.audioOffset = PlayerPrefs.GetFloat(LatencySettings.KeyAudio, 0) / 1000.0;
            Latency.inputOffset = PlayerPrefs.GetFloat(LatencySettings.KeyInput, 0) / 1000.0;
            Latency.brincante = PlayerPrefs.GetInt(LatencySettings.KeyBrincante, 0) == 1;
            if (song != null) Bind(song);
        }

        void OnDestroy() => Services.Unregister(this);

        public void Bind(SongDataSO data)
        {
            song = data;
            Tempo = data.Tempo;
            Timeline = new SongTimeline(Tempo);
            TrackMap ??= new TrackBeatMap(null, null);
            BuildDecks();
        }

        void BuildDecks()
        {
            foreach (var s in deckA) if (s) Destroy(s.gameObject);
            foreach (var s in deckB) if (s) Destroy(s.gameObject);
            int n = 0; foreach (var st in song.stems) if (st.clip) n++;
            deckA = new AudioSource[n]; deckB = new AudioSource[n];
            int i = 0;
            foreach (var st in song.stems)
            {
                if (!st.clip) continue;
                deckA[i] = MakeSource("Stem_A_" + st.id, st.clip);
                deckB[i] = MakeSource("Stem_B_" + st.id, st.clip);
                i++;
            }
        }

        AudioSource MakeSource(string name, AudioClip clip)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = clip; s.playOnAwake = false; s.loop = false; s.spatialBlend = 0; s.outputAudioMixerGroup = stemsGroup;
            return s;
        }

        double RecomputeLatency()
        {
            AudioSettings.GetDSPBufferSize(out int len, out _);
            int rate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
            return len * outputBuffers / rate;
        }

        // ------------------------------------------------------------ controle
        /// <summary>Comeca a tocar com sb = sbStart daqui a startDelay. Devolve o dsp de inicio.</summary>
        public double Play(double sbStart)
        {
            if (Tempo == null) Bind(song);
            Clock.Reset();
            DspNow = Clock.Update(AudioSettings.dspTime, Time.realtimeSinceStartupAsDouble);
            double at = AudioSettings.dspTime + startDelay;
            Timeline.Reset(at, sbStart);
            ScheduleDeck(onA ? deckA : deckB, at, sbStart);
            Playing = true;
            Tick();
            return at;
        }

        /// <summary>
        /// Rewind/seek sem corte: no instante dspAt (de preferencia uma linha de compasso no futuro) a musica passa a
        /// estar em sbTarget. O deck atual para ali; o outro deck comeca ali.
        /// </summary>
        public void SeekAt(double dspAt, double sbTarget)
        {
            if (!Playing) { Play(sbTarget); return; }
            var cur = onA ? deckA : deckB; var nxt = onA ? deckB : deckA;
            foreach (var s in cur) if (s) s.SetScheduledEndTime(dspAt);
            ScheduleDeck(nxt, dspAt, sbTarget);
            onA = !onA;
            Timeline.AddAnchor(dspAt, sbTarget);
            Seeked?.Invoke(sbTarget);
        }

        void ScheduleDeck(AudioSource[] deck, double dspAt, double sb)
        {
            double sec = Tempo.SongToSec(sb) + song.startOffsetSec;
            foreach (var s in deck)
            {
                if (!s || !s.clip) continue;
                s.Stop();
                if (sec >= 0)
                {
                    int smp = (int)(sec * s.clip.frequency);
                    if (smp >= s.clip.samples) continue;
                    s.timeSamples = smp; s.PlayScheduled(dspAt);
                }
                else { s.timeSamples = 0; s.PlayScheduled(dspAt - sec); }   // antes de sb 0: espera o zero
            }
        }

        public void Stop()
        {
            foreach (var s in deckA) if (s) s.Stop();
            foreach (var s in deckB) if (s) s.Stop();
            Playing = false;
        }

        public void Pause(bool on) { AudioListener.pause = on; }

        // ------------------------------------------------------------ relogio
        void Update() => Tick();

        void Tick()
        {
            if (Timeline == null) return;
            OutputLatency = RecomputeLatency();
            DspNow = Clock.Update(AudioSettings.dspTime, Time.realtimeSinceStartupAsDouble);
            DspHeard = DspNow - OutputLatency - Latency.audioOffset;
            if (!Playing) return;
            Sb = Timeline.SbAt(DspHeard);
            Tb = TrackMap.TB(Sb);
            TimeScaleWorld = TrackMap.TS(Sb);
        }

        // ------------------------------------------------------------ conversoes
        /// <summary>dsp em que sb SOA no alto-falante (tomada atual): use para PlayScheduled.</summary>
        public double DspOfSb(double sb) => Timeline.DspOf(sb);

        /// <summary>dsp em que sb e OUVIDO (= DspOfSb + latencias): use para julgar.</summary>
        public double HeardOfSb(double sb) => Timeline.DspOf(sb) - OutputLatency - Latency.audioOffset;

        /// <summary>Converte o timestamp de uma tecla (InputAction time, tempo real) no relogio "ouvido".</summary>
        public double HeardOfInput(double realTime) => Clock.RealToDsp(realTime) - Latency.inputOffset - OutputLatency - Latency.audioOffset;

        public double SbOfHeard(double heard) => Timeline.SbAt(heard);

        public double SpbAt(double sb) => Tempo.SpbAt(sb);

        /// <summary>schedAt do protoF: o instante de sb, ou "agora + 3 ms" se ja passou.</summary>
        public (double dsp, bool onGrid) SchedAt(double sb)
        {
            double t = DspOfSb(sb), now = AudioSettings.dspTime;
            return t > now + 0.003 ? (t, true) : (now + 0.003, false);
        }

        public (double sb, double err) Quantize(double heard, double minSb = double.NegativeInfinity)
            => Quantizer.Quantize(SbOfHeard(heard), HeardOfSb, heard, minSb);

        public double NextGridDsp(double div) => DspOfSb(Quantizer.NextGrid(Sb + 0.05, div));

        public void SaveLatency()
        {
            PlayerPrefs.SetFloat(LatencySettings.KeyAudio, (float)(Latency.audioOffset * 1000));
            PlayerPrefs.SetFloat(LatencySettings.KeyInput, (float)(Latency.inputOffset * 1000));
            PlayerPrefs.SetInt(LatencySettings.KeyBrincante, Latency.brincante ? 1 : 0);
        }
    }
}
