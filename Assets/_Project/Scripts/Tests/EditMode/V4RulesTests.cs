using System.Collections.Generic;
using LevantaBoi.Gameplay;
using LevantaBoi.Rhythm;
using NUnit.Framework;

namespace LevantaBoi.Tests
{
    /// <summary>Regras V4 portadas do protoF: foco simplificado, regua do folguedo e niveis de camada.</summary>
    public class V4RulesTests
    {
        static PromptDef P(double b, float hold = 0) => new() { b = b, hold = hold };

        [Test] public void FocoSimplificadoPerdeAsColcheias()
        {
            var src = new List<PromptDef> { P(0), P(0.5), P(1), P(1.5), P(2), P(3, 1) };
            var o = FocusSystem.Simplify(src);
            CollectionAssert.AreEqual(new[] { 0.0, 1, 2, 3 }, o.ConvertAll(p => p.b));
            // o segurar final fica mesmo colado no anterior
            var o2 = FocusSystem.Simplify(new List<PromptDef> { P(0), P(1), P(1.5, 1) });
            CollectionAssert.AreEqual(new[] { 0.0, 1.5 }, o2.ConvertAll(p => p.b));
        }

        [Test] public void ReguaDoFolguedo()
        {
            float pct;
            Assert.AreEqual(-1, ClipGrades.MedalOf(new ClipGrades.Stat { n = 2, ok = 2, w = 2, wok = 2 }, out pct), "poucas chances: sem selo");
            Assert.AreEqual(4, ClipGrades.MedalOf(new ClipGrades.Stat { n = 40, ok = 40, w = 30, wok = 29.5f }, out pct));   // 98%
            Assert.AreEqual(3, ClipGrades.MedalOf(new ClipGrades.Stat { n = 10, w = 10, wok = 9.2f }, out pct));
            Assert.AreEqual(2, ClipGrades.MedalOf(new ClipGrades.Stat { n = 10, w = 10, wok = 8 }, out pct));
            Assert.AreEqual(1, ClipGrades.MedalOf(new ClipGrades.Stat { n = 10, w = 10, wok = 5 }, out pct));
            Assert.AreEqual(-1, ClipGrades.MedalOf(new ClipGrades.Stat { n = 10, w = 10, wok = 3 }, out pct));
            Assert.AreEqual(ClipGrades.Embaixador, ClipGrades.MedalOf(new ClipGrades.Stat { n = 10, w = 10, wok = 10, carried = true }, out pct), "carregado = no maximo EMBAIXADOR");
        }

        [Test] public void NiveisDeCamada()
        {
            Assert.AreEqual(0, SongConductor.LevelFor(7, false));
            Assert.AreEqual(1, SongConductor.LevelFor(8, false));
            Assert.AreEqual(2, SongConductor.LevelFor(16, false));
            Assert.AreEqual(3, SongConductor.LevelFor(40, false));
            Assert.AreEqual(4, SongConductor.LevelFor(0, true));
        }

        [Test] public void FitaSomePertoDaLente()
        {
            Assert.Less(RunVisuals.NearLensScale(0.4f), 0.01f, "fita a 0,4 u (sb 60) some");
            Assert.Less(RunVisuals.NearLensScale(3.0f), 0.01f);
            Assert.AreEqual(1f, RunVisuals.NearLensScale(4f), 1e-4f, "longe: tamanho cheio");
            Assert.AreEqual(1f, RunVisuals.NearLensScale(20f), 1e-4f);
        }
    }
}
