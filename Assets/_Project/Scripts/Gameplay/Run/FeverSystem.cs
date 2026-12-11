using LevantaBoi.Core;
using UnityEngine;

namespace LevantaBoi.Gameplay
{
    /// <summary>
    /// FEVER "BAQUE VIRADO!" (porte de js/game/fever.js, V4 REV_GAMEPLAY C4). 16 acertos seguidos (fitas, contras, pulos,
    /// respostas da roda, focos), ou 8 se todos forem ESPELHO, ligam o estado: placar x2 (GameContext.AddScore) e as
    /// camadas de FEVER no proximo tempo 1. O 1o erro dentro do FEVER so avisa (o gongue falha 1 tempo); o 2o, em ate
    /// 8 batidas (16 na roda), desliga (as camadas descem 1 por compasso). Cada roda comeca sem FEVER. Dano, falha e reinicio desligam na hora.
    /// </summary>
    public sealed class FeverSystem
    {
        public const int HitsToFever = 16, PerfectsToFever = 8, ArenaHitsToFever = 8;
        public const double WarnBeats = 8, ArenaWarnBeats = 16;

        readonly GameContext g;
        public bool On { get; private set; }
        public int Streak { get; private set; }
        public bool AllPerfect { get; private set; } = true;
        public double WarnSb { get; private set; } = double.NaN;
        public double OnSb { get; private set; } = double.NaN;

        public FeverSystem(GameContext ctx)
        {
            g = ctx;
            var e = g.events;
            e.RunCollect += n => Hit(n.j == Judgement.Miss ? Judgement.Bom : n.j);
            e.RunGolpe += a => { if (a.ok && !string.IsNullOrEmpty(a.target)) Hit(Judgement.Espelho); };   // contra no cesto
            e.RunJump += a => { if (a.ok && a.target != "vazio") Hit(Judgement.Bom); };   // pulo no vazio e aviso de erro nao contam
            e.FightJudge += j => { if (j.j == Judgement.Miss || j.wrong) Miss("briga"); else Hit(j.j); };
            e.FocusJudge += j => { if (j.j == Judgement.Miss) Miss("foco"); else Hit(j.j); };
            g.feverHit = Hit;   // floreio/ENTRADA no tempo nas rodas (V4 C3)
            e.RunMiss += _ => Miss("fita");
            e.RunHit += _ => Off("dano");
            e.CpFail += _ => Off("falha");
            // V4 (lider): cada roda reconquista o FEVER. Na 1a frase de cada roda (largo do Boi, Roda A/B/C) ele acaba
            // com motivo "roda": so o fade das camadas (sem som de erro).
            e.Fight += f => { if (f.kind == "stage" && f.stage == "entrada" && f.index == 0) { Off("roda"); arena = true; } };
        }

        bool Counting { get { var m = g.Mode; return m == GamePhase.Run || m == GamePhase.Focus || m == GamePhase.Fight; } }
        /// <summary>V4 (decisao do lider, opcao b + C3): na roda bastam 8 acertos; na rua continuam 16.</summary>
        public int Need { get { var m = g.Mode; if (m == GamePhase.Fight) arena = true; else if (m != GamePhase.Focus) arena = false; return arena || g.Facil ? ArenaHitsToFever : HitsToFever; } }   // FACIL: 8 tambem na rua (lider)
        bool arena;   // foco dentro da roda herda o limiar da roda
        double NextT => g.cond.NextGridDsp(4);

        public void Hit(Judgement j)
        {
            if (!Counting) return;
            Streak++; if (j != Judgement.Espelho) AllPerfect = false;
            if (!On && (Streak >= Need || (Streak >= PerfectsToFever && AllPerfect)))
            {
                On = true; OnSb = g.SbNow; WarnSb = double.NaN; g.st.fever = true;
                g.events.RaiseFever(new FeverEvent { kind = "on", sb = g.SbNow, dsp = NextT });
                g.Reward("BAQUE VIRADO!", true);
                g.PublishScore();
            }
        }

        public void Miss(string reason)
        {
            if (On)
            {
                if (double.IsNaN(WarnSb) || g.SbNow - WarnSb > (Need == ArenaHitsToFever ? ArenaWarnBeats : WarnBeats))   // roda: 2 erros em 16 batidas
                {
                    WarnSb = g.SbNow;
                    g.events.RaiseFever(new FeverEvent { kind = "warn", sb = g.SbNow, dsp = NextT, reason = reason });
                    return;
                }
                Off(reason ?? "miss"); return;
            }
            Streak = 0; AllPerfect = true;
        }

        public void Off(string reason)
        {
            if (On) g.events.RaiseFever(new FeverEvent { kind = "off", sb = g.SbNow, dsp = g.cond ? NextT : 0, reason = reason });
            bool was = On;
            On = false; Streak = 0; AllPerfect = true; WarnSb = double.NaN; g.st.fever = false;
            if (was) g.PublishScore();
        }

        public void Reset() => Off("reset");
    }
}
