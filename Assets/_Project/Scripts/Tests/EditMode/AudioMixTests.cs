using LevantaBoi.Rhythm;
using NUnit.Framework;
using UnityEngine;

namespace LevantaBoi.Tests
{
    public class MasterLimiterTests
    {
        [Test] public void TetoEMakeup()
        {
            var go = new GameObject("lim"); go.AddComponent<AudioListener>();
            var lim = go.AddComponent<MasterLimiter>(); lim.makeupDb = 7; lim.ceilingDb = -1; lim.Refresh();
            const int rate = 48000, n = 4800;
            float ceil = Mathf.Pow(10, -1 / 20f), maxOut = 0, maxQuiet = 0;
            for (int blk = 0; blk < 20; blk++)
            {
                var d = new float[n * 2];
                for (int i = 0; i < n; i++)
                {
                    float t = (blk * n + i) / (float)rate;
                    float amp = blk < 10 ? 0.9f : 0.1f;   // alto (forca limitar), depois baixo (passa com +7 dB)
                    d[i * 2] = d[i * 2 + 1] = amp * Mathf.Sin(t * 2 * Mathf.PI * 220);
                }
                lim.Process(d, 2, rate);
                foreach (var x in d) { float a = Mathf.Abs(x); if (blk < 10) maxOut = Mathf.Max(maxOut, a); else if (blk > 14) maxQuiet = Mathf.Max(maxQuiet, a); }
            }
            Object.DestroyImmediate(go);
            Assert.LessOrEqual(maxOut, ceil + 1e-4f, "passou do teto");
            Assert.Greater(maxOut, ceil * 0.95f, "limitou demais");
            Assert.AreEqual(0.1f * Mathf.Pow(10, 7 / 20f), maxQuiet, 0.01f, "makeup errado no trecho baixo");
        }

        [Test] public void CamadasDaCorrente()
        {
            var s = ScriptableObject.CreateInstance<SongDataSO>();
            s.LoadJson(@"{""beatsPerBar"":2,""plan"":[{""b"":0,""bpm"":100}],""sections"":[{""id"":""apito"",""b0"":0,""b1"":16},{""id"":""rua"",""b0"":16,""b1"":96}],
""stems"":[{""id"":""base"",""file"":""a.wav""},{""id"":""agbe"",""file"":""b.wav"",""chainMin"":8,""chainSections"":[""rua""]},{""id"":""coroFever"",""file"":""c.wav"",""fever"":true}]}");
            Assert.AreEqual(3, s.stems.Count);
            Assert.IsFalse(s.stems[0].IsLayer);
            Assert.AreEqual(8, s.stems[1].chainMin); CollectionAssert.AreEqual(new[] { "rua" }, s.stems[1].chainSections);
            Assert.IsTrue(s.stems[2].fever && s.stems[2].IsLayer);
            Object.DestroyImmediate(s);
        }
    }
}
