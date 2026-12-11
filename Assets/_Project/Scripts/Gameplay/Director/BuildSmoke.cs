using System.Collections;
using System.IO;
using LevantaBoi.Core;
using UnityEngine;

namespace LevantaBoi.Gameplay
{
    /// <summary>
    /// Fumaca do build (so com o argumento de linha de comando "-lbsmoke &lt;pasta&gt;"): tira prints do proprio jogo no titulo,
    /// joga ~14 s com piloto automatico a partir do sb 20, abre e fecha a pausa, grava smoke.txt com o que viu e fecha.
    /// Sem o argumento nao faz nada. Ex.: LevantaBoi.exe -screen-fullscreen 0 -screen-width 960 -screen-height 540 -lbsmoke C:/tmp/shots
    /// </summary>
    public sealed class BuildSmoke : MonoBehaviour
    {
        string dir; readonly System.Text.StringBuilder log = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-lbsmoke"); if (i < 0 || i + 1 >= args.Length) return;
            var go = new GameObject("BuildSmoke"); DontDestroyOnLoad(go);
            go.AddComponent<BuildSmoke>().dir = args[i + 1];
            // a fumaca roda sem foco (outra janela pode roubar o foco): sem isso o player para de atualizar e a fumaca "trava"
            Application.runInBackground = true;
            GameDirector.BeforeStart = d => { d.startSb = 20; d.autoPlay = true; d.startOnPress = true; };
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(dir);
            GameDirector d = null;
            while (!(d = FindFirstObjectByType<GameDirector>()) || d.Ctx == null) yield return null;
            GameDirector.BeforeStart = null;
            yield return Wait(3);
            Shot("01_titulo"); Note(d);
            yield return new WaitForEndOfFrame(); yield return null;   // CaptureScreenshot grava no fim do quadro: sem esperar, saia o 1o quadro da corrida
            d.MenuNav(false, false, false, false, true, false);   // JOGAR
            yield return Wait(7); Shot("02_corrida"); Note(d);
            yield return Wait(4); Shot("03_corrida"); Note(d);
            d.PauseGame(); yield return Wait(1.5f); Shot("04_pausa"); Note(d);
            double sbP = d.Ctx.SbNow; yield return Wait(1.5f);
            log.AppendLine($"pausa: sb {sbP:0.000} -> {d.Ctx.SbNow:0.000} em 1,5 s");
            d.Resume(); yield return Wait(3); Shot("05_depois_da_pausa"); Note(d);
            // piloto automatico ate a roda: largo do Boi, ladeira e o SALTO no caminho (sem pulo de cena)
            d.Ctx.auto = true;
            StartCoroutine(UnpauseOnFocusLoss(d));
            float tR = Time.realtimeSinceStartup;
            while (d.Ctx.SbNow < 110 && Time.realtimeSinceStartup - tR < 60) yield return null;
            Shot("06_largo_do_boi"); Note(d);
            while (d.Ctx.SbNow < 140 && Time.realtimeSinceStartup - tR < 90) yield return null;
            Shot("07_ladeira"); Note(d);
            while (d.Ctx.SbNow < 206 && Time.realtimeSinceStartup - tR < 150) yield return null;
            Shot("08_roda"); Note(d);
            // o resto da musica no exe: Rodas B e C, Levanta (Morre, Levantada, garupa), Festa e o resultado
            foreach (var (sbS, n) in new[] { (270.0, "09_roda_b"), (322.0, "10_roda_c"), (362.0, "11_morre"), (382.3, "12_levantada"), (396.0, "13_garupa"), (428.0, "14_festa") })
            {
                while (d.Ctx.SbNow < sbS && d.Mode != GamePhase.Results && Time.realtimeSinceStartup - tR < 330) yield return null;
                Shot(n); Note(d);
            }
            while (d.Mode != GamePhase.Results && Time.realtimeSinceStartup - tR < 340) yield return null;
            yield return Wait(2.5f); Shot("15_resultado"); Note(d);
            log.AppendLine($"fim: modo={d.Mode} fitas={d.Ctx.st.tied}/24 maior corrente={d.Ctx.st.maxChain}");
            log.AppendLine($"rebobinadas={d.Ctx.st.rewinds} focos={string.Join(",", d.Ctx.st.focusDone.Keys)}");
            log.AppendLine($"tela {Screen.width}x{Screen.height} gpu={SystemInfo.graphicsDeviceName} api={SystemInfo.graphicsDeviceType} fps~{1f / Mathf.Max(1e-4f, Time.smoothDeltaTime):0}");
            File.WriteAllText(Path.Combine(dir, "smoke.txt"), log.ToString());
            yield return Wait(0.5f);
            Application.Quit();
        }

        // a perda de foco abre a PAUSA (comportamento do jogador); na fumaca, depois da pausa de teste, despausa e anota
        IEnumerator UnpauseOnFocusLoss(GameDirector d)
        {
            while (d)
            {
                if (d.Paused) { log.AppendLine($"{Time.realtimeSinceStartup:0.0}s pausa por foco em sb={d.Ctx.SbNow:0.00}: despausando"); d.Resume(); }
                yield return null;
            }
        }

        static IEnumerator Wait(float s) { float t = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t < s) yield return null; }
        void Shot(string n) => ScreenCapture.CaptureScreenshot(Path.Combine(dir, n + ".png"));
        void Note(GameDirector d) => log.AppendLine($"{Time.realtimeSinceStartup:0.0}s modo={d.Mode} sb={d.Ctx.SbNow:0.00} pontos={d.Ctx.st.score} menu={d.Menu.page} pausado={d.Paused}");
    }
}
