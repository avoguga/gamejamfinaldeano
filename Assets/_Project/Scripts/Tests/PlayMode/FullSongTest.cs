using System.Linq;
using System.Collections;
using System.Collections.Generic;
using LevantaBoi.Core;
using LevantaBoi.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LevantaBoi.Tests
{
    /// <summary>
    /// A musica inteira, secao por secao, no piloto automatico (tempo real). Cada teste comeca 2 batidas antes da secao e
    /// confere o que a secao tem de seu (foco, finisher, fitas, sem rebobinar), salvando quadros em Docs/previa/secoes.
    /// </summary>
    public class FullSongTest
    {
        sealed class Probe
        {
            public readonly List<string> focusOk = new(), focusFail = new(), finishers = new();
            public int judgedOk, misses, rewinds;
            public string why = "";
            public bool ringSeen;
            public readonly Dictionary<string, int> finale = new();
            public int palmasOk, palmasMiss;
        }

        static IEnumerator Run(double startSb, double untilSb, Probe pr, string shotPrefix, double[] shots, float maxSec)
        {
            GameDirector.BeforeStart = d =>
            {
                d.startSb = startSb; d.autoPlay = true; d.startOnPress = false;
                d.events.FocusExit += e => (e.ok ? pr.focusOk : pr.focusFail).Add(e.id);
                d.events.Fight += e => { if (e.kind == "finisher") pr.finishers.Add(e.move); };
                d.events.FightJudge += j => { if (j.j == Judgement.Miss) pr.misses++; else pr.judgedOk++; };
                d.events.CpRewind += _ => pr.rewinds++;
                d.events.Finale += e => pr.finale[e.kind] = (pr.finale.TryGetValue(e.kind, out var n) ? n : 0) + 1;
                d.events.LevantaPalma += j => { if (j.j == Judgement.Miss) pr.palmasMiss++; else pr.palmasOk++; };
                d.events.CpFail += e => pr.why += $"[{e.reason} em {e.sb:0.0}]";
            };
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;
            var dir = Object.FindFirstObjectByType<GameDirector>();
            Assert.IsNotNull(dir);
            var dirOut = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "Docs", "previa", "secoes"));
            System.IO.Directory.CreateDirectory(dirOut);
            int si = 0; float t0 = Time.realtimeSinceStartup;
            while (dir.Ctx.SbNow < untilSb && dir.Mode != GamePhase.Results && Time.realtimeSinceStartup - t0 < maxSec)
            {
                if (shots != null && si < shots.Length && dir.Ctx.SbNow >= shots[si])
                {
                    SliceCaptureTest.Save(System.IO.Path.Combine(dirOut, $"{shotPrefix}_sb{(int)System.Math.Round(shots[si] * 10):0000}.png"));
                    si++;
                }
                if (Services.Get<StageContext>()?.ringRun == true) pr.ringSeen = true;
                yield return null;
            }
            GameDirector.BeforeStart = null;
            Debug.Log($"[Secao] {shotPrefix}: sb={dir.Ctx.SbNow:0.0} modo={dir.Mode} pontos={dir.Ctx.st.score} fitas={dir.Ctx.st.tied}/24 respostas ok={pr.judgedOk} erros={pr.misses} focos ok=[{string.Join(",", pr.focusOk)}] falhos=[{string.Join(",", pr.focusFail)}] finishers=[{string.Join(",", pr.finishers)}] rebobinadas={pr.rewinds} {pr.why}");
        }

        [UnityTest, Explicit, Timeout(200000)]
        public IEnumerator Secao_RodaA_Embaixada()
        {
            var pr = new Probe();
            yield return Run(190, 258, pr, "rodaA", new[] { 196.0, 213.0, 229.0, 245.0, 252.5, 254.0 }, 160);
            var dir = Object.FindFirstObjectByType<GameDirector>();
            Assert.Contains("embaixada", pr.focusOk, "o foco EMBAIXADA nao foi acertado");
            Assert.Contains("lacoDeReis", pr.finishers, "sem o finisher LACO DE REIS");
            Assert.AreEqual(0, pr.rewinds, "piloto automatico nao deveria rebobinar " + pr.why);
            Assert.GreaterOrEqual(dir.Ctx.st.tied, 6, "3 poses + 3 do finisher deveriam amarrar fitas");
            Assert.GreaterOrEqual(dir.Ctx.SbNow, 255.5, "a Roda A nao chegou ao fim");
        }

        [UnityTest, Explicit, Timeout(200000)]
        public IEnumerator Secao_RodaB_Ciranda()
        {
            var pr = new Probe();
            yield return Run(256, 306, pr, "rodaB", new[] { 258.0, 266.0, 277.0, 285.0, 293.0, 300.5, 302.0 }, 160);
            var dir = Object.FindFirstObjectByType<GameDirector>();
            Assert.IsTrue(pr.ringSeen, "o Tonho nao correu no anel da Ciranda");
            Assert.Contains("rodopio", pr.focusOk, "o foco RODOPIO nao foi acertado");
            Assert.Contains("ciranda", pr.finishers, "sem o finisher CIRANDA");
            Assert.AreEqual(0, pr.rewinds, "piloto automatico nao deveria rebobinar " + pr.why);
            Assert.GreaterOrEqual(pr.judgedOk, 7, "INVESTIDA 3 + BALANCO 4 (a 3a frase e a frase-foco)");
            Assert.GreaterOrEqual(dir.Ctx.SbNow, 303.5, "a Roda B nao chegou ao fim");
        }

        [UnityTest, Explicit, Timeout(200000)]
        public IEnumerator Secao_RodaC_Canta()
        {
            var pr = new Probe();
            yield return Run(304, 354, pr, "rodaC", new[] { 309.0, 314.0, 325.0, 333.0, 341.0, 348.5, 350.5 }, 160);
            var dir = Object.FindFirstObjectByType<GameDirector>();
            Assert.Contains("pancada", pr.focusOk, "o foco PANCADA nao foi acertado");
            Assert.Contains("boiCaiu", pr.finishers, "o Boi nao caiu");
            Assert.IsTrue(dir.Ctx.st.boiDown);
            Assert.AreEqual(0, pr.rewinds, "piloto automatico nao deveria rebobinar " + pr.why);
            Assert.GreaterOrEqual(pr.judgedOk, 9, "TOADA 4 + CANTORIA 5 (a 3a frase e a frase-foco)");
            Assert.GreaterOrEqual(dir.Ctx.st.tied, 19);
            Assert.GreaterOrEqual(dir.Ctx.SbNow, 351.5, "a Roda C nao chegou ao fim");
        }

        static int F(Probe pr, string k) => pr.finale.TryGetValue(k, out var n) ? n : 0;

        [UnityTest, Explicit, Timeout(200000)]
        public IEnumerator Secao_Levanta()
        {
            var pr = new Probe();
            yield return Run(352, 417, pr, "levanta", new[] { 356.0, 362.0, 366.5, 372.0, 380.0, 382.3, 383.0, 386.0, 392.0, 398.0, 404.0, 412.0 }, 170);
            var dir = Object.FindFirstObjectByType<GameDirector>();
            var fin = dir.Finale;
            Debug.Log($"[Secao] levanta extra: velas={fin.Velas} palmas={fin.Palmas} (eventos ok={pr.palmasOk} miss={pr.palmasMiss}) garupa={fin.RideOk} fitas={dir.Ctx.st.tied} eventos=[{string.Join(",", pr.finale.Select(kv => kv.Key + ":" + kv.Value))}]");
            Assert.AreEqual(GamePhase.Cine, dir.Mode, "do 352 ao 416 o jogo fica no modo cine (sem falha)");
            Assert.GreaterOrEqual(fin.Velas, 3, "o vagalume do piloto deveria acender as velas do Morre");
            Assert.GreaterOrEqual(pr.palmasOk, 12, "palmas LV16-30 no tempo");
            Assert.AreEqual(1, F(pr, "levantada"), "a Levantada sai uma vez");
            Assert.IsTrue(dir.Ctx.st.boiUp);
            Assert.GreaterOrEqual(fin.RideOk, 3, "a garupa pega as 3 fitas que faltaram (21 -> 24)");
            Assert.AreEqual(24, dir.Ctx.st.tied);
            Assert.AreEqual(0, pr.rewinds, pr.why);
        }

        [UnityTest, Explicit, Timeout(200000)]
        public IEnumerator Secao_Festa()
        {
            var pr = new Probe();
            yield return Run(416, 460, pr, "festa", new[] { 420.0, 428.0, 436.0, 439.0, 441.2, 443.6, 446.0, 448.5 }, 120);
            var dir = Object.FindFirstObjectByType<GameDirector>();
            { float t1 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t1 < 1.5f) yield return null; }
            SliceCaptureTest.Save(System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "Docs", "previa", "secoes", "festa_resultado.png")));
            Debug.Log($"[Secao] festa extra: eventos=[{string.Join(",", pr.finale.Select(kv => kv.Key + ":" + kv.Value))}] pontos={dir.Ctx.st.score}");
            Assert.Contains("mesura", pr.focusOk, "o foco MESURA (cine) deveria sair ok");
            Assert.AreEqual(1, F(pr, "mesura"));
            Assert.AreEqual(GamePhase.Results, dir.Mode, "no 448 a musica termina no resultado");
            Assert.IsNotNull(GameObject.Find("Estandarte_Resultado"), "o Estandarte fincado no resultado");
            Assert.AreEqual(0, pr.rewinds, pr.why);
        }

        [UnityTest, Explicit, Timeout(200000)]
        public IEnumerator Secao_BoiLargo()
        {
            var pr = new Probe();
            yield return Run(94, 131, pr, "boi", new[] { 97.5, 101.0, 103.5, 106.0, 112.0, 117.0, 121.0, 125.0, 128.0, 130.0 }, 80);
            var dir = Object.FindFirstObjectByType<GameDirector>();
            Assert.Contains("povo", pr.focusOk, "o foco ABRE ALAS (96)");
            Assert.GreaterOrEqual(pr.judgedOk, 2, "a frase O BOI CHAMA (108): duas chifradas respondidas");
            Assert.AreEqual(GamePhase.Run, dir.Mode, "depois do largo volta a correr");
            Assert.AreEqual(0, pr.rewinds, pr.why);
        }

        [UnityTest, Explicit, Timeout(200000)]
        public IEnumerator Secao_Ladeira()
        {
            var pr = new Probe();
            yield return Run(126, 197, pr, "ladeira", new[] { 132.0, 140.0, 150.0, 158.5, 159.5, 160.5, 168.0, 176.0, 183.0, 185.5, 188.0, 190.5, 193.0 }, 120);
            var dir = Object.FindFirstObjectByType<GameDirector>();
            Assert.Contains("salto", pr.focusOk, "o foco O SALTO (184)");
            Assert.AreEqual(GamePhase.Fight, dir.Mode, "a corrida chega na roda sem pulo");
            Assert.AreEqual(0, pr.rewinds, pr.why);
        }

        /// <summary>A musica inteira no piloto: do apito ao resultado (448), sem rebobinar.</summary>
        [UnityTest, Explicit, Timeout(470000)]
        public IEnumerator MusicaInteira_DoApitoAoResultado()
        {
            var pr = new Probe();
            yield return Run(0, 460, pr, "inteira", new[] { 20.0, 60.0, 98.0, 110.0, 140.0, 159.5, 186.0, 200.0, 240.0, 270.0, 320.0, 345.0, 360.0, 383.0, 400.0, 441.0, 448.5 }, 400);
            var dir = Object.FindFirstObjectByType<GameDirector>();
            Debug.Log($"[Secao] inteira extra: velas={dir.Finale.Velas} garupa={dir.Finale.RideOk} eventos=[{string.Join(",", pr.finale.Select(kv => kv.Key + ":" + kv.Value))}] corrente max={dir.Ctx.st.maxChain}");
            Assert.AreEqual(GamePhase.Results, dir.Mode, "a musica inteira termina no resultado");
            foreach (var f in new[] { "povo", "salto", "embaixada", "rodopio", "pancada", "mesura" }) Assert.Contains(f, pr.focusOk, "foco " + f);
            Assert.AreEqual(0, pr.rewinds, pr.why);
            Assert.AreEqual(24, dir.Ctx.st.tied, "todas as fitas do Boi");
        }
    }
}
