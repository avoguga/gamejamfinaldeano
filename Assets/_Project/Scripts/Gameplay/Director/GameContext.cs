using System;
using System.Collections.Generic;
using LevantaBoi.Core;
using LevantaBoi.Rhythm;
using UnityEngine;

namespace LevantaBoi.Gameplay
{
    public enum GamePhase { Title, Run, Focus, Fight, Rewind, CountIn, Transition, Results, Cine }

    /// <summary>Uma modalidade de jogo plugavel (a briga mora em outro assembly e se registra como IFightMode).</summary>
    public interface IFightMode
    {
        bool InFight(double sb);
        void Build(GameContext ctx);
        void Lookahead(double sb, double dsp);
        void Tick(float dt, double sb);
        bool Press(string act, double heard);
        void ResetFrom(double sb);
        /// <summary>Checkpoints da briga (inicio da frase, CHAMA e, na frase-foco, 2 batidas antes do foco).</summary>
        IEnumerable<CpDef> Cps();
        /// <summary>Frases-foco: (id do foco no tl.focus, inicio da frase P). O foco entra em P+12, prompts em P+o.</summary>
        IEnumerable<(string id, double P)> FocusPhrases();
        /// <summary>Sucesso de foco da briga (finishers: lacoDeReis, ciranda, boiCaiu). true se tratou.</summary>
        bool OnFocusSuccess(string what, double sb);
        /// <summary>Fim da ultima frase de briga (sb).</summary>
        double EndSb { get; }
        /// <summary>Centro e eixo do largo do Boi (frase-teaser 108).</summary>
        (Vector3 c, Vector3 axis) BoiLargo { get; }
    }

    /// <summary>Animacao dos personagens: o gameplay so pede passos (porte de GM.setMove/danceMove).</summary>
    public interface IActorAnimator
    {
        void SetMove(string move, double hitSb, float lenBeats = 1, int alt = 0);
        void SetPose(Vector3 pos, Vector3 fwd, float lean, float jumpY, float bank);
        /// <summary>Danca de repouso (quando nenhum passo esta tocando): pisada, run, bambole, caido...</summary>
        string DanceIdle { get; set; }
    }

    /// <summary>
    /// O que todo sistema de jogo enxerga (o "GM" do protoF, sem global): relogio, som, estado, chart, pista e eventos.
    /// Criado pelo GameDirector.
    /// </summary>
    public sealed class GameContext
    {
        public SongConductor cond;
        public AudioScheduler sched;
        public GameEventsSO events;
        public StageContext stage;
        public GameState st = new();
        public RunChart chart;
        public TrackSampler track;
        public TrackBeatMap beatMap;
        public ChartDataSO tl;
        public SongDataSO song;
        public ClipSetSO clips;
        public Melody melody;
        public NoteBankSO notes;
        public SfxBankSO sfx;
        public PlayerInputReader input;
        public IActorAnimator tonho, boi;
        public Func<GamePhase> getMode;
        public Action<GamePhase> setMode;
        public Action<string> fail;
        /// <summary>Rodada 4 (sem folego): erro CRITICO (bateu no obstaculo, golpe do Boi) = rebobinar curto. (motivo, sb do item, chave do item).</summary>
        public Action<string, double, string> critical;
        public bool oneButton = true;      // V3: Espaco/qualquer botao e contextual (GM.ONE)
        public bool auto;                  // piloto automatico (teste)
        /// <summary>Bot "humano" (REV_GAMEPLAY_UNITY): com o piloto, erra esta fracao das notas (decisao fixa por item ate o proximo rebobinar)
        /// e aperta com erro gaussiano de autoSd segundos. 0 = piloto perfeito.</summary>
        public float autoMiss; public double autoSd; public int autoSeed = 7;
        System.Random botRng; readonly Dictionary<object, bool> botSkip = new();
        /// <summary>Teste (TensionCaptureTest): decide sozinho quais itens o piloto erra (null = a regra do autoMiss).</summary>
        public Func<object, bool> botSkipOverride;
        public bool BotSkip(object key)
        {
            if (auto && botSkipOverride != null && key != null) return botSkipOverride(key);
            if (!auto || autoMiss <= 0 || key == null) return false;
            botRng ??= new System.Random(autoSeed);
            if (!botSkip.TryGetValue(key, out var v)) { v = botRng.NextDouble() < autoMiss; botSkip[key] = v; }
            return v;
        }
        public double BotErr()
        {
            if (!auto || autoSd <= 0) return 0;
            botRng ??= new System.Random(autoSeed);
            double u1 = 1 - botRng.NextDouble(), u2 = botRng.NextDouble();
            return autoSd * Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
        }
        readonly HashSet<object> botDone = new();
        /// <summary>true so na 1a vez por item (o piloto aperta uma vez so, mesmo errando a janela).</summary>
        public bool BotOnce(object key) => botDone.Add(key);
        public void BotForget() { botSkip.Clear(); botDone.Clear(); }

