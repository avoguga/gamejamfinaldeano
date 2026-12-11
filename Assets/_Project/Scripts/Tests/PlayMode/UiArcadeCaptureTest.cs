using System.Collections;
using System.Collections.Generic;
using System.IO;
using LevantaBoi.Core;
using LevantaBoi.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LevantaBoi.Tests
{
    /// <summary>
    /// UI-UX: capturas do HUD "arcade" no jogo de verdade, com o bot humano errando (rebobinar, ERROU, combo quebrando):
    /// corrida, foco, roda, DANCE DANCE! (faixa e chip), DE NOVO!, fim de secao e resultado. Em Docs/previa/ui/arcade_*.png.
    /// Explicito: rodar com --testFilter UiArcade_Capturas.
    /// </summary>
    public class UiArcadeCaptureTest
    {
        [UnityTest, Explicit, Timeout(400000)]
        public IEnumerator UiArcade_Capturas()
        {
            GameDirector.BeforeStart = d => { d.startSb = 20; d.autoPlay = true; d.startOnPress = false; d.autoMiss = 0.12f; d.autoSd = 0.035; };
            yield return SceneManager.LoadSceneAsync("Fatia");
            yield return null; yield return null;
            var dir = Object.FindFirstObjectByType<GameDirector>();
            GameDirector.BeforeStart = null;
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/previa/ui"));
            Directory.CreateDirectory(outDir);
            var due = new List<(float t, string name)>();
            int rw = 0, fv = 0, gr = 0;
            var ev = dir.events;
            System.Action<CheckpointEvent> onRw = e => { if (rw++ < 2) due.Add((Time.realtimeSinceStartup + 0.3f, "arcade_denovo_" + rw)); };
            System.Action<FeverEvent> onFv = e => { if (e.kind == "on" && fv++ < 2) { due.Add((Time.realtimeSinceStartup + 0.35f, "arcade_fever_faixa_" + fv)); due.Add((Time.realtimeSinceStartup + 2.2f, "arcade_fever_chip_" + fv)); } };
            System.Action<GradeEvent> onGr = e => { if (gr++ < 3) due.Add((Time.realtimeSinceStartup + 0.45f, "arcade_secao_" + gr)); };
            ev.CpRewind += onRw; ev.Fever += onFv; ev.ClipGrade += onGr;
            double[] at = { 40, 52, 60, 97.5, 200, 205, 240, 300 };
            int ai = 0; float t0 = Time.realtimeSinceStartup;
            while (dir.Mode != GamePhase.Results && Time.realtimeSinceStartup - t0 < 330)
            {
                float now = Time.realtimeSinceStartup;
                for (int i = due.Count - 1; i >= 0; i--) if (now >= due[i].t) { SliceCaptureTest.Save(Path.Combine(outDir, due[i].name + ".png")); due.RemoveAt(i); }
                if (ai < at.Length && dir.Ctx.SbNow >= at[ai]) { SliceCaptureTest.Save(Path.Combine(outDir, $"arcade_sb{at[ai]:000.0}.png".Replace(',', '_'))); ai++; }
                yield return null;
            }
            float tr = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - tr < 3f) yield return null;
            SliceCaptureTest.Save(Path.Combine(outDir, "arcade_resultado.png"));
            ev.CpRewind -= onRw; ev.Fever -= onFv; ev.ClipGrade -= onGr;
            Debug.Log($"[UiArcade] rebobinadas={rw} fever={fv} secoes={gr} modo={dir.Mode}");
            Assert.Pass();
        }
    }
}
