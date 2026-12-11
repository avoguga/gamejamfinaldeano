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
    }
}
