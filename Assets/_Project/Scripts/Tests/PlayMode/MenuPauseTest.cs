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
    /// Menu de titulo e pausa (layout do protoF, REV_UX 10): JOGAR comeca, a pausa congela o sb e a musica,
    /// CONTINUAR segue do mesmo ponto, RECOMECAR TRECHO rebobina sem contar falha, as opcoes mudam e voltam.
    /// </summary>
    public class MenuPauseTest
    {
        static string Prev(string n) { var d = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../Docs/previa")); System.IO.Directory.CreateDirectory(d); return System.IO.Path.Combine(d, n); }
        static IEnumerator Wait(float s) { float t = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t < s) yield return null; }

        [UnityTest, Timeout(90000), Repeat(2)]
        public IEnumerator Titulo_Pausa_Continuar_Recomecar()
        {
            GameDirector.BeforeStart = d => { d.startSb = 20; d.autoPlay = true; d.startOnPress = true; };
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;
            var dir = Object.FindFirstObjectByType<GameDirector>();
            GameDirector.BeforeStart = null;
            var M = dir.Menu;
            Assert.AreEqual(GamePhase.Title, dir.Mode);
            Assert.AreEqual(MenuState.Page.Main, M.page);
            CollectionAssert.AreEqual(new[] { "jogar", "assistir", "como", "opc" }, System.Array.ConvertAll(M.items, i => i.key));
            yield return Wait(1f); SliceCaptureTest.Save(Prev("menu_titulo.png"));

            // COMO JOGAR e volta
            dir.MenuNav(false, true, false, false, false, false); dir.MenuNav(false, true, false, false, false, false); Assert.AreEqual(2, M.sel);
            dir.MenuNav(false, false, false, false, true, false); Assert.AreEqual(MenuState.Page.Como, M.page);
            yield return null; yield return null; SliceCaptureTest.Save(Prev("menu_como_jogar.png"));
            dir.MenuNav(false, false, false, false, true, false); Assert.AreEqual(MenuState.Page.Main, M.page);

            // OPCOES (lista do protoF): AJUSTE DO TEMPO sobe 5 ms e volta; brincante liga e desliga
            double off0 = dir.Ctx.cond.Latency.inputOffset; bool br0 = dir.Ctx.cond.Latency.brincante;
            M.sel = 3; dir.MenuNav(false, false, false, false, true, false); Assert.AreEqual(MenuState.Page.Opc, M.page);
            CollectionAssert.AreEqual(new[] { "brincante", "assist", "offset", "psx", "flash", "tremida", "pontos", "calib", "voltar" }, System.Array.ConvertAll(M.items, i => i.key));
            M.sel = 2;
            yield return null; yield return null; SliceCaptureTest.Save(Prev("menu_opcoes.png"));
            dir.MenuNav(false, false, false, true, false, false); Assert.AreEqual(System.Math.Clamp(off0 + 0.005, -0.25, 0.25), dir.Ctx.cond.Latency.inputOffset, 1e-6);
            dir.MenuNav(false, false, true, false, false, false); Assert.AreEqual(off0, dir.Ctx.cond.Latency.inputOffset, 1e-6);
            M.sel = 0; dir.MenuNav(false, false, false, false, true, false); Assert.AreEqual(!br0, dir.Ctx.cond.Latency.brincante);
            dir.MenuNav(false, false, false, false, true, false); Assert.AreEqual(br0, dir.Ctx.cond.Latency.brincante);
            dir.MenuNav(false, false, false, false, false, true); Assert.AreEqual(MenuState.Page.Main, M.page);

            // CALIBRAR: passo 1 (bumbos), passo 2 (piscar) depois de ~6,9 s; ESC sai sem mudar os ajustes
            double aud0 = dir.Ctx.cond.Latency.audioOffset;
            M.sel = 3; dir.MenuNav(false, false, false, false, true, false); Assert.AreEqual(MenuState.Page.Opc, M.page);   // CALIBRAR mora em OPCOES
            M.sel = System.Array.FindIndex(M.items, i => i.key == "calib"); dir.MenuNav(false, false, false, false, true, false); Assert.AreEqual(MenuState.Page.Calib, M.page);
            Assert.AreEqual(1, M.calib.step);
            yield return Wait(1.5f); SliceCaptureTest.Save(Prev("menu_calibrar_1.png"));
            float tc = Time.realtimeSinceStartup; while (M.calib.step == 1 && Time.realtimeSinceStartup - tc < 9) yield return null;
            Assert.AreEqual(2, M.calib.step, "o CALIBRAR nao passou ao passo 2");
            dir.MenuNav(false, false, false, true, false, false); yield return null;
            Assert.AreEqual(aud0 + 0.005, dir.Ctx.cond.Latency.audioOffset, 1e-6);
            yield return Wait(0.6f); SliceCaptureTest.Save(Prev("menu_calibrar_2.png"));
            dir.MenuNav(false, false, false, false, false, true); yield return null;
            Assert.AreEqual(MenuState.Page.Opc, M.page); Assert.AreEqual("calib", M.items[M.sel].key);
            dir.MenuNav(false, false, false, false, false, true); Assert.AreEqual(MenuState.Page.Main, M.page);
            Assert.AreEqual(aud0, dir.Ctx.cond.Latency.audioOffset, 1e-6); Assert.AreEqual(off0, dir.Ctx.cond.Latency.inputOffset, 1e-6);

            // JOGAR
            M.sel = 0; dir.MenuNav(false, false, false, false, true, false);
            Assert.AreEqual(MenuState.Page.None, M.page);
            yield return Wait(2.5f);
            Assert.AreNotEqual(GamePhase.Title, dir.Mode);
            double sbRun = dir.Ctx.SbNow; Assert.Greater(sbRun, 20.5, "a musica nao andou depois do JOGAR");

            // PAUSA: o sb para
            LevantaBoi.Rhythm.SongConductor.LogPause = true;
            dir.PauseGame(); yield return null;
            Assert.IsTrue(dir.Paused); Assert.AreEqual(MenuState.Page.Pause, M.page);
            double sbP = dir.Ctx.SbNow; yield return Wait(1.2f); SliceCaptureTest.Save(Prev("menu_pausa.png"));
            Debug.Log($"[Pausa] sb ao pausar {sbP:0.000}, depois de 1,2 s {dir.Ctx.SbNow:0.000}");
            Assert.AreEqual(sbP, dir.Ctx.SbNow, 0.02, "o sb andou durante a pausa");

            // CONTINUAR: segue do mesmo ponto, sem pulo
            M.sel = 0; dir.MenuNav(false, false, false, false, true, false);
            Assert.IsFalse(dir.Paused);
            yield return null; yield return null;
            double sbC = dir.Ctx.SbNow;
            Debug.Log($"[Pausa] continuou em sb {sbC:0.000} dspNow={dir.Ctx.cond.DspNow:0.000} dsp={AudioSettings.dspTime:0.000}");
            Assert.Less(System.Math.Abs(sbC - sbP), 0.25, "CONTINUAR pulou a musica");
            yield return Wait(1f);
            Assert.Greater(dir.Ctx.SbNow, sbC + 0.5, "a musica nao voltou a andar");

            // RECOMECAR TRECHO: rebobina sem contar falha
            int rw0 = dir.Ctx.st.rewinds;
            dir.PauseGame(); yield return null;
            M.sel = 1; dir.MenuNav(false, false, false, false, true, false);
            Assert.IsFalse(dir.Paused);
            Assert.AreEqual(GamePhase.Rewind, dir.Mode);
            Assert.AreEqual(rw0, dir.Ctx.st.rewinds, "recomecar nao conta rebobinada");
            float t0 = Time.realtimeSinceStartup;
            while (dir.Mode != GamePhase.Run && Time.realtimeSinceStartup - t0 < 6) yield return null;
            Assert.AreEqual(GamePhase.Run, dir.Mode, "nao voltou a correr depois do recomecar");
        }
    }
}
