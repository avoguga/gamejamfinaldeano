using System.Collections;
using LevantaBoi.Core;
using LevantaBoi.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LevantaBoi.Tests
{
    /// <summary>
    /// Fumaca da fatia em Play Mode: piloto automatico a partir do sb 90 (antes do foco ABRE ALAS), passa pela
    /// transicao, pelo duelo na Roda A e chega no resultado sem excecao. Roda em tempo real (~40 s).
    /// </summary>
    public class SliceSmokeTest
    {
        static bool InRoda(GameDirector d) => d.Ctx.SbNow >= 200 && (d.Mode == GamePhase.Fight || d.Mode == GamePhase.Focus || d.Mode == GamePhase.Cine || d.Mode == GamePhase.Results);
        [UnityTest, Timeout(180000)]
        public IEnumerator Fatia_PilotoAutomatico_ChegaAoResultado()
        {
            GameDirector.BeforeStart = d => { d.startSb = 90; d.autoPlay = true; d.startOnPress = false; };
            bool focus = false, fight = false, judged = false; int collected = 0;
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;   // Start do diretor
            var dir = Object.FindFirstObjectByType<GameDirector>();
            Assert.IsNotNull(dir);
            var ev = dir.events;
            ev.FocusEnter += _ => focus = true;
            ev.Fight += _ => fight = true;
            ev.FightJudge += j => { if (j.j != Judgement.Miss) judged = true; };
            ev.RunCollect += _ => collected++;
            float t0 = Time.realtimeSinceStartup;
            // da rua ate a roda (largo do Boi e ladeira no caminho): a musica inteira fica no FullSongTest
            while (!InRoda(dir) && Time.realtimeSinceStartup - t0 < 150) yield return null;
            GameDirector.BeforeStart = null;
            Debug.Log($"[Fumaca] modo={dir.Mode} sb={dir.Ctx.SbNow:0.00} pontos={dir.Ctx.st.score} fitas={collected} foco={focus} briga={fight} acerto={judged} rebobinadas={dir.Ctx.st.rewinds}");
            Assert.That(InRoda(dir), $"nao chegou na roda: {dir.Mode} sb={dir.Ctx.SbNow:0.0}");
            Assert.IsTrue(focus, "nao entrou no foco");
            Assert.IsTrue(fight, "nao houve duelo");
            Assert.IsTrue(judged, "piloto nao acertou nenhuma resposta do duelo");
            Assert.Greater(dir.Ctx.st.score, 0);
        }
        [UnityTest, Timeout(240000)]
        public IEnumerator Fatia_CorridaInteira_DoApito()
        {
            GameDirector.BeforeStart = d => { d.startSb = 12; d.autoPlay = true; d.startOnPress = false; };
            int collected = 0, hits = 0;
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;   // Start do diretor
            var dir = Object.FindFirstObjectByType<GameDirector>();
            dir.events.RunCollect += _ => collected++;
            dir.events.RunHit += _ => hits++;
            int feverOn = 0; double feverSb = double.NaN; float layerMax = 0;
            dir.events.Fever += e => { if (e.kind == "on") { feverOn++; feverSb = e.sb; } };
            float t0 = Time.realtimeSinceStartup;
            while (dir.Ctx.SbNow < 100 && Time.realtimeSinceStartup - t0 < 120) { layerMax = Mathf.Max(layerMax, dir.Ctx.cond.LayerLevel); yield return null; }
            GameDirector.BeforeStart = null;
            Debug.Log($"[Fumaca] FEVER ligou {feverOn}x (sb {feverSb:0.0}), nivel de camada max {layerMax}, agbe={dir.Ctx.cond.StemGain("agbe"):0.00} baque={dir.Ctx.cond.StemGain("baqueVirado"):0.00}");
            Assert.GreaterOrEqual(feverOn, 1, "16 acertos seguidos deveriam ligar o FEVER");
            Debug.Log($"[Fumaca] corrida sb={dir.Ctx.SbNow:0.0} fitas={collected}/{dir.Ctx.chart.fitas.FindAll(f => f.b >= 12 && f.b < 100).Count} batidas={hits} corrente max={dir.Ctx.st.maxChain} pontos={dir.Ctx.st.score} rebobinadas={dir.Ctx.st.rewinds}");
            Assert.GreaterOrEqual(dir.Ctx.SbNow, 100, "a corrida travou");
            Assert.AreEqual(0, dir.Ctx.st.rewinds, "piloto automatico nao deveria errar");
            Assert.Greater(collected, 30);
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator Fatia_SemTocar_RebobinaEVolta()
        {
            int rewinds = 0, resumes = 0; string why = "";
            GameDirector.BeforeStart = d =>
            {
                d.startSb = 90; d.autoPlay = false; d.startOnPress = false;
                d.events.CpFail += e => why += $"[{e.reason} em {e.sb:0.0} -> {e.id} {e.targetSb}]";
                d.events.CpRewind += _ => rewinds++;
                d.events.CpResume += _ => resumes++;
            };
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;
            var dir = Object.FindFirstObjectByType<GameDirector>();
            float t0 = Time.realtimeSinceStartup;
            while (resumes == 0 && Time.realtimeSinceStartup - t0 < 60) yield return null;
            Debug.Log($"[Fumaca] sem tocar: rebobinadas={rewinds} {why} retomadas={resumes} sb={dir.Ctx.SbNow:0.0} modo={dir.Mode}");
            Assert.GreaterOrEqual(rewinds, 1, "nao rebobinou sem jogador");
            Assert.GreaterOrEqual(resumes, 1, "nao retomou depois do rebobinar");
            Assert.That(dir.Mode == GamePhase.Run || dir.Mode == GamePhase.Focus, "modo depois de retomar: " + dir.Mode);
            dir.Ctx.auto = true;
            t0 = Time.realtimeSinceStartup;
            while (!InRoda(dir) && Time.realtimeSinceStartup - t0 < 150) yield return null;
            GameDirector.BeforeStart = null;
            Assert.That(InRoda(dir), $"nao chegou na roda: {dir.Mode} sb={dir.Ctx.SbNow:0.0}");
        }
    }
}
