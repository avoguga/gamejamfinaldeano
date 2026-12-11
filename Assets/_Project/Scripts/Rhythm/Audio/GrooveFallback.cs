using System;
using System.Collections.Generic;
using UnityEngine;

namespace LevantaBoi.Rhythm
{
    /// <summary>
    /// Groove provisorio enquanto os stems nao chegam: zabumba nos tempos, ganza nas colcheias, gongue no 1 do compasso
    /// e a toada inteira (guia baixinha) no dedilhado sintetico. Some sozinho se o SongConductor tiver stems.
    /// </summary>
    public sealed class GrooveFallback : MonoBehaviour
    {
        [SerializeField] SfxBankSO sfx;
        [SerializeField] NoteBankSO notes;
        [Range(0, 1)] public float guideVolume = 0.22f, percVolume = 0.5f;
        readonly List<SongNote> tmp = new();
        AudioScheduler sched; SongConductor cond;

        void Start()
        {
            sched = LevantaBoi.Core.Services.Get<AudioScheduler>(); cond = LevantaBoi.Core.Services.Get<SongConductor>();
            bool hasStems = false; if (cond && cond.Song) foreach (var s in cond.Song.stems) if (s.clip) hasStems = true;
            if (hasStems || !sched) { enabled = false; return; }
            sched.OnGrid += Grid;
        }

        void OnDestroy() { if (sched) sched.OnGrid -= Grid; }

        public bool Mute;

        void Grid(double sb, double dsp)
        {
            if (Mute || !enabled || sb < 0) return;
            var song = cond.Song;
            var sec = song.SectionAt(sb);
            bool stop = sb >= 448;
            if (stop) return;
            double fr = ((sb % 2) + 2) % 2;
            if (sb >= 4)
            {
                if (fr == 0) sched.PlayAt(sfx.Get("alfaia").clip, dsp, percVolume);
                if (fr == 1 || fr == 1.5) sched.PlayAt(sfx.Get("zab").clip, dsp, percVolume * 0.9f);
                if (Math.Abs(sb % 0.5) < 1e-6) sched.PlayAt(sfx.Get("ganza").clip, dsp, percVolume * (sb % 1 == 0 ? 0.35f : 0.55f));
                if (fr == 0 || fr == 0.75 || fr == 1.5) sched.PlayAt(sfx.Get("gongue").clip, dsp, percVolume * 0.35f, fr == 0 ? 1f : 1.33f);
            }
            song.NotesIn(sb - 1e-4, sb + 0.25 - 1e-4, tmp);
            foreach (var n in tmp)
            {
                var (clip, pitch) = notes.Get(n.m);
                double at = dsp + (n.b - sb) * cond.SpbAt(sb);
                sched.PlayAt(clip, at, guideVolume * (n.who == 'P' ? 1f : 0.7f), pitch, AudioScheduler.Bus.Sfx);
            }
        }
    }
}
