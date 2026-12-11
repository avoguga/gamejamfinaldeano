using System.Linq;
using LevantaBoi.Rhythm;
using NUnit.Framework;
using UnityEngine;

namespace LevantaBoi.Tests
{
    public class FeelAudioTests
    {
        [Test]
        public void BaqueDoErroFechaEReabre()
        {
            var f = new FeelFilterEnvelope();
            f.Thud(10.0, 800f, 0.02, 0.25);
            Assert.AreEqual(FeelFilterEnvelope.Open, f.Cutoff(9.99), 1f, "antes do erro: aberto");
            Assert.AreEqual(800f, f.Cutoff(10.02), 1f, "fecha em 20 ms");
            float mid = f.Cutoff(10.145);
            Assert.That(mid, Is.GreaterThan(800f).And.LessThan(FeelFilterEnvelope.Open), "soltando");
            Assert.AreEqual(FeelFilterEnvelope.Open, f.Cutoff(10.3), 1f, "aberto de novo em 250 ms");
            Assert.IsFalse(f.Active, "forma vencida sai da lista");
        }

        [Test]
        public void ValeOMenorCorte()
        {
            var f = new FeelFilterEnvelope();
            f.OpenTo(0, 2, 1200f);
            f.Thud(1.0, 500f, 0.02, 0.4);
            Assert.AreEqual(1200f, f.Cutoff(0.001), 2f);
            Assert.AreEqual(500f, f.Cutoff(1.02), 1f, "o erro manda sobre a abertura");
            Assert.AreEqual(FeelFilterEnvelope.Open, f.Cutoff(2.5), 1f);
        }

        [Test]
        public void FeverAbreAteODropEQuedaReabre()
        {
            var f = new FeelFilterEnvelope();
            f.OpenTo(5.0, 6.2, 1200f);
            Assert.That(f.Cutoff(5.6), Is.GreaterThan(1200f).And.LessThan(FeelFilterEnvelope.Open));
            Assert.AreEqual(FeelFilterEnvelope.Open, f.Cutoff(6.2), 1f);
            f.Fall(8.0, 1200f, 0.5, 0.3);
            Assert.AreEqual(1200f, f.Cutoff(8.5), 2f);
            Assert.AreEqual(FeelFilterEnvelope.Open, f.Cutoff(8.81), 1f);
        }

        [Test]
        public void DropNaProximaLinhaDeCompasso()
        {
            Assert.AreEqual(34.0, FeelAudio.DropSb(32.4), 1e-9);
            Assert.AreEqual(36.0, FeelAudio.DropSb(33.75), 1e-9, "menos de meia batida: o compasso seguinte");
            Assert.AreEqual(34.0, FeelAudio.DropSb(32.0), 1e-9, "em cima da linha: a proxima");
        }

        [Test]
        public void WebViraQuedaDeVolume()
        {
            Assert.AreEqual(1f, FeelFilterEnvelope.WebMul(FeelFilterEnvelope.Open), 1e-6);
            float g800 = FeelFilterEnvelope.WebMul(800f);
            Assert.That(20 * Mathf.Log10(g800), Is.InRange(-7.5f, -4.5f), "800 Hz ~ -6 dB");
            Assert.That(FeelFilterEnvelope.WebMul(50f), Is.GreaterThanOrEqualTo(0.4f));
        }

        [Test]
        public void PovoUsaOQueOBancoTem()
        {
            var nada = FeelAudio.CheerPlan(FeelAudio.Swell.Big, _ => false);
            Assert.IsFalse(nada.Any(l => l.id == "aplauso" || l.id == "ee" || l.id == "ee_forte"), "sem os WAV: palmas + ee_fraco");
            Assert.IsTrue(nada.Any(l => l.id == "palma"));
            var tudo = FeelAudio.CheerPlan(FeelAudio.Swell.Big, _ => true);
            Assert.IsTrue(tudo.Any(l => l.id == "ee_forte") && tudo.Any(l => l.id == "aplauso"));
            float Sum(FeelAudio.Swell s) => FeelAudio.CheerPlan(s, _ => true).Sum(l => l.vol);
            Assert.That(Sum(FeelAudio.Swell.Small), Is.LessThan(Sum(FeelAudio.Swell.Medium)));
            Assert.That(Sum(FeelAudio.Swell.Medium), Is.LessThan(Sum(FeelAudio.Swell.Big)));
        }

        [Test]
        public void DanoEMaisForteQueErro()
        {
            var fraco = FeelAudio.ThudPlan(false); var forte = FeelAudio.ThudPlan(true);
            Assert.That(forte.Sum(l => l.vol), Is.GreaterThan(fraco.Sum(l => l.vol)));
            Assert.IsTrue(forte.All(l => l.pitch < 1f) && fraco.All(l => l.pitch < 1f), "grave");
        }

        [Test]
        public void ResultadosSemCenaNaoQuebram()
        {
            Assert.DoesNotThrow(() => { FeelAudio.ResultsTick(3); FeelAudio.ResultsStar(1); FeelAudio.ResultsStamp(); });
        }
    }
}
