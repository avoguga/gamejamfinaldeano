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
        double pendingSeekDsp = -1;
        bool onA = true;

        void Awake()
        {
            Services.Register(this);
            Latency.audioOffset = PlayerPrefs.GetFloat(LatencySettings.KeyAudio, 0) / 1000.0;
            Latency.inputOffset = PlayerPrefs.GetFloat(LatencySettings.KeyInput, 0) / 1000.0;
            Latency.brincante = PlayerPrefs.GetInt(LatencySettings.KeyBrincante, 0) == 1;
            GameOptions.Facil = Latency.brincante;   // DIFICULDADE FACIL = BRINCANTE (espelho para o HUD)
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
            deckStem = new StemDef[n]; gain = new float[n]; gainTarget = new float[n]; InitLayers(n);
            foreach (var st in song.stems)
            {
                if (!st.clip) continue;
                var grp = GroupFor(st.mixerGroup);
                deckA[i] = MakeSource("Stem_A_" + st.id, st.clip, grp);
                deckB[i] = MakeSource("Stem_B_" + st.id, st.clip, grp);
                deckStem[i] = st; gain[i] = gainTarget[i] = st.IsLayer ? 0 : StemBase; layerLevel[i] = LevelOf(st);
                deckA[i].volume = deckB[i].volume = gain[i];
                i++;
            }
        }

        AudioMixerGroup GroupFor(string name)
        {
            if (string.IsNullOrEmpty(name) || !stemsGroup || !stemsGroup.audioMixer) return stemsGroup;
            var g = stemsGroup.audioMixer.FindMatchingGroups(name);
            foreach (var x in g) if (x.name == name) return x;
            return stemsGroup;
        }

        AudioSource MakeSource(string name, AudioClip clip, AudioMixerGroup grp)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = clip; s.playOnAwake = false; s.loop = false; s.spatialBlend = 0; s.outputAudioMixerGroup = grp;
            return s;
        }

        // ------------------------------------------------------------ camadas (corrente / fever)
        // Nivel: 0 base, 1 agbe (corrente 8), 2 gongue (16), 3 sanfona 8va (32), 4 FEVER (baque virado + coro).
        // Sobe no proximo inicio de compasso; desce 1 nivel por compasso (nunca corta seco). Contrato AUDIO V4.
        StemDef[] deckStem = Array.Empty<StemDef>();
        float[] gain = Array.Empty<float>(), gainTarget = Array.Empty<float>();
        int[] layerLevel = Array.Empty<int>();
        double[] muteFrom = Array.Empty<double>(), muteTo = Array.Empty<double>(), duckTo = Array.Empty<double>();
        /// <summary>Segundos para uma camada entrar/sair (rampa linear de volume).</summary>
        public float layerFade = 0.12f;
        /// <summary>Todos os stems tocam 2 dB abaixo para as alfaias poderem subir +2 dB no FEVER (o limitador repoe com makeup +9).</summary>
        public const float StemBase = 0.7943f;
        /// <summary>Quanto o stem com duckOnHand (guia) abaixa enquanto a mao toca.</summary>
        public float handDuck = 0.35f, handDuckSec = 0.28f;

        public int LayerLevel { get; private set; }
        int wantLevel; long lastBar = long.MinValue;

        /// <summary>Quantos stems tem clip (tocando nos decks).</summary>
        public int StemCount => deckStem.Length;
        public float StemGain(string id) { for (int i = 0; i < deckStem.Length; i++) if (deckStem[i].id == id) return gain[i]; return -1; }

        static int LevelOf(StemDef st) => st.fever ? 4 : st.chainMin >= 32 ? 3 : st.chainMin >= 16 ? 2 : st.chainMin > 0 ? 1 : 0;
        public static int LevelFor(int chain, bool fever) => fever ? 4 : chain >= 32 ? 3 : chain >= 16 ? 2 : chain >= 8 ? 1 : 0;

        /// <summary>O jogo diz a corrente e o FEVER a cada quadro; o maestro move as camadas nos compassos.</summary>
        public void SetLayers(int chain, bool fever) => wantLevel = LevelFor(chain, fever);

        /// <summary>fever:warn: o gongue falha 1 tempo a partir de dsp.</summary>
        public void MuteStemBeat(string id, double dsp) { for (int i = 0; i < deckStem.Length; i++) if (deckStem[i].id == id) { muteFrom[i] = dsp; muteTo[i] = dsp + SpbAt(Timeline.SbAt(dsp)); } }

        /// <summary>A mao tocou em dsp: o stem com duckOnHand (guia) abaixa por um instante.</summary>
        public void DuckOnHand(double dsp) { for (int i = 0; i < deckStem.Length; i++) if (deckStem[i].duckOnHand) duckTo[i] = Math.Max(duckTo[i], dsp + handDuckSec); }

        void InitLayers(int n) { layerLevel = new int[n]; muteFrom = new double[n]; muteTo = new double[n]; duckTo = new double[n]; for (int i = 0; i < n; i++) { muteFrom[i] = muteTo[i] = duckTo[i] = -1; } }

        void StepLayers()
        {
            if (!Playing || song == null) { LayerLevel = wantLevel; return; }
            long bar = (long)Math.Floor(Sb / Math.Max(1, song.beatsPerBar));
            if (bar != lastBar)
            {
                bool jump = lastBar == long.MinValue || bar < lastBar || bar > lastBar + 1;   // seek/rebobinar: assume o nivel na hora
                lastBar = bar;
                if (jump) LayerLevel = wantLevel;
                else if (wantLevel > LayerLevel) LayerLevel = wantLevel;
                else if (wantLevel < LayerLevel) LayerLevel--;
            }
        }

        void RampLayers(float dt)
        {
            StepLayers();
            var sec = song ? song.SectionAt(Sb) : null;
            double now = DspNow;   // dsp agendado (o mesmo relogio do PlayScheduled)
            for (int i = 0; i < gain.Length; i++)
            {
                var st = deckStem[i];
                float t = 1, speed = layerFade;
                if (st.IsLayer)
                {
                    bool inSec = st.chainSections.Count == 0 || (sec != null && st.chainSections.Contains(sec.id));
                    t = st.fever ? (inSec && LayerLevel >= 4 ? 1 : 0) : (!inSec || LayerLevel >= layerLevel[i] ? 1 : 0);
                }
                if (st.id == "alfaias" && LayerLevel >= 4) t *= 1.2589f;   // +2 dB no FEVER
                if (now >= muteFrom[i] && now < muteTo[i]) { t = 0; speed = 0.02f; }
                if (now < duckTo[i]) { t *= handDuck; speed = 0.03f; }
                t = Mathf.Min(1f, t * StemBase);
                gainTarget[i] = t;
                if (gain[i] == t) continue;
                gain[i] = Mathf.MoveTowards(gain[i], t, speed > 0 ? dt / speed : 1);
                if (deckA[i]) deckA[i].volume = gain[i];
                if (deckB[i]) deckB[i].volume = gain[i];
            }
        }

        double RecomputeLatency()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            double web = WebAudioBridge.OutputLatency();   // baseLatency + outputLatency do AudioContext
            if (web >= 0) return web;
