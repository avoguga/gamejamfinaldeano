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

        public sealed class Rewind { public Snapshot snap; public double sbTarget, dsp0, dsp1; public float tbFrom, tbTo; public bool skipOffer, skipping, carry, carried; public int fails; public string reason; }

        readonly GameContext g;
        public readonly List<CpDef> list = new();
        readonly Dictionary<string, Snapshot> snaps = new();
        string last;
        public Rewind Rw { get; private set; }
        public float? TbOverride { get; private set; }
        public Func<double, GamePhase> playModeFor;
        public Action<double> onRestore;
        public readonly Dictionary<string, int> cpFails = new();
        /// <summary>Fim do proximo foco/frase ainda nao feito a partir de sb (para o "deixa passar"); null = sb + 8.</summary>
        public Func<double, double?> focusEndAfter;
        /// <summary>Marca como pulados os focos em [sb0, sb1).</summary>
        public Action<double, double> markFocusSkipped;
        /// <summary>O povo carregou o trecho (medalha do clipe limitada).</summary>
        public Action<double> onCarried;
        public string Last => last;

        /// <summary>V4 (REV_GAMEPLAY C1): 2 falhas no cp = janelas x1,5; 3 = foco simplificado e x2; 5 = o povo carrega.</summary>
        public int AssistLevel { get { if (!GameOptions.Assist) return 0; int f = assistKey != null && g.SbNow < assistUntil ? itemFails.GetValueOrDefault(assistKey) : 0; return f >= 3 ? 2 : f >= 2 ? 1 : 0; } }

        // ------------------------------------------------------------ Rodada 4: rebobinar curto (estilo Sayonara), sem folego
        /// <summary>Retratos a cada 2 tempos (tempo forte) para voltar 2-4 batidas antes do item que falhou.</summary>
        readonly SortedList<double, Snapshot> micro = new();
        public readonly Dictionary<string, int> itemFails = new();
        string assistKey; double assistUntil;
        public const int Multa = 100;
        /// <summary>Rodada 5: errar um momento de tensao custa mais (aviso de 4 batidas, momento maior) e volta a contagem inteira.</summary>
        public const int MultaTensao = 250;
        public int MultaOf(string key) => key != null && g.tensionKeys.Contains(key) ? MultaTensao : Multa;
        /// <summary>Rebobinadas no mesmo item ate o "mestre deixa passar" automatico (AJUDA AUTOMATICA ligada). FACIL: 2.</summary>
        public int PassAfter => g.Facil ? 2 : GameOptions.Assist ? 4 : int.MaxValue;

        /// <summary>
        /// Erro critico (bateu no obstaculo / golpe do Boi): volta ao retrato de 2 tempos mais recente que fique pelo menos CueLead
        /// batidas antes do item (a marca do item reaparece), em ~0,35 s, com 1 batida de contagem. Multa de 100 pontos, corrente zerada.
        /// Na PassAfter-esima vez no mesmo item: nao volta; o mestre deixa passar (secao no maximo BRONZE).
        /// </summary>
        public void Critical(string reason, double itemSb, string key)
        {
            var m = g.Mode; if (m == GamePhase.Rewind || m == GamePhase.CountIn || m == GamePhase.Transition || m == GamePhase.Results) return;
            int n = itemFails[key] = itemFails.GetValueOrDefault(key) + 1;
            assistKey = key; assistUntil = itemSb + 1;
            g.st.chain = 0; g.st.mult = 1;
            if (n >= PassAfter)
            {   // o mestre deixa passar: segue sem voltar
                g.st.skipped++; onCarried?.Invoke(itemSb);   // legenda "O POVO CARREGOU" (diretor)
                g.events.RaiseCpSkip(new CheckpointEvent { id = key, sb = g.SbNow, targetSb = g.SbNow, carried = true, reason = reason });
                g.PublishScore(); return;
            }
            bool tension = key != null && g.tensionKeys.Contains(key);
            double want = itemSb - (tension ? g.TensionLead : g.CueLead); Snapshot snap = null;   // tensao: a contagem inteira passa de novo
            for (int i = micro.Count - 1; i >= 0; i--) if (micro.Keys[i] <= want + 1e-6) { snap = micro.Values[i]; break; }
            snap ??= snaps.GetValueOrDefault("__start");
            if (snap == null) return;
            g.st.fails++; g.st.rewinds++;
            g.events.RaiseCpFail(new CheckpointEvent { id = key, reason = reason, sb = g.SbNow, targetSb = snap.sb, fails = n });
            lastReason = reason;
            double now = AudioSettings.dspTime;
            g.Sfx("apito", now + 0.02, 0.45f);
            g.tonho?.SetMove("tropeco", g.SbNow, 1);
            Begin(snap, snap.sb, now, false, null, true);
            g.st.score = Math.Max(0, g.st.score - MultaOf(key)); g.PublishScore();
        }

        void TakeMicro(double k)
        {
            if (micro.ContainsKey(k)) return;
            var keep = last; var s = Take(new CpDef { id = "__m" + k, b = k, kind = "micro" }); snaps.Remove(s.id); last = keep;
            micro[k] = s;
            while (micro.Count > 24) micro.RemoveAt(0);
        }
        /// <summary>Retratos depois de sb ficam invalidos (o futuro mudou).</summary>
        void DropMicroAfter(double sb) { for (int i = micro.Count - 1; i >= 0; i--) if (micro.Keys[i] > sb + 1e-6) micro.RemoveAt(i); }

        public CheckpointSystem(GameContext ctx) { g = ctx; }

        /// <summary>Batidas de contagem depois do rebobinar (REV_UX P0-6: pelo menos 1).</summary>
        public double CountInBeats = 1;

        public void Build(IEnumerable<CpDef> extra = null)
        {
            list.Clear(); list.AddRange(g.chart.cps);
            if (extra != null) list.AddRange(extra);
            list.Sort((a, b) => a.b.CompareTo(b.b));
            snaps.Clear(); last = null; micro.Clear(); itemFails.Clear(); assistKey = null;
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
            double k2 = Math.Floor(sb / 2) * 2;
            if (sb - k2 < 0.5 && k2 >= g.st.startSb - 0.01) TakeMicro(k2);   // retrato no tempo forte (a cada 2 tempos)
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
            g.st.fever = false;
            g.st.folego = Math.Min(fol, g.st.folegoMax); g.st.x = 0; g.st.v = 0; g.st.jumpT0 = double.NaN; g.st.chain = 0; g.st.mult = 1; g.st.lastStrikeSb = -99;
            for (int i = 0; i < ch.fitas.Count; i++) { var f = ch.fitas[i]; f.sched = false; f.state = f.b < sbT ? (f.b < s.sb ? s.fitas[i] : ItemState.Skip) : ItemState.None; if (f.b < sbT && f.state == ItemState.None) f.state = ItemState.Skip; }
            for (int i = 0; i < ch.obst.Count; i++)
            {
                var o = ch.obst[i]; var so = s.obst[i];
                bool before = o.b < s.sb;
                o.struck = before && so.struck; o.jumped = before && so.jumped; o.tensionOn = false;
                o.state = o.b < sbT ? (before ? so.s : ItemState.Skip) : ItemState.None;
                if (o.b < sbT && o.state == ItemState.None) o.state = ItemState.Skip;
                if (o.easy) o.state = ItemState.Skip;   // FACIL: afinado no inicio da secao (vira cenario)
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
            lastReason = reason;
            if (g.st.rewinds == 1) g.Caption(snap.kind == "fight" ? "VOLTA A RODA!" : "PAROU POR QUE?");
            double now = AudioSettings.dspTime;
            g.Sfx("apito", now + 0.02, 0.5f); g.Sfx("apito", now + 0.2, 0.5f);
            g.tonho?.SetMove("sentado", sbF, 4);
            Begin(snap, snap.sb, now, false);
        }
        string lastReason;

        /// <summary>Pausa > RECOMECAR TRECHO: volta ao ultimo checkpoint com a contagem, sem contar falha nem rebobinada.</summary>
        public bool Restart()
        {
            var m = g.Mode; if (m == GamePhase.Transition || m == GamePhase.Results || m == GamePhase.Title) return false;
            var snap = last != null && snaps.TryGetValue(last, out var sp) ? sp : snaps.GetValueOrDefault("__start");
            if (snap == null) return false;
            lastReason = null;
            Begin(snap, snap.sb, AudioSettings.dspTime, false);
            return true;
        }

        CpDef NextCpAfter(Snapshot snap)
        {
            double after = focusEndAfter?.Invoke(snap.sb) ?? snap.sb + 8;
            foreach (var c in list) if (c.b >= after - 1e-6 && c.b > snap.sb + 1e-6) return c;
            return null;
        }

        /// <summary>
        /// "O mestre deixa passar" (porte de CP.acceptSkip): pula para o proximo cp depois do foco/frase que falhou.
        /// carried = o povo carregou (5 falhas): automatico, e a medalha do clipe fica limitada a EMBAIXADOR.
        /// </summary>
        public bool AcceptSkip(bool carried = false)
        {
            var rw = Rw; if (rw == null || !rw.skipOffer || rw.skipping) return false;
            var next = NextCpAfter(rw.snap); if (next == null) return false;
            markFocusSkipped?.Invoke(rw.snap.sb, next.b);
            g.st.skipped++;
            if (carried) onCarried?.Invoke(rw.snap.sb); else g.Caption("O MESTRE DEIXA PASSAR");
            g.events.RaiseCpSkip(new CheckpointEvent { id = rw.snap.id, toId = next.id, sb = g.SbNow, targetSb = next.b, carried = carried });
            var synth = new Snapshot { id = next.id, sb = next.b, kind = next.kind, st = g.st.Clone(), fitas = rw.snap.fitas, obst = rw.snap.obst };
            // o que fica entre o cp velho e o novo: pulado (Restore marca Skip o que estiver antes de sbTarget e depois do retrato)
            synth.sb = rw.snap.sb;
            double nowA = AudioSettings.dspTime;
            Begin(synth, next.b, nowA, true, rw.dsp1 > nowA + 0.12 ? rw.dsp1 : (double?)null);   // reaproveita o 1 do rebobinar em curso
            synth.sb = next.b;
            snaps[next.id] = synth; last = next.id;
            if (Rw != null) Rw.carried = carried;
            return true;
        }

        void Begin(Snapshot snap, double sbTarget, double now, bool skipping, double? dspAt = null, bool quick = false)
        {
            float tbFrom = (float)g.beatMap.TB(g.SbNow);
            g.ClearTimed();
            Restore(snap, sbTarget);
            DropMicroAfter(sbTarget);
            // a musica volta 1 batida ANTES do checkpoint: essa batida e a contagem ("UM"), o jogo retoma no checkpoint
            double dsp1 = dspAt ?? now + (quick ? 0.35 : 0.65);   // Rodada 4: o rebobinar curto e rapido
            double sbSeek = sbTarget - CountInBeats;
            g.cond.SeekAt(dsp1, sbSeek);
            double spb = g.Spb(sbSeek);
            if (dspAt == null)   // pular reaproveitando o 1 ja agendado: os sons de rebobinar ja estao na fila
            {
                if (!quick) g.Sfx("prato", now + 0.02, 0.25f, 0.6f);
                if (!quick) g.Sfx("rufo", Math.Max(now + 0.25, dsp1 - spb), 0.6f);
                g.Sfx("zab", dsp1, 0.9f);
                g.Sfx("zab", dsp1 + spb * CountInBeats, 0.9f, 1.12f);
            }
            int fails = cpFails.GetValueOrDefault(snap.id);
            bool hasNext = !skipping && NextCpAfter(snap) != null;
            bool carry = false, offer = false;   // Rodada 4: o "deixa passar" virou automatico por item (Critical/PassAfter)
            Rw = new Rewind { snap = snap, sbTarget = sbTarget, dsp0 = now, dsp1 = dsp1, tbFrom = tbFrom, tbTo = (float)g.beatMap.TB(sbSeek), skipOffer = offer, skipping = skipping, carry = carry, fails = fails, reason = lastReason };
            g.events.RaiseCpRewind(new CheckpointEvent { id = snap.id, sb = g.SbNow, targetSb = sbTarget, dsp = dsp1, offerSkip = offer && !carry, carried = carry, fails = fails, assist = AssistLevel, reason = lastReason });
            g.setMode(GamePhase.Rewind);
        }

        /// <summary>Chamar por quadro durante Rewind/CountIn.</summary>
        public void TickRewind()
        {
            var rw = Rw; if (rw == null) return;
            double now = g.cond.DspNow;
            if (g.Mode == GamePhase.Rewind)
            {
                if (rw.carry && !rw.carried) { rw.carried = true; if (AcceptSkip(true)) return; }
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

        /// <summary>Pausa em que o dsp andou d no meio de um rebobinar: a contagem anda junto.</summary>
        public void Shift(double fromDsp, double d) { if (Rw == null) return; if (Rw.dsp0 > fromDsp - 5) Rw.dsp0 += d; if (Rw.dsp1 > fromDsp) Rw.dsp1 += d; }
    }
}
