using System.Collections.Generic;

namespace LevantaBoi.Rhythm
{
    /// <summary>
    /// Liga a musica ao relogio de audio (dspTime) por ancoras {dsp, sb} que so crescem. Um rewind nunca mexe no
    /// passado: ganha uma ancora nova no futuro (G = proxima linha de compasso) apontando para cp.sb - 2 (B2 §5.3).
    /// </summary>
    public sealed class SongTimeline
    {
        public struct Anchor { public double dsp, sb; }

        public TempoMap Tempo { get; private set; }
        readonly List<Anchor> anchors = new();
        public IReadOnlyList<Anchor> Anchors => anchors;
        public int Take => anchors.Count;

        public SongTimeline(TempoMap tempo) { Tempo = tempo; }

        public void Reset(double dsp, double sb) { anchors.Clear(); anchors.Add(new Anchor { dsp = dsp, sb = sb }); }

        /// <summary>A partir de dsp, a musica passa a estar em sb. Descarta ancoras com dsp >= este.</summary>
        public void AddAnchor(double dsp, double sb)
        {
            for (int i = anchors.Count - 1; i >= 0; i--) if (anchors[i].dsp >= dsp) anchors.RemoveAt(i);
            anchors.Add(new Anchor { dsp = dsp, sb = sb });
        }

        /// <summary>Empurra todas as ancoras d segundos de dsp (pausa em que o dsp andou: a musica retoma do mesmo ponto).</summary>
        public void Shift(double d) { for (int i = 0; i < anchors.Count; i++) { var a = anchors[i]; a.dsp += d; anchors[i] = a; } }

        public Anchor Last => anchors.Count > 0 ? anchors[anchors.Count - 1] : new Anchor();

        Anchor AnchorAtDsp(double dsp)
        {
            var a = anchors.Count > 0 ? anchors[0] : new Anchor();
            for (int i = 1; i < anchors.Count; i++) { if (anchors[i].dsp <= dsp) a = anchors[i]; else break; }
            return a;
        }

        /// <summary>Batida da musica que soa no instante dsp.</summary>
        public double SbAt(double dsp)
        {
            var a = AnchorAtDsp(dsp);
            return Tempo.SecToSong(Tempo.SongToSec(a.sb) + (dsp - a.dsp));
        }

        /// <summary>Instante dsp de sb na tomada atual (ultima ancora).</summary>
        public double DspOf(double sb) => DspOf(sb, Last);

        public double DspOf(double sb, Anchor a) => a.dsp + Tempo.SongToSec(sb) - Tempo.SongToSec(a.sb);

        /// <summary>Instante dsp de sb na tomada que estava valendo no instante dspRef (para a ponte em fase).</summary>
        public double DspOfAt(double sb, double dspRef) => DspOf(sb, AnchorAtDsp(dspRef));
    }
}