        public GamePhase Mode => getMode();
        public bool Playing { get { var m = Mode; return m == GamePhase.Run || m == GamePhase.Focus || m == GamePhase.Fight || m == GamePhase.Cine; } }
        /// <summary>V4 (REV_GAMEPLAY C1): escada de assistencia do cp atual, 0..3 (2 falhas, 3, 5). Ligado pelo GameDirector.</summary>
        public Func<int> assistLevel = () => 0;
        public int Assist => assistLevel();
        static readonly double[] AssistKs = { 1, 1.5, 2, 2 };
        public double AssistK => AssistKs[Mathf.Clamp(Assist, 0, 3)];
        double WinK => (Facil ? 2 : 1) * AssistK;
        /// <summary>DIFICULDADE FACIL = MODO BRINCANTE (cond.Latency.brincante), a unica chave. GameOptions.Facil e o espelho para a UI.</summary>
        public bool Facil => cond.Latency.brincante;
        /// <summary>PLAYTEST_1 P3/P4: quantas batidas antes do toque a marca da tecla aparece (corrida e foco). FACIL: 3.</summary>
        public double CueLead => Facil ? 3 : 2;
        /// <summary>Rodada 5: batidas de contagem de um momento de tensao (a tecla 3D, as tarjas e a camera lenta). FACIL: 5.</summary>
        public double TensionLead => Facil ? 5 : 4;
        /// <summary>Rodada 5: chaves (Obstacle.id) dos momentos de tensao; a falha neles custa CheckpointSystem.MultaTensao e volta a contagem inteira.</summary>
        public readonly HashSet<string> tensionKeys = new();
        /// <summary>PLAYTEST_1 P7: FACIL afina a 1a frase (16 batidas) de cada secao (clipe).</summary>
        public bool FacilThin(double b) { if (!Facil || clips == null) return false; var c = clips.At(b); return c != null && b >= c.b0 && b < c.b0 + 16; }
        public JudgeWindows Win => WinK == 1 ? JudgeWindows.Default : JudgeWindows.Default.Scaled(WinK);
        public JudgeWindows WinFocus => WinK == 1 ? JudgeWindows.Focus : JudgeWindows.Focus.Scaled(WinK);
        public double Heard => cond.DspHeard;
        public double SbNow => cond.Sb;

        // ------------------------------------------------------------ pontuacao e folego
        /// <summary>Soma pontos (x2 no FEVER, so o que e positivo).</summary>
        /// <summary>
        /// Pontos (pedido do usuario, estilo Sayonara): ganho = base x corrente (GameState.MultOf: 1..4) x FEVER (2). Publica o placar e
        /// o ScoreGain com a posicao (o HUD faz o "+N" ali). Sem posicao: acima do jogador.
        /// </summary>
        public void AddScore(int v, Vector3? at = null, string why = null)
        {
            int k = v > 0 ? Math.Max(1, st.mult) * (st.fever ? 2 : 1) : 1, gain = v * k;
            st.score += gain; PublishScore();
            if (gain > 0) events.RaiseScoreGain(new ScoreGainEvent { pts = gain, basePts = v, mult = k, total = st.score, pos = at ?? stage.playerPos + Vector3.up * 2f, hasPos = at.HasValue, why = why, clipId = clips ? clips.At(SbNow)?.id : null, sb = SbNow });
        }
        public void PublishScore() => events.RaiseScore(new ScoreEvent { score = st.score, chain = st.chain, mult = st.mult, folego = st.folego, fever = st.fever, tied = st.tied });

