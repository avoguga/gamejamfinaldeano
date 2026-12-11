using System;
using System.Collections.Generic;

namespace LevantaBoi.Rhythm
{
    /// <summary>
    /// "A mao toca a melodia" (S.pitchAt do protoF): uma nota da toada perto do toque toca ela mesma (uma vez so);
    /// fora disso, um enchimento na escala que caminha para a proxima nota da melodia.
    /// </summary>
    public sealed class Melody
    {
        static readonly int[] Fig = { 1, 2, -1, 1, -2 };
        readonly SongDataSO song;
        readonly HashSet<long> played = new();
        readonly List<SongNote> tmp = new();
        readonly List<int> scale = new();
        int figI;
        public int LastPitch = 79;

        public Melody(SongDataSO song) { this.song = song; }

        static long Key(double b) => (long)Math.Round(b * 1000);

        public void ResetPlayed() => played.Clear();

        /// <summary>Checkpoint: reabre as notas com b >= beforeSb - 2.</summary>
        public void ResetPlayed(double beforeSb) => played.RemoveWhere(k => k >= Key(beforeSb - 2));

        public struct Pitch { public int m; public float dur; public bool note; }

        public Pitch PitchAt(double sb, bool filler = false)
        {
            var tune = song.TuneAt(sb) ?? song.tunes.Find(t => t.id == "PISA") ?? (song.tunes.Count > 0 ? song.tunes[0] : null);
            if (!filler)
            {
                song.NotesIn(sb - 0.13, sb + 0.13, tmp);
                foreach (var n in tmp)
                {
                    if (Math.Abs(n.b - sb) >= 0.13) continue;
                    if (played.Add(Key(n.b))) { LastPitch = n.m; return new Pitch { m = n.m, dur = n.dur, note = true }; }
                    break;
                }
            }
            ScaleList(tune, scale);
            if (scale.Count == 0) return new Pitch { m = LastPitch, dur = 0.5f };
            song.NotesIn(sb + 0.1, sb + 8, tmp);
            int i = Nearest(scale, LastPitch);
            int tgt = tmp.Count > 0 ? Nearest(scale, tmp[0].m) : i;
            if (Math.Abs(tgt - i) > 1) i += Math.Sign(tgt - i); else i = tgt + Fig[figI++ % 5];
            i = Math.Clamp(i, 0, scale.Count - 1);
            if (scale[i] == LastPitch) i = Math.Clamp(i + (i > 2 ? -1 : 1), 0, scale.Count - 1);
            LastPitch = scale[i];
            return new Pitch { m = scale[i], dur = 0.5f };
        }

        public static void ScaleList(TuneDef t, List<int> into)
        {
            into.Clear();
            if (t == null) return;
            for (int m = 62; m <= 93; m++) if (t.scale.Contains(((m - t.root) % 12 + 12) % 12)) into.Add(m);
        }

        static int Nearest(List<int> l, int m) { int bi = 0, bd = int.MaxValue; for (int i = 0; i < l.Count; i++) { int d = Math.Abs(l[i] - m); if (d < bd) { bd = d; bi = i; } } return bi; }
    }
}
