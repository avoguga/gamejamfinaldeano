using System;
using System.Collections.Generic;
using System.IO;
using LevantaBoi.Core;
using LevantaBoi.Rhythm;
using NUnit.Framework;
using UnityEngine;

namespace LevantaBoi.Tests
{
    public class TempoMapTests
    {
        static TempoMap Maracatu() => new(new[] { new TempoPoint(0, 100), new TempoPoint(96, 96), new TempoPoint(128, 108), new TempoPoint(192, 96) });

        [Test] public void SegundosNoPrimeiroTrecho() { var t = Maracatu(); Assert.AreEqual(0.6 * 16, t.SongToSec(16), 1e-9); }

        [Test] public void SegundosAtravessamTrocaDeAndamento()
        {
            var t = Maracatu();
            Assert.AreEqual(96 * 0.6 + 32 * 60.0 / 96 + 10 * 60.0 / 108, t.SongToSec(138), 1e-9);
        }

        [Test] public void IdaEVoltaBatem([Values(-4.0, 0.0, 15.75, 96.0, 127.9, 150.25, 300.0)] double sb)
        {
            var t = Maracatu();
            Assert.AreEqual(sb, t.SecToSong(t.SongToSec(sb)), 1e-9);
        }

        [Test] public void AntesDoZeroUsaPrimeiroAndamento() { Assert.AreEqual(-1.2, Maracatu().SongToSec(-2), 1e-9); }

        [Test] public void BpmESpb() { var t = Maracatu(); Assert.AreEqual(108, t.BpmAt(130)); Assert.AreEqual(0.625, t.SpbAt(100), 1e-12); }
    }

    public class SongTimelineTests
    {
        [Test] public void AncoraInicialMapeiaDsp()
        {
            var tl = new SongTimeline(new TempoMap(new[] { new TempoPoint(0, 120) }));
            tl.Reset(10, 0);
            Assert.AreEqual(4, tl.SbAt(12), 1e-9);
            Assert.AreEqual(12, tl.DspOf(4), 1e-9);
        }

        [Test] public void RewindCriaNovaTomadaSemMexerNoPassado()
        {
            var tl = new SongTimeline(new TempoMap(new[] { new TempoPoint(0, 120) }));
            tl.Reset(0, 0);
            tl.AddAnchor(20, 30);                 // em dsp 20 (sb 40) volta para sb 30
            Assert.AreEqual(38, tl.SbAt(19), 1e-9);
            Assert.AreEqual(30, tl.SbAt(20), 1e-9);
            Assert.AreEqual(32, tl.SbAt(21), 1e-9);
            Assert.AreEqual(21, tl.DspOf(32), 1e-9);
            Assert.AreEqual(19, tl.DspOfAt(38, 19), 1e-9);   // tomada antiga ainda consultavel
            Assert.AreEqual(2, tl.Take);
        }

        [Test] public void AncoraNoMesmoInstanteSubstitui()
        {
            var tl = new SongTimeline(new TempoMap(new[] { new TempoPoint(0, 120) }));
            tl.Reset(0, 0); tl.AddAnchor(5, 2); tl.AddAnchor(5, 4);
            Assert.AreEqual(2, tl.Take); Assert.AreEqual(4, tl.SbAt(5), 1e-9);
        }
    }

    public class TrackBeatMapTests
    {
        static readonly SpeedKey[] Speed = { new(0, 0, 0), new(14, 1, 2), new(100, 0, 2.5), new(126, 1, 2), new(192, 0, 0.01) };

        [Test] public void ParadoNoApitoAndaDepois()
        {
            var m = new TrackBeatMap(Speed, null);
            Assert.AreEqual(m.TB(0), m.TB(12), 1e-6);
            Assert.AreEqual(1, m.TB(40) - m.TB(39), 1e-3);
        }

        [Test] public void Monotonico()
        {
            var m = new TrackBeatMap(Speed, new[] { new SlowWindow(60, 2, 0.1) });
            double prev = double.NegativeInfinity;
            for (double sb = -16; sb < 480; sb += 0.1) { double tb = m.TB(sb); Assert.GreaterOrEqual(tb, prev - 1e-9); prev = tb; }
        }

        [Test] public void FocoDesaceleraOMundo()
        {
            var m = new TrackBeatMap(Speed, new[] { new SlowWindow(60, 2, 0.1) });
            Assert.AreEqual(0.1, m.TS(61), 1e-6);
            Assert.AreEqual(0.1, m.TB(62) - m.TB(61), 2e-3);
            Assert.AreEqual(1, m.TS(66), 1e-6);
            Assert.AreEqual(1, m.TS(59), 1e-6);
        }

        [Test] public void InversaDevolveSb([Values(20.0, 47.5, 61.3, 90.0)] double sb)
        {
            var m = new TrackBeatMap(Speed, new[] { new SlowWindow(60, 2, 0.1) });
            Assert.AreEqual(sb, m.SB(m.TB(sb)), 1e-3);
        }
    }

    public class JudgeTests
    {
        [Test] public void Janelas()
        {
            var w = JudgeWindows.Default;
            Assert.AreEqual(Judgement.Espelho, w.Judge(0.04));
            Assert.AreEqual(Judgement.Espelho, w.Judge(-0.045));
            Assert.AreEqual(Judgement.Bom, w.Judge(0.07));
            Assert.AreEqual(Judgement.Raspou, w.Judge(-0.13));
            Assert.AreEqual(Judgement.Miss, w.Judge(0.2));
        }

