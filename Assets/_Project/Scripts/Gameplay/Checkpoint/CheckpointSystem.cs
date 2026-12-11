using System;
using System.Collections.Generic;
using LevantaBoi.Core;
using UnityEngine;

namespace LevantaBoi.Gameplay
{
    /// <summary>
    /// Checkpoints, "deu errado" e rebobinar (porte de js/game/checkpoint.js, V3/V4): a falha e um soluco de ~1 s.
    /// A musica nunca para: o maestro ganha uma ancora nova (SeekAt) ~0,65 s depois da falha apontando para o cp; nesse
    /// meio tempo o mundo rebobina (tb interpola ate o cp) e o folego volta cheio no tempo 1.
    /// </summary>
    public sealed class CheckpointSystem
    {
        public sealed class Snapshot
        {
            public string id; public double sb; public string kind;
            public GameState st;
            public ItemState[] fitas; public (ItemState s, float x, bool hasX, bool struck, bool jumped)[] obst;
        }

        public sealed class Rewind { public Snapshot snap; public double sbTarget, dsp0, dsp1; public float tbFrom, tbTo; }

        readonly GameContext g;
        public readonly List<CpDef> list = new();
        readonly Dictionary<string, Snapshot> snaps = new();
        string last;
        public Rewind Rw { get; private set; }
        public float? TbOverride { get; private set; }
        public Func<double, GamePhase> playModeFor;
        public Action<double> onRestore;
        public readonly Dictionary<string, int> cpFails = new();

        public CheckpointSystem(GameContext ctx) { g = ctx; }

        /// <summary>Batidas de contagem depois do rebobinar (REV_UX P0-6: pelo menos 1).</summary>
        public double CountInBeats = 1;

        public void Build(IEnumerable<CpDef> extra = null)
        {
            list.Clear(); list.AddRange(g.chart.cps);
            if (extra != null) list.AddRange(extra);
            list.Sort((a, b) => a.b.CompareTo(b.b));
            snaps.Clear(); last = null;
        }

        public Snapshot Take(CpDef cp)
        {
            var ch = g.chart;
            var s = new Snapshot { id = cp.id, sb = cp.b, kind = cp.kind, st = g.st.Clone() };
            s.fitas = new ItemState[ch.fitas.Count];
            for (int i = 0; i < ch.fitas.Count; i++) s.fitas[i] = ch.fitas[i].b < cp.b ? ch.fitas[i].state : ItemState.None;
            s.obst = new (ItemState, float, bool, bool, bool)[ch.obst.Count];
            for (int i = 0; i < ch.obst.Count; i++) { var o = ch.obst[i]; s.obst[i] = o.b < cp.b ? (o.state, o.x, o.hasX, o.struck, o.jumped) : (ItemState.None, o.x, o.kind != "cesto", false, false); }
            snaps[cp.id] = s; last = cp.id;
            return s;
        }

        public void TakeStart(double sb) { var s = Take(new CpDef { id = "__start", b = sb, kind = "run" }); snaps["__start"] = s; }

        public void Update(double sb)
        {
            var m = g.Mode; if (m != GamePhase.Run && m != GamePhase.Fight && m != GamePhase.Focus) return;
            foreach (var cp in list)
                if (!snaps.ContainsKey(cp.id) && sb >= cp.b && sb - cp.b < 1.5 && cp.b > g.st.startSb - 0.01)
                {
                    Take(cp);
                    g.events.RaiseCpReached(new CheckpointEvent { id = cp.id, sb = cp.b });
                }
        }

        void Restore(Snapshot s, double sbT)
        {
            var ch = g.chart; int fol = g.st.folego;
            g.st = s.st.Clone();
            g.st.folego = Math.Min(fol, g.st.folegoMax); g.st.x = 0; g.st.v = 0; g.st.jumpT0 = double.NaN; g.st.chain = 0; g.st.mult = 1; g.st.lastStrikeSb = -99;
            for (int i = 0; i < ch.fitas.Count; i++) { var f = ch.fitas[i]; f.sched = false; f.state = f.b < sbT ? (f.b < s.sb ? s.fitas[i] : ItemState.Skip) : ItemState.None; if (f.b < sbT && f.state == ItemState.None) f.state = ItemState.Skip; }
            for (int i = 0; i < ch.obst.Count; i++)
            {
                var o = ch.obst[i]; var so = s.obst[i];
                bool before = o.b < s.sb;
                o.struck = before && so.struck; o.jumped = before && so.jumped;
                o.state = o.b < sbT ? (before ? so.s : ItemState.Skip) : ItemState.None;
                if (o.b < sbT && o.state == ItemState.None) o.state = ItemState.Skip;
                if (o.kind == "cesto") { o.hasX = before && so.hasX; o.x = so.x; }
            }
            g.melody.ResetPlayed(sbT - 4);
            onRestore?.Invoke(sbT);
        }