#endif
            AudioSettings.GetDSPBufferSize(out int len, out _);
            int rate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
            return len * outputBuffers / rate;
        }

        // ------------------------------------------------------------ controle
        /// <summary>Comeca a tocar com sb = sbStart daqui a startDelay. Devolve o dsp de inicio.</summary>
        public double Play(double sbStart)
        {
            if (Tempo == null) Bind(song);
            pendingSeekDsp = -1;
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
            if (pendingSeekDsp > AudioSettings.dspTime + 0.02 && dspAt <= pendingSeekDsp + 1e-6)
            {
                // ainda nao soou o seek anterior: troca o destino do deck que vai entrar (sem cortar o que esta tocando)
                var pend = onA ? deckA : deckB; var old = onA ? deckB : deckA;
                if (dspAt < pendingSeekDsp) foreach (var s in old) if (s) s.SetScheduledEndTime(dspAt);
                ScheduleDeck(pend, dspAt, sbTarget);
                pendingSeekDsp = dspAt;
                Timeline.AddAnchor(dspAt, sbTarget);
                Seeked?.Invoke(sbTarget);
                return;
            }
            pendingSeekDsp = dspAt;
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

        /// <summary>
        /// Pausa de verdade (o ctx.suspend do protoF): AudioListener.pause segura as fontes e o relogio suavizado para junto
        /// (sem isso o DspClock extrapolaria pelo tempo real e o sb correria na pausa). As vezes o dspTime para com a pausa
        /// (PauseProbeTest), as vezes nao (visto na suite): se andou d segundos, a linha do tempo, o seek pendente e as
        /// janelas de mute/duck andam d junto e quem ouve Resumed reagenda o que ainda nao tinha soado.
        /// </summary>
        public void Pause(bool on)
        {
            if (on == Paused) return;
            if (on) { pauseDsp = AudioSettings.dspTime; pauseSb = Sb; pauseSeekDsp = pendingSeekDsp; AudioListener.pause = true; Paused = true; if (LogPause) Debug.Log($"[PausaDbg] pausa dsp={pauseDsp:0.000} dspNow={DspNow:0.000} sb={Sb:0.000}"); return; }
            AudioListener.pause = false; Paused = false;
            if (LogPause) Debug.Log($"[PausaDbg] despausa dsp={AudioSettings.dspTime:0.000} (andou {AudioSettings.dspTime - pauseDsp:0.000}) dspNow={DspNow:0.000} sb={Sb:0.000}");
            // o DspClock extrapola pelo tempo real enquanto o dsp lido nao muda: no 1o quadro depois da pausa ele "andaria" a pausa
            // inteira (achado no MenuPauseTest com Repeat). Reancora no dsp cru.
            Clock.Reset();
            resumeReal = Time.realtimeSinceStartupAsDouble; resumeWatch = true;
            CheckResumeJump();
        }

        // depois da pausa o dspTime pode ja ter andado ou "pular" alguns quadros depois (o mixer acorda atrasado): vigia 1,5 s
        // e desloca tudo pelo excesso sobre o tempo real decorrido desde o despausar
        bool resumeWatch; double resumeReal;
        public static bool LogPause;
        void CheckResumeJump()
        {
            if (!resumeWatch) return;
            double real = Time.realtimeSinceStartupAsDouble - resumeReal;
            double excess = AudioSettings.dspTime - (pauseDsp + real);
            if (excess > 0.03 && Timeline != null) { if (LogPause) Debug.Log($"[PausaDbg] desloca {excess:0.000} s apos {real:0.000} s"); ShiftAll(pauseDsp, excess); pauseDsp += excess; }
            if (real > 1.5) resumeWatch = false;
        }

        void ShiftAll(double from, double d)
        {
            Timeline.Shift(d);
            for (int i = 0; i < muteFrom.Length; i++) { if (muteTo[i] > from) { muteFrom[i] += d; muteTo[i] += d; } if (duckTo[i] > from) duckTo[i] += d; }
            if (Playing && pendingSeekDsp > from)
            {   // seek agendado que nao tinha soado: o deck novo entra d depois, o velho sai junto
                pendingSeekDsp += d;
                var pend = onA ? deckA : deckB; var old = onA ? deckB : deckA;
                foreach (var s in old) if (s) s.SetScheduledEndTime(pendingSeekDsp);
                ScheduleDeck(pend, pendingSeekDsp, Timeline.Last.sb);
            }
            Clock.Reset();
            Resumed?.Invoke(from, d);
        }
        public bool Paused { get; private set; }
        double pauseDsp, pauseSb = double.NaN, pauseSeekDsp;

        /// <summary>
        /// Cinto de seguranca do despausar (P1 do playtest): nos 1,5 s depois de despausar, o sb nunca passa de pauseSb + 2 batidas
        /// (o relogio de audio do WebGL anda na pausa). Se passar e nao houver seek novo (RECOMECAR), reancora a linha do tempo em
        /// pauseSb e loga. Seek agendado depois da pausa (rebobinar/recomecar) e legitimo e fica de fora.
        /// </summary>
        void ResumeGuard()
        {
            if (!resumeWatch || double.IsNaN(pauseSb) || pendingSeekDsp != pauseSeekDsp) return;
            // o sb segue andando normalmente depois de despausar: o limite e o ponto pausado + o tempo real desde o despausar + 2 batidas
            double real = Time.realtimeSinceStartupAsDouble - resumeReal;
            double expect = Tempo.SecToSong(Tempo.SongToSec(pauseSb) + real);
            if (Sb <= expect + 2) return;
            double d = Tempo.SongToSec(Sb) - Tempo.SongToSec(expect);
            Debug.LogWarning($"[PausaGuarda] despausar pulou sb {pauseSb:0.00} -> {Sb:0.00} (esperado {expect:0.00}): reancorando ({d:0.000} s)");
            ShiftAll(pauseDsp, d); pauseDsp += d;
            Sb = Timeline.SbAt(DspHeard);
        }
        static readonly int BeatPhaseId = Shader.PropertyToID("_BeatPhase");
        /// <summary>(dsp em que pausou, quanto o dsp andou na pausa). So dispara se andou.</summary>
        public event Action<double, double> Resumed;

        // ------------------------------------------------------------ relogio
        void Update() { Tick(); RampLayers(Time.unscaledDeltaTime); }

        void Tick()
        {
            if (Timeline == null || Paused) return;
            CheckResumeJump();
            OutputLatency = RecomputeLatency();
            DspNow = Clock.Update(AudioSettings.dspTime, Time.realtimeSinceStartupAsDouble);
            DspHeard = DspNow - OutputLatency - Latency.audioOffset;
            if (!Playing) { Shader.SetGlobalFloat(BeatPhaseId, 0); return; }
            Sb = Timeline.SbAt(DspHeard);
            ResumeGuard();
            Shader.SetGlobalFloat(BeatPhaseId, (float)(Sb % 4096.0));   // ARTE: povo assado balanca no tempo (PSX_Char); sb em batidas (seminima)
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
            GameOptions.Facil = Latency.brincante;
        }
    }
}