        [Test] public void BrincanteDobra() { Assert.AreEqual(Judgement.Espelho, JudgeWindows.Default.Scaled(2).Judge(0.08)); }

        [Test] public void Nomes() { Assert.AreEqual("ESPELHO!", JudgementText.Name(Judgement.Espelho)); Assert.AreEqual("XI...", JudgementText.Name(Judgement.Miss)); }
    }

    public class QuantizerTests
    {
        static double Sec(double sb) => sb * 0.5;      // 120 BPM

        [Test] public void AdiantadoCaiNaColcheia()
        {
            var (sb, err) = Quantizer.Quantize(9.9, Sec, Sec(9.9));
            Assert.AreEqual(10, sb); Assert.Less(err, 0);
        }

        [Test] public void AtrasadoPoucoAindaNaColcheia() { Assert.AreEqual(10, Quantizer.Quantize(10.1, Sec, Sec(10.1)).sb); }   // 50 ms

        [Test] public void AtrasadoMuitoVaiParaSemicolcheiaSeguinte() { Assert.AreEqual(10.25, Quantizer.Quantize(10.14, Sec, Sec(10.14)).sb); }   // 70 ms

        [Test] public void Minimo() { Assert.AreEqual(11, Quantizer.Quantize(10, Sec, Sec(10), 10.9).sb); }

        [Test] public void Grades() { Assert.AreEqual(12, Quantizer.NextBar(10.2)); Assert.AreEqual(10, Quantizer.NextBar(10)); Assert.AreEqual(10.5, Quantizer.NextGrid(10.3, 2)); }
    }

    public class DspClockTests
    {
        [Test] public void SuavizaSaltosENaoVoltaParaTras()
        {
            var c = new DspClock();
            double prev = double.NegativeInfinity, dsp = 100;
            for (int f = 0; f < 600; f++)
            {
                double real = f / 60.0;
                if (f % 3 == 0) dsp = 100 + Math.Floor(real / 0.0213) * 0.0213;   // dsp anda em blocos de ~21 ms
                double t = c.Update(dsp, real);
                Assert.GreaterOrEqual(t, prev); prev = t;
                if (f > 60) Assert.AreEqual(100 + real, t, 0.03);
            }
        }

        [Test] public void ConverteTempoReal()
        {
            var c = new DspClock(); c.Update(50, 10);
            Assert.AreEqual(50.5, c.RealToDsp(10.5), 1e-9);
        }
    }

    public class CalibrationTests
    {
        [Test] public void MedianaIgnoraForasDaCurva()
        {
            var s = new CalibrationSession();
            double[] e = { 0.3, -0.2, 0.031, 0.029, 0.030, 0.032, 0.028, 0.030, 0.25, 0.031 };
            for (int i = 0; i < e.Length; i++) s.AddTap(i + e[i], i);
            Assert.AreEqual(0.030, s.Result(), 0.002);
        }

        [Test] public void PoucosToquesDaNaN() { var s = new CalibrationSession(); s.AddTap(1, 1); Assert.IsNaN(s.Result()); }
    }

    public class MiniJsonTests
    {
        [Test] public void LeLiteralJs()
        {
            var o = MiniJson.Parse("{ a: 1, 'b': [1, 2.5, -3e1,], c: \"x\\\"y\", /* c */ d: true, e: null, // fim\n }").AsObj();
            Assert.AreEqual(1, o.Num("a"));
            Assert.AreEqual(-30, o.Get("b").AsList()[2].ToNum());
            Assert.AreEqual("x\"y", o.Str("c"));
            Assert.IsTrue(o.Bool("d"));
            Assert.IsNull(o.Get("e"));
        }
    }

    public class SongDataTests
    {
        static string GeneratedSong => Path.Combine(Application.dataPath, "_Project/Data/Gerado/song.json");

        static SongDataSO Load()
        {
            var so = ScriptableObject.CreateInstance<SongDataSO>();
            so.LoadJson(File.ReadAllText(GeneratedSong));
            return so;
        }

        [Test] public void CarregaMusicaDoProto()
        {
            if (!File.Exists(GeneratedSong)) Assert.Ignore("song.json gerado ausente");
            var s = Load();
            Assert.AreEqual(2, s.beatsPerBar);
            Assert.AreEqual(100, s.Tempo.BpmAt(20));
            Assert.AreEqual(96, s.Tempo.BpmAt(200));
            Assert.Greater(s.notes.Count, 100);
            Assert.AreEqual("rua", s.SectionAt(40).id);
            Assert.AreEqual("ABRE", s.TuneAt(20).id);
            for (int i = 1; i < s.notes.Count; i++) Assert.LessOrEqual(s.notes[i - 1].b, s.notes[i].b);
            UnityEngine.Object.DestroyImmediate(s);
        }

        [Test] public void MaoTocaANotaDaMelodiaUmaVez()
        {
            if (!File.Exists(GeneratedSong)) Assert.Ignore("song.json gerado ausente");
            var s = Load(); var mel = new Melody(s);
            var list = new List<SongNote>(); s.NotesIn(16, 17, list);
            Assert.IsNotEmpty(list);
            var p = mel.PitchAt(list[0].b + 0.05);
            Assert.IsTrue(p.note); Assert.AreEqual(list[0].m, p.m);
            var p2 = mel.PitchAt(list[0].b);
            Assert.IsFalse(p2.note);
            mel.ResetPlayed(list[0].b);
            Assert.IsTrue(mel.PitchAt(list[0].b).note);
            UnityEngine.Object.DestroyImmediate(s);
        }
    }
}
