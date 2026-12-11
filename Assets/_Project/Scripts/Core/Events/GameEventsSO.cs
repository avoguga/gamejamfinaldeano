using System;
using UnityEngine;

namespace LevantaBoi.Core
{
    /// <summary>
    /// O barramento do jogo (o EV do protoF, com tipos). Um asset so (SO_Eventos_Jogo) agrupa os canais, para nao
    /// espalhar 30 assets. Emissores: Gameplay, Fight. Ouvintes: Rhythm (som), Camera, UI, VFX.
    /// Ver ARQUITETURA.md §3.2 para a tabela evento -> quem emite -> quem escuta.
    /// </summary>
    [CreateAssetMenu(menuName = "LevantaBoi/Eventos/Barramento do Jogo", fileName = "SO_Eventos_Jogo")]
    public sealed class GameEventsSO : ScriptableObject
    {
        // corrida
        public event Action<NoteEvent> RunCollect;
        public event Action<NoteEvent> RunMiss;
        public event Action<NoteEvent> RunLineFull;
        public event Action<HitEvent> RunHit;
        public event Action<ActionEvent> RunJump;
        public event Action<ActionEvent> RunGolpe;
        public event Action<ObstacleWarnEvent> RunObstacleWarn;
        public event Action<ActionEvent> RunGraze;
        /// <summary>Rodada 5: momento de tensao (start/move/ok/miss/end).</summary>
        public event Action<TensionEvent> Tension;
        public void RaiseTension(TensionEvent e) => Tension?.Invoke(e);
        // foco
        public event Action<FocusEvent> FocusAnticipa;
        public event Action<FocusEvent> FocusEnter;
        public event Action<PromptEvent> FocusPrompt;
        public event Action<JudgeEvent> FocusJudge;
        public event Action<FocusEvent> FocusExit;
        // checkpoint
        public event Action<CheckpointEvent> CpReached;
        public event Action<CheckpointEvent> CpFail;
        public event Action<CheckpointEvent> CpRewind;
        public event Action<CheckpointEvent> CpCountIn;
        public event Action<CheckpointEvent> CpResume;
        /// <summary>O mestre deixa passar (carried = o povo carregou, 5 falhas).</summary>
        public event Action<CheckpointEvent> CpSkip;
        public event Action<FeverEvent> Fever;
        public event Action<GradeEvent> ClipGrade;
        // clipes e briga
        public event Action<ClipEvent> ClipEnter;
        public event Action<FightEvent> Fight;
        public event Action<JudgeEvent> FightJudge;
        // estado
        public event Action<ScoreEvent> ScoreChanged;
        public event Action<string> Caption;
        /// <summary>Palavra que salta na tela (OURO!, LINHA!, ESPELHO!...) presa a um ponto do mundo e com cor.</summary>
        public event Action<string, Vector3, Color> Pop;
        /// <summary>Carta de titulo (clipe ou trecho): texto e duracao em segundos.</summary>
        public event Action<string, float> TitleCard;
        /// <summary>Tela preta/clara: alvo 0..1 e duracao (s).</summary>
        public event Action<float, float> Fade;
        /// <summary>Flash chapado de corte de camera (s).</summary>
        public event Action<float> CutFlash;
        public event Action<string> Results;
        /// <summary>Palma do Levanta (LV15-32): JudgeEvent com dsp no grid (AUDIO: LevantaClap.Palma). j = Miss quando fora do tempo.</summary>
        public event Action<JudgeEvent> LevantaPalma;
        /// <summary>Recompensa (texto dourado ao lado do tronco do Tonho; recompensa != instrucao). Dispara em GameContext.Reward.</summary>
        public event Action<string> Reward;
        public void RaiseReward(string text) => Reward?.Invoke(text);
        /// <summary>PLAYTEST_1: aperto TARDE logo depois de um erro de foco/briga ja emitido (err > 0, mesmo source/index do erro). So dica visual; nao conta.</summary>
        public event Action<JudgeEvent> LateHint;
        public void RaiseLateHint(JudgeEvent e) => LateHint?.Invoke(e);
        /// <summary>Finale (Morre / Levantada / garupa / festa): kind = vela | levantada | rideCollect | rideMiss | mesura, sb, dsp.</summary>
        public event Action<FightEvent> Finale;
        public void RaiseLevantaPalma(JudgeEvent e) => LevantaPalma?.Invoke(e);
        public void RaiseFinale(FightEvent e) => Finale?.Invoke(e);

