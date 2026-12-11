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
        public bool oneButton = true;      // V3: Espaco/qualquer botao e contextual (GM.ONE)
        public bool auto;                  // piloto automatico (teste)

        public GamePhase Mode => getMode();
        public bool Playing { get { var m = Mode; return m == GamePhase.Run || m == GamePhase.Focus || m == GamePhase.Fight || m == GamePhase.Cine; } }
        /// <summary>V4 (REV_GAMEPLAY C1): escada de assistencia do cp atual, 0..3 (2 falhas, 3, 5). Ligado pelo GameDirector.</summary>
        public Func<int> assistLevel = () => 0;
        public int Assist => assistLevel();
        static readonly double[] AssistKs = { 1, 1.5, 2, 2 };
        public double AssistK => AssistKs[Mathf.Clamp(Assist, 0, 3)];
        double WinK => (cond.Latency.brincante ? 2 : 1) * AssistK;
        public JudgeWindows Win => WinK == 1 ? JudgeWindows.Default : JudgeWindows.Default.Scaled(WinK);
        public JudgeWindows WinFocus => WinK == 1 ? JudgeWindows.Focus : JudgeWindows.Focus.Scaled(WinK);
        public double Heard => cond.DspHeard;
        public double SbNow => cond.Sb;

        // ------------------------------------------------------------ pontuacao e folego
        /// <summary>Soma pontos (x2 no FEVER, so o que e positivo).</summary>
        public void AddScore(int v) { st.score += st.fever && v > 0 ? v * 2 : v; PublishScore(); }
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
