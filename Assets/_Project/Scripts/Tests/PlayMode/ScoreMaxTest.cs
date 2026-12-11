using System.Collections;
using System.Collections.Generic;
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
    /// Placar estilo Sayonara: o piloto PERFEITO joga a musica inteira (NORMAL) e grava os pontos de cada clipe em
    /// Resources/score_max.json, a regua dos ranks BRONZE/PRATA/OURO/MESTRE (ClipGrades.RankOf). Rode de novo quando os
    /// pontos ou o chart mudarem. LB_SCOREMAX_OUT = caminho de saida (na faixa C, aponte para o projeto principal).
    /// </summary>
    public class ScoreMaxTest
    {
        [UnityTest, Explicit, Timeout(460000)]
        public IEnumerator Pontuacao_Maxima_por_Clipe()
        {
            var got = new Dictionary<string, int>(); var order = new List<string>();
            int brin0 = PlayerPrefs.GetInt(LatencySettings.KeyBrincante, 0); PlayerPrefs.SetInt(LatencySettings.KeyBrincante, 0);
            GameDirector.BeforeStart = d =>
            {
                d.startSb = 0; d.autoPlay = true; d.startOnPress = false; d.autoMiss = 0; d.autoSd = 0;
                d.events.ClipGrade += e => { if (!got.ContainsKey(e.clipId)) order.Add(e.clipId); got[e.clipId] = e.score; };
            };
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;
            var dir = Object.FindFirstObjectByType<GameDirector>();
            GameDirector.BeforeStart = null;
            float t0 = Time.realtimeSinceStartup;
            while (dir.Mode != GamePhase.Results && Time.realtimeSinceStartup - t0 < 440) yield return null;
            PlayerPrefs.SetInt(LatencySettings.KeyBrincante, brin0);
            Assert.AreEqual(GamePhase.Results, dir.Mode, $"nao chegou ao fim (sb {dir.Ctx.SbNow:0})");
            var t = new ClipGrades.MaxTable();
            foreach (var id in order) { t.ids.Add(id); t.max.Add(got[id]); Debug.Log($"[ScoreMax] {id} {got[id]}"); }
            var outp = System.Environment.GetEnvironmentVariable("LB_SCOREMAX_OUT");
            if (string.IsNullOrEmpty(outp)) outp = System.IO.Path.Combine(Application.dataPath, "_Project/Resources/score_max.json");
            System.IO.File.WriteAllText(outp, JsonUtility.ToJson(t, true));
            Debug.Log($"[ScoreMax] total {dir.Ctx.st.score} -> {outp}");
        }
    }
}
