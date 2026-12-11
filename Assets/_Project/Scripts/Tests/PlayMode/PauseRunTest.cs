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
    /// PLAYTEST_1 P1: pausar na corrida (rua/ladeira) e navegar no menu de pausa (↓ = a mesma tecla do antigo atalho
    /// "PularTrecho") levava o jogo para a briga do boss. Pelo fluxo do titulo, pausa em varios sb, desce no menu, aperta
    /// a tecla ↓ de verdade (OnSkipKey) e CONTINUAR: a secao e o sb seguem de onde estavam.
    /// </summary>
    public class PauseRunTest
    {
        static IEnumerator Wait(float s) { float t = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t < s) yield return null; }

        [UnityTest, Timeout(180000)]
        public IEnumerator Pausa_na_corrida_nao_pula_para_a_briga()
        {
            GameDirector.BeforeStart = d => { d.startSb = 20; d.autoPlay = true; d.startOnPress = true; };
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;
            var dir = Object.FindFirstObjectByType<GameDirector>();
            GameDirector.BeforeStart = null;
            var M = dir.Menu;
            M.sel = 0; dir.MenuNav(false, false, false, false, true, false);   // JOGAR
            foreach (double at in new[] { 26.0, 60.0, 96.0, 136.0 })
            {
                float t0 = Time.realtimeSinceStartup;
                while (dir.Ctx.SbNow < at && Time.realtimeSinceStartup - t0 < 90) yield return null;
                var mode0 = dir.Mode; Assert.IsTrue(mode0 == GamePhase.Run || mode0 == GamePhase.Focus, $"sb {at}: modo {mode0} antes da pausa");
                dir.PauseGame(); yield return null; Assert.IsTrue(dir.Paused);
                double sbP = dir.Ctx.SbNow;
                dir.MenuNav(false, true, false, false, false, false); dir.OnSkipKey(); yield return null;   // ↓ no menu de pausa
                dir.MenuNav(false, true, false, false, false, false); dir.OnSkipKey(); yield return null;
                yield return Wait(0.5f);
                M.sel = 0; dir.MenuNav(false, false, false, false, true, false);   // CONTINUAR
                Assert.IsFalse(dir.Paused);
                yield return Wait(1f);
                dir.OnSkipKey();   // ↓ jogando tambem nao pula mais
                yield return Wait(0.5f);
                double sb = dir.Ctx.SbNow;
                Debug.Log($"[PausaCorrida] pausa em {sbP:0.0} -> depois {sb:0.0} modo {dir.Mode}");
                Assert.AreNotEqual(GamePhase.Fight, dir.Mode, $"pausa em sb {sbP:0.0} levou para a briga");
                Assert.AreNotEqual(GamePhase.Transition, dir.Mode, $"pausa em sb {sbP:0.0} armou a transicao da briga");
                Assert.Less(sb - sbP, 6, $"pausa em sb {sbP:0.0}: o sb pulou para {sb:0.0}");
            }
        }
    }
}
