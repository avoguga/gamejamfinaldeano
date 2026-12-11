using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LevantaBoi.Core;
using LevantaBoi.Gameplay;
using LevantaBoi.Rhythm;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LevantaBoi.Tests
{
    /// <summary>
    /// REV_GAMEPLAY_UNITY: sensacao de um jogador de primeira viagem. Piloto que erra ~25% das notas (erro de tempo sd 35 ms):
    /// mede quanto tempo o FEVER fica ligado, quantos gritos/julgamentos saem por minuto, falhas/rebobinadas e o fim.
    /// So imprime ([Feel]); as asserções sao so de sanidade (chega ao fim, sem excecao).
    /// </summary>
    public class FeelProbeTest
    {
        static IEnumerator Probe(string tag, double startSb, double untilSb, float miss, float maxSec, bool facil = false)
        {
            var pops = new Dictionary<string, int>(); var judges = new Dictionary<string, int>(); var fails = new List<string>(); var fever = new List<string>();
            int rewinds = 0, skips = 0, runMiss = 0, runGot = 0, runHit = 0; double feverSb = 0, playSb = 0, lastSb = double.NaN;
            var popLog = new List<string>(); var rewards = new Dictionary<string, int>(); var clipRank = new List<string>();
            var secPlay = new Dictionary<string, double>(); var secFever = new Dictionary<string, double>(); var secOn = new Dictionary<string, int>(); var order = new List<string>();
            GameDirector.BeforeStart = d =>
            {
                d.startSb = startSb; d.autoPlay = true; d.startOnPress = false; d.autoMiss = miss; d.autoSd = miss > 0 ? 0.035 : 0;
                var e = d.events;
                e.Pop += (t, p, c) => { pops[t] = (pops.TryGetValue(t, out var n) ? n : 0) + 1; if (popLog.Count < 400) popLog.Add(t); };
                e.ClipGrade += x => clipRank.Add($"{x.clipId}:{x.score}/{x.max}{(string.IsNullOrEmpty(x.rank) ? "" : " " + x.rank)}");
                e.Reward += t => rewards[t] = (rewards.TryGetValue(t, out var n) ? n : 0) + 1;
                e.FightJudge += j => { var k = "briga:" + j.j; judges[k] = (judges.TryGetValue(k, out var n) ? n : 0) + 1; };
                e.FocusJudge += j => { var k = "foco:" + j.j; judges[k] = (judges.TryGetValue(k, out var n) ? n : 0) + 1; };
                e.CpFail += c => fails.Add($"{c.reason}@{c.sb:0}");
                e.CpRewind += _ => rewinds++;
                e.CpSkip += _ => skips++;
                e.Fever += f => { if (f.kind == "on") { var k = Sec(d); secOn[k] = (secOn.TryGetValue(k, out var n) ? n : 0) + 1; } };
                e.Fever += f => fever.Add($"{f.kind}@{f.sb:0}{(string.IsNullOrEmpty(f.reason) ? "" : ":" + f.reason)}");
                e.RunMiss += _ => runMiss++; e.RunCollect += _ => runGot++; e.RunHit += _ => runHit++;
            };
            int brin0 = PlayerPrefs.GetInt(LatencySettings.KeyBrincante, 0); PlayerPrefs.SetInt(LatencySettings.KeyBrincante, facil ? 1 : 0);   // FACIL = BRINCANTE
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;
            var dir = Object.FindFirstObjectByType<GameDirector>();
            Assert.IsNotNull(dir);
            float t0 = Time.realtimeSinceStartup;
            while (dir.Ctx.SbNow < untilSb && dir.Mode != GamePhase.Results && Time.realtimeSinceStartup - t0 < maxSec)
            {
                double sb = dir.Ctx.SbNow;
                if (!double.IsNaN(lastSb) && sb > lastSb && sb - lastSb < 1 && dir.Ctx.Playing)
                {
                    playSb += sb - lastSb; if (dir.Ctx.st.fever) feverSb += sb - lastSb;
                    var k = Sec(dir); if (!secPlay.ContainsKey(k)) { secPlay[k] = 0; secFever[k] = 0; order.Add(k); }
                    secPlay[k] += sb - lastSb; if (dir.Ctx.st.fever) secFever[k] += sb - lastSb;
                }
                lastSb = sb;
                yield return null;
            }
            GameDirector.BeforeStart = null; PlayerPrefs.SetInt(LatencySettings.KeyBrincante, brin0);
            float secs = Time.realtimeSinceStartup - t0;
            Debug.Log($"[Feel] {tag} miss={miss:0.00} sb={dir.Ctx.SbNow:0.0} modo={dir.Mode} seg={secs:0} pontos={dir.Ctx.st.score} fitas={dir.Ctx.st.tied}/24 corrente_max={dir.Ctx.st.maxChain}");
            Debug.Log($"[Feel] {tag} FEVER ligado {(playSb > 0 ? 100 * feverSb / playSb : 0):0}% do tempo jogado ({feverSb:0}/{playSb:0} batidas); eventos: {string.Join(" ", fever)}");
            Debug.Log($"[Feel] {tag} corrida: fitas pegas={runGot} perdidas={runMiss} batidas={runHit}; rebobinadas={rewinds} [{string.Join(" ", fails)}] deixa-passar={skips}");
            Debug.Log($"[Feel] {tag} julgamentos: {string.Join(" ", judges.OrderBy(k => k.Key).Select(k => k.Key + "=" + k.Value))}");
            Debug.Log($"[Feel] {tag} gritos ({pops.Values.Sum()} em {secs:0} s): {string.Join(" ", pops.OrderByDescending(k => k.Value).Select(k => k.Key + "=" + k.Value))}");
            Debug.Log($"[Feel] {tag} recompensas ({rewards.Values.Sum()}): {string.Join(" ", rewards.OrderByDescending(k => k.Value).Select(k => k.Key + "=" + k.Value))}");
            Debug.Log($"[Feel] {tag} FEVER por secao: {string.Join(" | ", order.Select(k => $"{k} {100 * secFever[k] / System.Math.Max(1e-6, secPlay[k]):0}% ({secPlay[k]:0} bat, ligou {(secOn.TryGetValue(k, out var n) ? n : 0)}x)"))}");
            Debug.Log($"[Feel] {tag} ranks: {string.Join(" | ", clipRank)}");
            Debug.Log($"[Feel] {tag} focos: {string.Join(" ", dir.Ctx.st.focusDone.Select(k => k.Key + "=" + k.Value))}");
        }

        static string Sec(GameDirector d) => (d.Ctx.stage.clipId ?? "?") + (d.Mode == GamePhase.Fight ? "/roda" : "");

        [UnityTest, Explicit, Timeout(400000)] public IEnumerator Sensacao_Humano25_Rua() { yield return Probe("rua", 0, 196, 0.25f, 330); }
        [UnityTest, Explicit, Timeout(400000)] public IEnumerator Sensacao_Humano25_Rodas() { yield return Probe("rodas", 190, 460, 0.25f, 330); }
        [UnityTest, Explicit, Timeout(400000)] public IEnumerator Sensacao_Humano10_Rua() { yield return Probe("rua10", 0, 196, 0.10f, 330); }
        [UnityTest, Explicit, Timeout(400000)] public IEnumerator Sensacao_Humano10_Rodas() { yield return Probe("rodas10", 190, 460, 0.10f, 330); }
        [UnityTest, Explicit, Timeout(400000)] public IEnumerator Sensacao_Humano15_Rua() { yield return Probe("rua15", 0, 196, 0.15f, 330); }
        [UnityTest, Explicit, Timeout(400000)] public IEnumerator Sensacao_Humano15_Rodas() { yield return Probe("rodas15", 190, 460, 0.15f, 330); }
        [UnityTest, Explicit, Timeout(400000)] public IEnumerator Sensacao_Facil10_Rua() { yield return Probe("rua-facil10", 0, 196, 0.10f, 330, true); }
        [UnityTest, Explicit, Timeout(400000)] public IEnumerator Sensacao_Facil10_Rodas() { yield return Probe("rodas-facil10", 190, 460, 0.10f, 330, true); }
        [UnityTest, Explicit, Timeout(400000)] public IEnumerator Sensacao_Facil25_Rua() { yield return Probe("rua-facil25", 0, 196, 0.25f, 330, true); }
        [UnityTest, Explicit, Timeout(400000)] public IEnumerator Sensacao_Facil25_Rodas() { yield return Probe("rodas-facil25", 190, 460, 0.25f, 330, true); }
        [UnityTest, Explicit, Timeout(400000)] public IEnumerator Sensacao_Perfeito_Rua() { yield return Probe("rua-perfeito", 0, 196, 0f, 330); }
    }
}
