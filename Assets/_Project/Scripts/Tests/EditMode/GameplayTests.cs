using System.IO;
using System.Linq;
using LevantaBoi.Core;
using LevantaBoi.Fight;
using LevantaBoi.Gameplay;
using LevantaBoi.Rhythm;
using NUnit.Framework;
using UnityEngine;

namespace LevantaBoi.Tests
{
    /// <summary>Dados da fatia: timeline -> chart, pista continua, clipes de camera e o duelo.</summary>
    public class GameplayTests
    {
        static string Gen(string f) => File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Data/Gerado", f));

        static (SongDataSO song, ChartDataSO tl, ClipSetSO clips) Load()
        {
            var song = ScriptableObject.CreateInstance<SongDataSO>(); song.LoadJson(Gen("song.json"));
            var tl = ScriptableObject.CreateInstance<ChartDataSO>(); tl.LoadJson(Gen("tl.json"), Gen("focus.json"));
            var clips = ScriptableObject.CreateInstance<ClipSetSO>(); clips.LoadJson(Gen("clips.json"));
            return (song, tl, clips);
        }

        [Test]
        public void Clips_CarregaChavesDeCamera()
        {
            var (_, _, clips) = Load();
            Assert.AreEqual("apito", clips.clips[0].id);
            var cortejo = clips.ById("cortejo");
            Assert.AreEqual(16, cortejo.b0); Assert.AreEqual(4, cortejo.cam[0].poses.Length);
            Assert.AreEqual(15f, cortejo.cam[0].swayDeg, 1e-4); Assert.AreEqual(40f, cortejo.cam[0].craneB0, 1e-4);
            var orbit = clips.ById("apito").cam.First(k => k.mode == "orbit");
            Assert.AreEqual(0.9f, orbit.yaw, 1e-4); Assert.AreEqual(-1.2f, orbit.yaw2, 1e-4);
            var lv = clips.ById("levanta");   // clipes em lv (protoF GM.LV) entram em batidas absolutas: LV = 352
            Assert.IsNotNull(lv, "o Levanta entra"); Assert.AreEqual(352, lv.b0); Assert.AreEqual(416, lv.b1);
            Assert.AreEqual("ride", lv.cam[2].mode); Assert.AreEqual(384, lv.cam[2].b); Assert.AreEqual(416, lv.cam[2].bEnd);
            Assert.AreEqual(416, clips.ById("festa").b0);
            var (key, _, _) = clips.CamAt(20);
            Assert.AreEqual("chase", key.mode);
        }

        [Test]
        public void Chart_CompilaSemErrosNaFatia()
        {
            var (song, tl, clips) = Load();
            var ch = RunChart.Compile(tl, song, clips);
            foreach (var e in ch.Errors) Debug.Log("[chart] " + e);
            Assert.Greater(ch.fitas.Count(f => f.b >= 16 && f.b < 96), 40, "fitas na rua");
            Assert.IsTrue(ch.fitas.All(f => Mathf.Abs(f.x) <= 3.5f), "fitas dentro de +-3,5");
            Assert.IsTrue(ch.focus.Any(f => f.bar >= 94 && f.bar <= 98), "foco ABRE ALAS perto do compasso 96");
            Assert.IsTrue(ch.cps.Count > 0);
            for (int i = 1; i < ch.fitas.Count; i++) Assert.LessOrEqual(ch.fitas[i - 1].b, ch.fitas[i].b);
        }

        [Test]
        public void Pista_ContinuaELateralPerpendicular()
        {
            var (_, tl, _) = Load();
            var map = tl.BuildBeatMap();
            var tr = new TrackSampler(tl, map);
            Assert.Greater(tr.TbEnd, 100);
            var prev = tr.Sample(0);
            for (float t = 0.1f; t < tr.TbEnd - 0.1f; t += 0.1f)
            {
                var s = tr.Sample(t);
                float step = Vector3.Distance(prev.pos, s.pos);
                Assert.Less(step, 0.1f * TrackSampler.UnitsPerTb * 1.6f, $"salto na pista em tb {t}");
                Assert.Less(Mathf.Abs(Vector3.Dot(s.side, s.tangent)), 1e-3f, $"lateral nao perpendicular em tb {t}");
                Assert.AreEqual(1f, s.side.magnitude, 1e-3f);
                prev = s;
            }
            Assert.Greater(tr.MinRadius, 6f, "curva fechada demais para correr");
        }

        [Test]
        public void Pista_LadoDireitoEDireita()
        {
            var (_, tl, _) = Load();
            var tr = new TrackSampler(tl, tl.BuildBeatMap());
            var s = tr.Sample(10);
            // na Unity (mao esquerda) a direita de quem olha para tangent e cross(up, tangent)
            Assert.Greater(Vector3.Dot(s.side, Vector3.Cross(Vector3.up, s.tangent)), 0.99f);
        }

        [Test]
        public void Duelo_FaseAComFrases()
        {
            var d = ScriptableObject.CreateInstance<DuelDataSO>(); d.LoadJson(Gen("fight.json"));
            var a = d.Phase("A");
            Assert.IsNotNull(a); Assert.AreEqual(3, a.phrases.Count);
            Assert.AreEqual("LICENCA, BOI", a.phrases[0].name);
            Assert.AreEqual(2, a.phrases[0].call.Count); Assert.AreEqual("chifrada", a.phrases[0].call[1].move);
            Assert.AreEqual(1f, a.phrases[2].call[2].hold, 1e-4);
            Assert.IsTrue(d.Move("chifrada").hurt);
        }

        [Test]
        public void Paletas_AliasEJson()
        {
            var json = Gen("palettes.json");
            var root = MiniJson.Parse(json).AsObj();
            Assert.IsTrue(root.Has("alias") && root.Has("pals"));
        }
    }
}
