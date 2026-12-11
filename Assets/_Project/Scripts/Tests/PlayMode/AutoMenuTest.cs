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
    /// ASSISTIR (AUTOMATICO) no titulo (pedido do usuario): o piloto perfeito joga sozinho, o HUD mostra a etiqueta,
    /// a pausa continua funcionando. JOGAR continua manual.
    /// </summary>
    public class AutoMenuTest
    {
        static IEnumerator Wait(float s) { float t = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t < s) yield return null; }

        [UnityTest, Timeout(60000)]
        public IEnumerator Assistir_JogaSozinho_ePausa()
        {
            GameDirector.BeforeStart = d => { d.startSb = 20; d.autoPlay = false; d.startOnPress = true; };
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;
            var dir = Object.FindFirstObjectByType<GameDirector>();
            GameDirector.BeforeStart = null;
            var M = dir.Menu;
            Assert.AreEqual(MenuState.Page.Main, M.page);
            Assert.AreEqual("assistir", M.items[1].key);
            Assert.IsFalse(dir.Ctx.auto);
            M.sel = 1; dir.MenuNav(false, false, false, false, true, false);
            Assert.AreEqual(MenuState.Page.None, M.page);
            Assert.IsTrue(dir.Ctx.auto);
            yield return Wait(4f);
            Assert.AreNotEqual(GamePhase.Title, dir.Mode);
            Assert.Greater(dir.Ctx.SbNow, 22, "a musica nao andou no ASSISTIR");
            Assert.IsTrue(dir.Ctx.stage.autoPlay, "a etiqueta AUTOMATICO nao foi publicada");
            var shot = System.Environment.GetEnvironmentVariable("LB_AUTO_SHOT");
            if (!string.IsNullOrEmpty(shot)) SliceCaptureTest.Save(shot);
            dir.PauseGame(); yield return null;
            Assert.IsTrue(dir.Paused);
            double sbP = dir.Ctx.SbNow; yield return Wait(0.8f);
            Assert.AreEqual(sbP, dir.Ctx.SbNow, 0.02, "o sb andou na pausa do ASSISTIR");
            dir.MenuNav(false, false, false, false, true, false);   // CONTINUAR
            yield return Wait(1.5f);
            Assert.IsFalse(dir.Paused); Assert.Greater(dir.Ctx.SbNow, sbP + 0.5);
        }
    }
}
