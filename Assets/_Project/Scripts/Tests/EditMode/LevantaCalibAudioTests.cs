using System.Linq;
using LevantaBoi.Core;
using LevantaBoi.Rhythm;
using NUnit.Framework;

namespace LevantaBoi.Tests
{
    /// <summary>Palma do Levanta e metronomo do CALIBRAR (AUDIO): planos puros, mesmos valores do protoF.</summary>
    public class LevantaCalibAudioTests
    {
        [Test] public void PalmaBoaJogadorNaFrenteEPovoDepois()
        {
            var L = LevantaClap.Plan(Judgement.Bom, 0.5, 0, out int run);
            Assert.AreEqual(1, run);
            var me = L.Where(l => l.offset == 0).ToList();
            Assert.IsTrue(me.Any(l => l.id == "palma" && l.vol > 0.8f), "palma do jogador no grid");
            Assert.IsTrue(me.Any(l => l.id == "tamanco"), "pisada junto");
            var povo = L.Where(l => l.id == "palma" && l.offset > 0).ToList();
            Assert.AreEqual(2, povo.Count);
            Assert.IsTrue(povo.All(l => l.offset >= 0.015 && l.offset <= 0.03 && l.vol < 0.25f), "povo 18/27 ms depois e baixo");
        }

        [Test] public void EspelhoDobraERaspouFracoEMissMudo()
        {
            var p = LevantaClap.Plan(Judgement.Espelho, 0.5, 0, out _);
            Assert.IsTrue(p.Any(l => l.id == "palma" && l.offset == 0.016 && l.pitch > 1), "palma dobrada");
            Assert.IsTrue(p.Any(l => l.id == "triangulo"), "brilho do perfeito");
            var r = LevantaClap.Plan(Judgement.Raspou, 0.5, 3, out int runR);
            Assert.AreEqual(0, runR, "raspou zera a sequencia");
            Assert.AreEqual(0.6f, r.First(l => l.id == "palma").vol, 1e-6);
            Assert.AreEqual(0, LevantaClap.Plan(Judgement.Miss, 0.5, 5, out int runM).Count);
            Assert.AreEqual(0, runM);
        }

        [Test] public void PovoRespondeACada4()
        {
            int run = 0; int ees = 0;
            for (int i = 0; i < 8; i++) { var L = LevantaClap.Plan(Judgement.Bom, 0.5, run, out run); var ee = L.Where(l => l.id == "ee_fraco").ToList(); ees += ee.Count; if (ee.Count > 0) Assert.AreEqual(0.25, ee[0].offset, 1e-9, "no contratempo"); }
            Assert.AreEqual(2, ees);
        }

        [Test] public void AssinaLevantaPalmaEConta()
        {
            var ev = UnityEngine.ScriptableObject.CreateInstance<GameEventsSO>();
            var go = new UnityEngine.GameObject("clap"); var clap = go.AddComponent<LevantaClap>(); clap.events = ev;
            try
            {
                clap.Hook(true);
                ev.RaiseLevantaPalma(new JudgeEvent { source = "levanta", act = "palma", j = Judgement.Bom, sb = 370, dsp = 0 });
                ev.RaiseLevantaPalma(new JudgeEvent { source = "levanta", act = "palma", j = Judgement.Espelho, sb = 371, dsp = 0 });
                Assert.AreEqual(2, clap.Run, "o evento chega no LevantaClap (sem banco: nao toca, mas conta)");
                ev.RaiseCpRewind(new CheckpointEvent()); Assert.AreEqual(0, clap.Run, "rebobinar zera");
                clap.Hook(false); ev.RaiseLevantaPalma(new JudgeEvent { j = Judgement.Bom }); Assert.AreEqual(0, clap.Run, "desassina");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); UnityEngine.Object.DestroyImmediate(ev); }
        }

        [Test] public void MetronomoNoGrid()
        {
            var P = CalibrationAudio.Plan(100.0, 0.5, 4, 8);
            Assert.AreEqual(12, P.Count);
            Assert.IsTrue(P.Take(4).All(c => c.id == "cal_apito" && !c.beat));
            var beats = P.Where(c => c.beat).ToList();
            Assert.AreEqual(8, beats.Count);
            for (int i = 0; i < 8; i++) Assert.AreEqual(100.0 + (4 + i) * 0.5, beats[i].dsp, 1e-9);
            Assert.AreEqual("cal_zab_forte", beats[0].id); Assert.AreEqual("cal_zab", beats[1].id);
            Assert.AreEqual(0.0005, CalibrationAudio.OnsetSec, 1e-9, "onset dos WAV CAL_*");
        }
    }
}