        // ------------------------------------------------------------ "deu errado"
        public void Fail(string reason)
        {
            var m = g.Mode; if (m == GamePhase.Rewind || m == GamePhase.CountIn || m == GamePhase.Transition || m == GamePhase.Results) return;
            double sbF = g.SbNow;
            var snap = last != null && snaps.TryGetValue(last, out var sp) ? sp : snaps.GetValueOrDefault("__start");
            if (snap == null) return;
            cpFails[snap.id] = cpFails.GetValueOrDefault(snap.id) + 1;
            g.st.fails++; g.st.rewinds++;
            g.events.RaiseCpFail(new CheckpointEvent { id = snap.id, reason = reason, sb = sbF, targetSb = snap.sb });
            if (g.st.rewinds == 1) g.Caption(snap.kind == "fight" ? "VOLTA A RODA!" : "PAROU POR QUE?");
            double now = AudioSettings.dspTime;
            g.Sfx("apito", now + 0.02, 0.5f); g.Sfx("apito", now + 0.2, 0.5f);
            g.tonho?.SetMove("sentado", sbF, 4);
            Begin(snap, snap.sb, now);
        }

        void Begin(Snapshot snap, double sbTarget, double now)
        {
            float tbFrom = (float)g.beatMap.TB(g.SbNow);
            g.ClearTimed();
            Restore(snap, sbTarget);
            // a musica volta 1 batida ANTES do checkpoint: essa batida e a contagem ("UM"), o jogo retoma no checkpoint
            double dsp1 = now + 0.65;
            double sbSeek = sbTarget - CountInBeats;
            g.cond.SeekAt(dsp1, sbSeek);
            double spb = g.Spb(sbSeek);
            g.Sfx("prato", now + 0.02, 0.25f, 0.6f);
            g.Sfx("rufo", Math.Max(now + 0.25, dsp1 - spb), 0.6f);
            g.Sfx("zab", dsp1, 0.9f);
            g.Sfx("zab", dsp1 + spb * CountInBeats, 0.9f, 1.12f);
            Rw = new Rewind { snap = snap, sbTarget = sbTarget, dsp0 = now, dsp1 = dsp1, tbFrom = tbFrom, tbTo = (float)g.beatMap.TB(sbSeek) };
            g.events.RaiseCpRewind(new CheckpointEvent { id = snap.id, sb = g.SbNow, targetSb = sbTarget, dsp = dsp1, offerSkip = cpFails[snap.id] >= (g.cond.Latency.brincante ? 1 : 3) });
            g.setMode(GamePhase.Rewind);
        }

        /// <summary>Chamar por quadro durante Rewind/CountIn.</summary>
        public void TickRewind()
        {
            var rw = Rw; if (rw == null) return;
            double now = g.cond.DspNow;
            if (g.Mode == GamePhase.Rewind)
            {
                float k = Mathf.Clamp01((float)((now - rw.dsp0) / Math.Max(0.05, rw.dsp1 - rw.dsp0)));
                float e = k < 0.5f ? 4 * k * k * k : 1 - Mathf.Pow(-2 * k + 2, 3) / 2;
                TbOverride = Mathf.Lerp(rw.tbFrom, rw.tbTo, e);
                if (now >= rw.dsp1) { TbOverride = null; g.st.folego = g.st.folegoMax; g.PublishScore(); g.setMode(GamePhase.CountIn); }
            }
            else if (g.Mode == GamePhase.CountIn)
            {
                TbOverride = null;
                // so depois que o OUVIDO passou o inicio do take novo: antes disso o sb ainda e o do take velho
                if (g.Heard >= rw.dsp1 && g.SbNow >= rw.sbTarget - 1e-4)
                {
                    g.events.RaiseCpResume(new CheckpointEvent { id = rw.snap.id, sb = g.SbNow });
                    Rw = null;
                    g.setMode(playModeFor(g.SbNow));
                }
            }
        }

        public void ClearRewind() { Rw = null; TbOverride = null; }
    }
}
