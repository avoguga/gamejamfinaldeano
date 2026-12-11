using LevantaBoi.Rhythm;
using NUnit.Framework;
using UnityEngine;

namespace LevantaBoi.Tests
{
    /// <summary>Envelope do duck por toque (passe de mix do AUDIO; mesmos valores do protoF: -3 dB / -6 dB no FEVER, 50 ms, volta em 120 ms).</summary>
    public class HitDuckTests
    {
        const double Hit = 10.0, Hold = 0.05, Rel = 0.12;

        [Test] public void FormaDoEnvelope()
        {
            var e = new HitDuckEnvelope(); e.Add(Hit, 0.7f, Hold, Rel);
            Assert.AreEqual(1f, e.Gain(Hit - 0.05), 1e-6, "antes do toque nao mexe");
            Assert.AreEqual(1f, e.Gain(Hit - HitDuckEnvelope.Pre), 1e-6, "comeca 4 ms antes");
            float mid = e.Gain(Hit - HitDuckEnvelope.Pre + HitDuckEnvelope.Attack * 0.5);
            Assert.AreEqual(0.85f, mid, 1e-3, "ataque linear de 10 ms");
            double holdStart = Hit - HitDuckEnvelope.Pre + HitDuckEnvelope.Attack;
            Assert.AreEqual(0.7f, e.Gain(holdStart + 0.001), 1e-4, "fundo = k");
            Assert.AreEqual(0.7f, e.Gain(holdStart + Hold - 0.001), 1e-4, "segura 50 ms");
            double relStart = holdStart + Hold;
            float oneTau = e.Gain(relStart + Rel / 3);
            Assert.AreEqual(1 - 0.3f * Mathf.Exp(-1), oneTau, 1e-3, "volta exponencial, constante rel/3 (setTargetAtTime)");
            Assert.Greater(e.Gain(relStart + Rel), 0.98f, "em 120 ms ja voltou (> -0,2 dB)");
        }

        [Test] public void ProfundidadeEmDb()
        {
            Assert.AreEqual(-3.1f, 20 * Mathf.Log10(0.7f), 0.1f);
            Assert.AreEqual(-6.0f, 20 * Mathf.Log10(0.5f), 0.1f);
        }

        [Test] public void ToquesSobrepostosValeOMenorEDescarta()
        {
            var e = new HitDuckEnvelope();
            e.Add(Hit, 0.7f, Hold, Rel); e.Add(Hit + 0.03, 0.5f, Hold, Rel);
            Assert.AreEqual(0.5f, e.Gain(Hit + 0.05), 1e-4, "o toque mais fundo manda");
            Assert.AreEqual(2, e.Active);
            e.Gain(Hit + 5); Assert.AreEqual(0, e.Active, "toques velhos saem da lista");
            Assert.AreEqual(1f, e.Gain(Hit + 5), 1e-6);
        }

        [Test] public void ComponenteFeverEMeiaProfundidade()
        {
            var go = new GameObject("hd"); var hd = go.AddComponent<HitDuck>();
            try
            {
                Assert.AreEqual(0.7f, hd.DepthFor("caixas"), 1e-6);
                Assert.AreEqual(0.85f, hd.DepthFor("base"), 1e-6, "base/coro: metade da queda");
                Assert.AreEqual(1f, hd.DepthFor("alfaias"), 1e-6, "alfaias nao abaixam");
                hd.SetFever(true);
                Assert.AreEqual(0.5f, hd.DepthFor("gongue"), 1e-6, "FEVER -6 dB");
                hd.Hit(Hit);   // sem SongConductor: spb padrao 0,6 s
                Assert.AreEqual(0.5f, hd.Envelope("caixas").Gain(Hit + 0.03), 1e-4);
                Assert.AreEqual(0.75f, hd.Envelope("coro").Gain(Hit + 0.03), 1e-4);
                Assert.AreEqual(0.32f, hd.Envelope(HitDuck.Octave).Gain(Hit + 0.2), 1e-4, "sanfona 8va segura meia batida");
                Assert.Greater(hd.Envelope(HitDuck.Octave).Gain(Hit + 1.5), 0.99f);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
