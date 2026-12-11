using System.IO;
using System.Linq;
using LevantaBoi.Core;
using LevantaBoi.Gameplay;
using LevantaBoi.Rhythm;
using NUnit.Framework;
using UnityEngine;

namespace LevantaBoi.Tests
{
    /// <summary>Rodada 5 (momentos de tensao): o plano de tecla x automatico, a musica rala, a camera lenta visual e a multa.</summary>
    public class TensionTests
    {
        static string Gen(string f) => File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Data/Gerado", f));

        static RunChart Chart()
        {
            var song = ScriptableObject.CreateInstance<SongDataSO>(); song.LoadJson(Gen("song.json"));
            var tl = ScriptableObject.CreateInstance<ChartDataSO>(); tl.LoadJson(Gen("tl.json"), Gen("focus.json"));
            var clips = ScriptableObject.CreateInstance<ClipSetSO>(); clips.LoadJson(Gen("clips.json"));
            return RunChart.Compile(tl, song, clips);
        }

        [Test]
        public void Plano_PoucasTeclasGrandes_ORestoAutomatico()
        {
            var ch = Chart();
            var press = ch.obst.Where(o => o.tension).Select(o => o.kind + "@" + o.b).ToArray();
            CollectionAssert.AreEquivalent(new[] { "banco@44", "masc@60", "platibanda@90", "cesto@140", "cesto@172" }, press);
            foreach (var o in ch.obst)
            {
                if (!RunChart.IsKeyObstacle(o) && !o.auto) continue;   // desvio (carroca) nao muda
                Assert.IsTrue(o.tension ^ o.auto, $"{o.kind}@{o.b}: ou tensao ou automatico");
            }
            foreach (var b in new[] { 82.0, 86.0 }) Assert.IsTrue(ch.obst.Single(o => o.kind == "platibanda" && o.b == b).auto, "platibanda " + b + " automatica");
            Assert.AreEqual(4, ch.obst.Count(o => o.kind == "cesto" && o.auto), "4 cestos automaticos");
            Assert.IsTrue(ch.obst.Where(o => o.kind == "varal" && o.low).All(o => o.auto), "varais seguem automaticos");
            var carroca = ch.obst.Single(o => o.kind == "carroca");
            Assert.IsFalse(carroca.auto || carroca.tension, "carroca continua de desvio");
        }

        [Test]
        public void Plano_TensoesNaoSeSobrepoem()
        {
            var ch = Chart();
            var t = ch.obst.Where(o => o.tension).OrderBy(o => o.b).ToList();
            for (int i = 1; i < t.Count; i++) Assert.GreaterOrEqual(t[i].b - 5 - t[i - 1].b, 4, $"{t[i - 1].kind}@{t[i - 1].b} -> {t[i].kind}@{t[i].b}");   // FACIL (lead 5) + 4 livres
        }

        [Test]
        public void MusicaRala_SoPercussaoFica()
        {
            Assert.AreEqual(1f, HitDuck.TensionMul("alfaias", 1f), 1e-6);
            Assert.AreEqual(1f, HitDuck.TensionMul("caixas", 1f), 1e-6);
            Assert.AreEqual(HitDuck.TensionBase, HitDuck.TensionMul("base", 1f), 1e-6);
            foreach (var id in new[] { "guia", "coro", "sanfona8va", "boi", "agbe", "gongue" }) Assert.AreEqual(HitDuck.TensionRest, HitDuck.TensionMul(id, 1f), 1e-6, id);
            Assert.AreEqual(1f, HitDuck.TensionMul("guia", 0f), 1e-6, "sem tensao, nada muda");
            Assert.Less(HitDuck.TensionMul("guia", 0.5f), 1f); Assert.Greater(HitDuck.TensionMul("guia", 0.5f), HitDuck.TensionRest);
        }

        [Test]
        public void CameraLenta_RelogioVisual()
        {
            Assert.AreEqual(41.2, HitStop.SlowAfter(40, 3, 0.4f), 1e-5, "3 batidas a 0,4x = 1,2 batida de animacao");
            HitStop.Clear();
            Assert.IsFalse(HitStop.Slow); Assert.AreEqual(1f, HitStop.DtK);
            Assert.AreEqual(50.5, HitStop.Sb(50.5), 1e-9, "sem camera lenta o relogio e o real");
            HitStop.SetSlow(0.4f, 50.5);
            Assert.IsTrue(HitStop.Slow); Assert.AreEqual(0.4f, HitStop.DtK, 1e-6);
            HitStop.EndSlow();
            Assert.AreEqual(51.75, HitStop.Sb(51.75), 1e-9, "o snap devolve o relogio real");
            HitStop.Clear();
        }

        [Test]
        public void Multa_TensaoCustaMais()
        {
            Assert.Greater(CheckpointSystem.MultaTensao, CheckpointSystem.Multa);
            Assert.AreEqual(250, CheckpointSystem.MultaTensao);
        }
    }
}