        /// <summary>Tira folego; devolve true se acabou (o chamador chama fail).</summary>
        public bool Hurt(int n, string why)
        {
            st.folego = Math.Max(0, st.folego - n);
            PublishScore();
            return st.folego <= 0;
        }

        public void Heal(int n) { st.folego = Math.Min(st.folegoMax, st.folego + n); PublishScore(); }

        // ------------------------------------------------------------ som do jogador (sempre no grid)
        /// <summary>A mao toca a melodia: nota da toada em sb (ou enchimento), agendada em dsp.</summary>
        public int PlayNote(double sb, double dsp, float vel, int midi = -1, bool filler = false)
        {
            int m = midi >= 0 ? midi : melody.PitchAt(sb, filler).m;
            var (clip, pitch) = notes.Get(m);
            sched.PlayAt(clip, dsp, vel * notes.volume, pitch, AudioScheduler.Bus.Hand);
            if (!filler) cond.DuckOnHand(dsp);   // V4: a guia abaixa quando a mao toca (song.json duckOnHand)
            return m;
        }

        public void Sfx(string id, double dsp, float vol = 1, float pitch = 1)
        {
            var (clip, gain) = sfx.Get(id);
            sched.PlayAt(clip, dsp, vol * gain, pitch);
        }

        public double DspNowSafe => AudioSettings.dspTime + 0.01;

        public (double sb, double err) Quantize(double heard) => cond.Quantize(heard);
        public (double dsp, bool grid) SchedAt(double sb) => cond.SchedAt(sb);
        public double HeardOf(double sb) => cond.HeardOfSb(sb);
        public double SbOfHeard(double heard) => cond.SbOfHeard(heard);
        public double Spb(double sb) => cond.SpbAt(sb);
        public void Caption(string text) => events.RaiseCaption(text);
        public void Pop(string text, Vector3 pos, string hex = "#FFFFFF") => events.RaisePop(text, pos, LBMath.Hex(hex));

        // ------------------------------------------------------------ recompensa != instrucao (porte do protoF V4, REV_GAMEPLAY_UNITY)
        /// <summary>V4 C3: acertos fora do barramento (floreio/ENTRADA da roda) que contam pra corrente do FEVER. FeverSystem liga.</summary>
        public Action<Judgement> feverHit;
        double lastRewardSb = double.NegativeInfinity;
        public int pStreak;   // perfeitos seguidos nos julgamentos (pulo/golpe, foco, briga)
        /// <summary>Marco (LINHA a cada 8 fitas, ESPELHO na 4a perfeita seguida, BAQUE VIRADO, floreio/figura): no maximo 1 a cada 2 batidas.</summary>
        public bool Reward(string text, bool force = false)
        {
            double sb = SbNow;
            if (!force && sb - lastRewardSb < 2 && sb >= lastRewardSb) return false;
            lastRewardSb = sb; events.RaiseReward(text); return true;
        }
        /// <summary>Julgamento de acerto: ESPELHO! so vira grito na 4a perfeita seguida (e a cada 4); BOM/RASPOU/XI seguem pequenos.</summary>
        public void JudgePop(Judgement j, Vector3 pos, string hex)
        {
            pStreak = j == Judgement.Espelho ? pStreak + 1 : 0;
            if (j == Judgement.Espelho) { if (pStreak >= 4 && pStreak % 4 == 0) Reward("ESPELHO!"); return; }
            Pop(JudgementText.Name(j), pos, hex);
        }

        // ------------------------------------------------------------ A.at do protoF: efeito visual quando o som SOA
        readonly System.Collections.Generic.List<(double dsp, Action a)> timed = new();
        public void At(double dsp, Action a) => timed.Add((dsp + cond.OutputLatency, a));
        public void PumpTimed()
        {
            double now = cond.DspNow;
            for (int i = 0; i < timed.Count; i++)
                if (timed[i].dsp <= now) { var a = timed[i].a; timed.RemoveAt(i--); try { a(); } catch (Exception e) { Debug.LogException(e); } }
        }
        public void ClearTimed() => timed.Clear();
        /// <summary>Pausa em que o dsp andou d: os eventos marcados depois do instante da pausa andam d junto.</summary>
        public void ShiftTimed(double fromDsp, double d) { for (int i = 0; i < timed.Count; i++) if (timed[i].dsp > fromDsp) timed[i] = (timed[i].dsp + d, timed[i].a); }
    }
}