        public void RaiseRunCollect(NoteEvent e) => RunCollect?.Invoke(e);
        public void RaiseRunMiss(NoteEvent e) => RunMiss?.Invoke(e);
        public void RaiseRunLineFull(NoteEvent e) => RunLineFull?.Invoke(e);
        public void RaiseRunHit(HitEvent e) => RunHit?.Invoke(e);
        public void RaiseRunJump(ActionEvent e) => RunJump?.Invoke(e);
        public void RaiseRunGolpe(ActionEvent e) => RunGolpe?.Invoke(e);
        public void RaiseRunObstacleWarn(ObstacleWarnEvent e) => RunObstacleWarn?.Invoke(e);
        public void RaiseRunGraze(ActionEvent e) => RunGraze?.Invoke(e);
        public void RaiseFocusAnticipa(FocusEvent e) => FocusAnticipa?.Invoke(e);
        public void RaiseFocusEnter(FocusEvent e) => FocusEnter?.Invoke(e);
        public void RaiseFocusPrompt(PromptEvent e) => FocusPrompt?.Invoke(e);
        public void RaiseFocusJudge(JudgeEvent e) => FocusJudge?.Invoke(e);
        public void RaiseFocusExit(FocusEvent e) => FocusExit?.Invoke(e);
        public void RaiseCpReached(CheckpointEvent e) => CpReached?.Invoke(e);
        public void RaiseCpFail(CheckpointEvent e) => CpFail?.Invoke(e);
        public void RaiseCpRewind(CheckpointEvent e) => CpRewind?.Invoke(e);
        public void RaiseCpCountIn(CheckpointEvent e) => CpCountIn?.Invoke(e);
        public void RaiseCpResume(CheckpointEvent e) => CpResume?.Invoke(e);
        public void RaiseCpSkip(CheckpointEvent e) => CpSkip?.Invoke(e);
        public void RaiseFever(FeverEvent e) => Fever?.Invoke(e);
        public void RaiseClipGrade(GradeEvent e) => ClipGrade?.Invoke(e);
        public event Action<ScoreGainEvent> ScoreGain;
        public void RaiseScoreGain(ScoreGainEvent e) => ScoreGain?.Invoke(e);
        public void RaiseClipEnter(ClipEvent e) => ClipEnter?.Invoke(e);
        public void RaiseFight(FightEvent e) => Fight?.Invoke(e);
        public void RaiseFightJudge(JudgeEvent e) => FightJudge?.Invoke(e);
        public void RaiseScore(ScoreEvent e) => ScoreChanged?.Invoke(e);
        public void RaiseCaption(string s) => Caption?.Invoke(s);
        public void RaisePop(string text, Vector3 pos, Color col) => Pop?.Invoke(text, pos, col);
        public void RaiseTitleCard(string text, float sec) => TitleCard?.Invoke(text, sec);
        public void RaiseFade(float target, float sec) => Fade?.Invoke(target, sec);
        public void RaiseCutFlash(float sec) => CutFlash?.Invoke(sec);
        public void RaiseResults(string text) => Results?.Invoke(text);

        /// <summary>Solta todos os ouvintes (troca de cena / fim de partida). Em play mode o asset sobrevive.</summary>
        public void ClearAll()
        {
            RunCollect = RunMiss = RunLineFull = null; RunHit = null; RunJump = RunGolpe = RunGraze = null; RunObstacleWarn = null; Tension = null;
            FocusAnticipa = FocusEnter = FocusExit = null; FocusPrompt = null; FocusJudge = null;
            CpReached = CpFail = CpRewind = CpCountIn = CpResume = CpSkip = null; Fever = null; ClipGrade = null; ClipEnter = null; Fight = null; FightJudge = null;
            ScoreChanged = null; Caption = null; Pop = null; TitleCard = null; Fade = null; CutFlash = null; Results = null; LevantaPalma = null; Finale = null; Reward = null; LateHint = null; ScoreGain = null;
        }

        void OnDisable() => ClearAll();
    }
}
