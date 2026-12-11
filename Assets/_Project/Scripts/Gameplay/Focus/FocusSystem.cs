using System;
using System.Collections.Generic;
using LevantaBoi.Core;
using UnityEngine;

namespace LevantaBoi.Gameplay
{
    /// <summary>
    /// Momentos de Foco (porte de js/game/focus.js): entra na linha de compasso, o mundo desacelera (TrackBeatMap),
    /// a musica nunca. Antecipa 2 batidas antes (rufo + o ritmo dos prompts no sino), avisa cada prompt 1 batida antes,
    /// julga com as janelas de foco, segurar (hold) exige o botao ate b+hold-0,12. Erros alem da tolerancia = falha.
    /// </summary>
    public sealed class FocusSystem
    {
        public sealed class Prompt { public double b; public string act; public float hold; public string state; public Judgement j; public bool warned, chimed, autoDone; }

        public sealed class Live
        {
            public FocusDef def; public List<Prompt> prompts = new(); public List<PromptDef> prompts0 = new(); public double bar, end; public bool simple;
            public bool antic, enterEmitted, firstTry; public int errors; public GamePhase prev;
            public string id => def.id;
        }

        readonly GameContext g;
        public readonly List<Live> defs = new();
        public Live Cur { get; private set; }
        public Action<string, double> onSuccess;
        /// <summary>Tentativas por foco nesta partida (sobrevive ao rebobinar): a 1a e mais branda (V4, protoF focus.js).</summary>
        public readonly Dictionary<string, int> tries = new();

        public FocusSystem(GameContext ctx) { g = ctx; }

        public void Register(FocusDef f, double bar, List<PromptDef> prompts)
        {
            defs.RemoveAll(d => d.def.id == f.id);
            var l = new Live { def = f, bar = bar, end = bar + f.bars * 2 };
            if (f.where == "run" && prompts.Count >= 3)
            {   // playtest ("as coisas ficam apertadas"): foco da corrida com teclas de 1 em 1 batida vira 2 em 2; a ultima (segurar) fica
                var k = new List<PromptDef>();
                for (int i = 0; i < prompts.Count; i++) if (k.Count == 0 || i == prompts.Count - 1 || prompts[i].b - k[^1].b >= 1.99) k.Add(prompts[i]);
                if (k.Count >= 2 && k[^1].b - k[^2].b < 1.99 && k.Count > 2) k.RemoveAt(k.Count - 2);
                prompts = k;
            }
            l.prompts0.AddRange(prompts);
            foreach (var p in prompts) l.prompts.Add(new Prompt { b = p.b, act = p.act, hold = p.hold });
            defs.Add(l); defs.Sort((a, b) => a.bar.CompareTo(b.bar));
        }

        /// <summary>
        /// V4 (REV_GAMEPLAY C1): com 3 falhas no cp o proximo foco perde as colcheias (porte de simplify do focus.js):
        /// fica so o que cai a 1 batida ou mais do anterior; o segurar final sempre fica.
        /// </summary>
        public static List<PromptDef> Simplify(List<PromptDef> P)
        {
            var o = new List<PromptDef>();
            for (int i = 0; i < P.Count; i++)
            {
                var p = P[i]; var last = o.Count > 0 ? o[^1] : null;
                if (last == null || p.b - last.b >= 0.99 || (i == P.Count - 1 && p.hold > 0)) { if (last != null && p.b - last.b < 0.99) o.RemoveAt(o.Count - 1); o.Add(p); }
            }
            return o;
        }

        public void ResetFrom(double sb)
        {
            Cur = null; g.stage.focusActive = false;
            int lvl = g.Assist; Live nxt = null;
            foreach (var d in defs) if (d.bar >= sb - 0.01 && !Done(d)) { nxt = d; break; }
            foreach (var d in defs)
            {
                if (d.bar < sb - 0.01) continue;
                bool simple = (d == nxt && lvl >= 2) || g.FacilThin(d.bar);   // FACIL: foco no inicio da secao sem as colcheias
                if (simple == d.simple && d.prompts.Count > 0) continue;
                d.simple = simple; d.prompts.Clear();
                foreach (var p in simple ? Simplify(d.prompts0) : d.prompts0) d.prompts.Add(new Prompt { b = p.b, act = p.act, hold = p.hold });
            }
            foreach (var d in defs)
                if (d.bar >= sb - 0.01) { d.antic = false; d.enterEmitted = false; d.errors = 0; foreach (var p in d.prompts) { p.state = null; p.warned = false; p.chimed = false; p.autoDone = false; } }
        }

        bool Done(Live d) => g.st.focusDone.TryGetValue(d.id, out var v) && v;

        /// <summary>Fim do proximo foco ainda nao feito que comeca em sb ou depois (para o "deixa passar").</summary>
        public double? EndAfter(double sb) { foreach (var d in defs) if (d.bar >= sb - 0.01 && !Done(d)) return d.end; return null; }

        /// <summary>Marca como feitos (pulados) os focos com inicio em [sb0, sb1).</summary>
        public void MarkSkipped(double sb0, double sb1) { foreach (var d in defs) if (d.bar >= sb0 - 0.01 && d.bar < sb1) g.st.focusDone[d.id] = true; }

        // ------------------------------------------------------------ lookahead: tudo sai NA grade
        public void Lookahead(double sb, double dsp)
        {
            if (!g.Playing) return;
            foreach (var d in defs)
            {
                if (Done(d) || sb > d.end) continue;
                if (!d.antic && Math.Abs(sb - (d.bar - 2)) < 1e-6) { d.antic = true; Anticipa(d, sb, dsp); }
                if (sb >= d.bar - 2 && sb < d.end)
                    for (int i = 0; i < d.prompts.Count; i++)
                    {   // PLAYTEST_1 P4: a marca sai CueLead batidas antes (nunca antes do Anticipa, que limpa o HUD); o sino segue 1 antes
                        var p = d.prompts[i];
                        if (!p.warned && Math.Abs(sb - Math.Max(p.b - g.CueLead, d.bar - 2)) < 1e-6) { p.warned = true; Warn(d, i, sb, dsp); }
                        if (!p.chimed && Math.Abs(sb - (p.b - 1)) < 1e-6) { p.chimed = true; g.Sfx("sino", dsp, 0.35f, p.hold > 0 ? 0.8f : 1.2f); }
                    }
                if (!d.enterEmitted && Math.Abs(sb - d.bar) < 1e-6) { d.enterEmitted = true; EmitEnter(d, dsp); }
            }
        }

        void Anticipa(Live d, double sb, double dsp)
        {
            double p0 = d.prompts[0].b, ab = d.bar - 2;
            g.Sfx("rufo", dsp, 0.35f);
            foreach (var p in d.prompts)
            {
                double o = p.b - p0; if (o >= 2 - 0.01) continue;
                double sbq = ab + o; if (sbq >= sb - 0.01) g.Sfx("sino", g.cond.DspOfSb(sbq), 0.6f, p.hold > 0 ? 0.8f : 1.2f);
            }
            g.events.RaiseFocusAnticipa(new FocusEvent { id = d.id, sb = sb, dsp = dsp, title = d.def.title, bars = (int)d.def.bars, where = d.def.where, target = d.def.target, timeScale = d.def.timeScale });
            if (d.def.where == "run" && d.prompts.Count > 0)
            {   // Rodada 5: o foco da corrida e um momento de tensao (tarjas, tecla 3D, musica rala); a camera e a do proprio foco
                var last = d.prompts[^1];
                g.events.RaiseTension(new TensionEvent { kind = "start", id = d.id, where = "focus", obj = "foco", act = d.prompts[0].act, verb = d.def.title, sb = sb, dsp = dsp,
                    startSb = d.bar - 2, hitSb = d.prompts[0].b, endSb = last.b + last.hold, pos = g.stage.playerPos, right = g.stage.playerSide, fwd = g.stage.playerFwd });
            }
        }

        void Warn(Live d, int i, double sb, double dsp)
        {
            var p = d.prompts[i];
            g.events.RaiseFocusPrompt(new PromptEvent { id = d.id, index = i, sb = sb, dsp = dsp, promptSb = p.b, act = p.act, hold = p.hold });
        }

        void EmitEnter(Live d, double dsp)
        {
            g.events.RaiseFocusEnter(new FocusEvent { id = d.id, sb = d.bar, dsp = dsp, bars = (int)d.def.bars, timeScale = d.def.timeScale, target = d.def.target, title = d.def.title, where = d.def.where });
            g.Sfx("prato", dsp, 0.4f);
        }

        // ------------------------------------------------------------ por quadro
        public void Update(double sb)
        {
            if (Cur == null)
            {
                foreach (var d in defs)
                {
                    if (Done(d) || sb > d.end) continue;
                    if (!d.antic && sb >= d.bar - 2 && sb < d.bar) { d.antic = true; Anticipa(d, sb, g.cond.NextGridDsp(4)); }
                    if (sb >= d.bar - 2 && sb < d.bar) WarnLate(d, sb);
                    if (sb >= d.bar && sb < d.end && g.Playing) { Enter(d); break; }
                }
                return;
            }
            var c = Cur; double spb = g.Spb(sb); var w = g.WinFocus;
            WarnLate(c, sb);
            for (int i = 0; i < c.prompts.Count; i++)
            {
                var p = c.prompts[i];
                if (p.state == "holding")
                {
                    if (sb >= p.b + p.hold - 0.12) { p.state = "ok"; g.AddScore(100); }
                    else if (!(g.input && g.input.GolpeHeld) && !g.auto) { p.state = "x"; Error(c, i, sb, "soltou"); if (Cur == null) return; }
                }
                if (p.state == null && sb > p.b + w.raspou / spb + 0.02) { p.state = "x"; Error(c, i, sb, "perdeu"); if (Cur == null) return; }
            }
            var last = c.prompts[^1];
            double exitB = Math.Ceiling((last.b + last.hold + 0.25) / 2) * 2;
            if (c.prompts.TrueForAll(p => p.state == "ok" || p.state == "x") && sb >= exitB) Resolve(c, exitB, c.errors <= Tol(c));
        }

        void WarnLate(Live d, double sb)
        {
            for (int i = 0; i < d.prompts.Count; i++) { var p = d.prompts[i]; if (!p.warned && sb >= p.b - g.CueLead) { p.warned = true; Warn(d, i, sb, Math.Max(g.cond.DspOfSb(Math.Max(sb, p.b - g.CueLead)), g.cond.NextGridDsp(4))); }
                if (!p.chimed && sb >= p.b - 1 && sb < p.b) { p.chimed = true; g.Sfx("sino", Math.Max(g.cond.DspOfSb(p.b - 1), g.cond.NextGridDsp(4)), 0.35f, p.hold > 0 ? 0.8f : 1.2f); } }
        }

        void Enter(Live d)
        {
            Cur = d; d.errors = 0; d.prev = g.Mode == GamePhase.Focus ? GamePhase.Run : g.Mode;
            tries[d.id] = (tries.TryGetValue(d.id, out var n) ? n : 0) + 1; d.firstTry = tries[d.id] == 1;
            foreach (var p in d.prompts) { p.state = null; }
            if (!d.enterEmitted) { d.enterEmitted = true; EmitEnter(d, g.cond.NextGridDsp(4)); }
            g.stage.focusActive = true; g.stage.focusId = d.id; g.stage.focusWhere = d.def.where; g.stage.focusBar = d.bar;
            g.setMode(GamePhase.Focus);
        }

        void Resolve(Live d, double sb, bool ok)
        {
            Cur = null; g.stage.focusActive = false; g.stage.focusId = null;
            g.events.RaiseFocusExit(new FocusEvent { id = d.id, sb = sb, dsp = AudioSettings.dspTime, ok = ok, where = d.def.where, title = d.def.title, pos = g.stage.playerPos });
            if (d.def.where == "run") g.events.RaiseTension(new TensionEvent { kind = ok ? "ok" : "end", id = d.id, where = "focus", obj = "foco", sb = sb, dsp = AudioSettings.dspTime, hitSb = sb, endSb = sb, pos = g.stage.playerPos });
            var back = d.def.where == "fight" || d.prev == GamePhase.Fight ? GamePhase.Fight : d.def.where == "cine" || d.prev == GamePhase.Cine ? GamePhase.Cine : GamePhase.Run;
            if (!ok) { g.Pop("QUASE!", g.stage.playerPos + Vector3.up * 2.6f, "#E8879C"); g.setMode(back); return; }   // sem arremate, segue
            g.st.focusDone[d.id] = true;
            bool perfect = d.prompts.TrueForAll(p => p.j == Judgement.Espelho);
            g.AddScore(perfect ? 1000 : 500, g.stage.playerPos + Vector3.up * 2.6f, "foco-fim"); g.st.povo++;
            g.Sfx("prato", AudioSettings.dspTime + 0.02, 0.7f);
            g.Pop(d.def.title ?? "BOA!", g.stage.playerPos + Vector3.up * 2.6f, "#FFC233");
            onSuccess?.Invoke(d.def.onSuccess, sb);
            g.setMode(d.def.where == "fight" || d.prev == GamePhase.Fight ? GamePhase.Fight : d.def.where == "cine" || d.prev == GamePhase.Cine ? GamePhase.Cine : GamePhase.Run);
        }

        void Error(Live d, int i, double sb, string why, double errIn = double.NaN)
        {
            d.errors++; g.st.chain = 0; g.st.mult = 1; g.PublishScore();   // erro quebra a corrente
            var p = d.prompts[i]; p.j = Judgement.Miss;
            double eOff = errIn;
            if (double.IsNaN(eOff) && why == "perdeu") { double e = lastPress - g.HeardOf(p.b); if (e < -g.WinFocus.raspou && e >= -g.Spb(p.b) - g.WinFocus.raspou) eOff = e; }
            if (why == "perdeu" && double.IsNaN(eOff)) lastMiss = new JudgeEvent { source = "focus", id = d.id, index = i, j = Judgement.Miss, sb = p.b, act = p.act, pos = g.stage.playerPos + Vector3.up * 1.2f, why = "tarde" };
            g.events.RaiseFocusJudge(new JudgeEvent { source = "focus", id = d.id, index = i, j = Judgement.Miss, sb = sb, dsp = AudioSettings.dspTime, act = p.act, pos = g.stage.playerPos + Vector3.up * 1.2f, err = eOff, why = why });
            g.Sfx("tum", AudioSettings.dspTime + 0.01, 0.4f);
            g.JudgePop(Judgement.Miss, g.stage.playerPos + Vector3.up * 2.2f, "#E8879C");
            if (d.def.where == "cine") return;
            g.tonho?.SetMove("tropeco", sb, 1);
            // Rodada 4: sem folego e sem rebobinar no foco; a nota perdida so custa pontos/corrente, e o foco segue ate o fim.
            // Passou da tolerancia = o foco termina sem o arremate (Resolve ok=false).
        }
        static int Tol(Live d) => d.firstTry ? Math.Max(2, d.def.tolerance) : d.def.tolerance;

        // ------------------------------------------------------------ entrada
        // PLAYTEST_1: CEDO/TARDE no erro de foco. lastPress = ultimo aperto; no "perdeu", se apertou ate 1 batida antes da janela,
        // err = esse desvio (CEDO); um aperto ate 1/2 batida depois do erro manda LateHint (TARDE).
        double lastPress = double.NegativeInfinity; JudgeEvent? lastMiss;
        public bool Press(string act, double heard)
        {
            var d = Cur; if (d == null) return false;
            if (act == "L" || act == "R") return true;
            if (lastMiss is JudgeEvent lm) { double hb = g.HeardOf(lm.sb), le = heard - hb; lastMiss = null; if (le > 0 && le <= g.WinFocus.raspou + 0.5 * g.Spb(lm.sb)) { lm.err = le; g.events.RaiseLateHint(lm); } }
            lastPress = heard;
            var w = g.WinFocus;
            Prompt best = null; int bi = -1; double bd = 1e9;
            for (int i = 0; i < d.prompts.Count; i++)
            {
                var p = d.prompts[i]; if (p.state != null) continue;
                double e = heard - g.HeardOf(p.b);
                if (Math.Abs(e) <= w.raspou && Math.Abs(e) < bd) { bd = Math.Abs(e); best = p; bi = i; }
            }
            if (best == null) return true;
            double err = heard - g.HeardOf(best.b);
            if (act != best.act && !g.oneButton) { best.state = "x"; Error(d, bi, g.SbNow, "tecla", err); return true; }
            act = best.act;
            var j = w.Judge(err);
            best.j = j; best.state = best.hold > 0 ? "holding" : "ok";
            double sb = best.b; if (err > Rhythm.Quantizer.LateNow) sb = Math.Ceiling(g.SbOfHeard(heard) * 4 + 1e-6) / 4;
            var s = g.SchedAt(sb);
            int m = g.PlayNote(best.b, s.dsp, j == Judgement.Espelho ? 1 : 0.85f);
            g.Sfx(act == "ginga" ? "espadas" : "triangulo", s.dsp, act == "ginga" ? 0.8f : 0.4f);
            g.AddScore(j == Judgement.Espelho ? 250 : j == Judgement.Bom ? 100 : 50, g.stage.playerPos + Vector3.up * 2.2f, "foco");
            string mv = d.def.tonho.Count > bi && d.def.tonho[bi] != null ? d.def.tonho[bi] : act == "ginga" ? "tesoura" : (best.hold > 0 ? "lacoLongo" : "corte");
            g.tonho?.SetMove(mv, best.b, best.hold > 0 ? best.hold + 0.5f : 1, bi % 2);
            g.events.RaiseFocusJudge(new JudgeEvent { source = "focus", id = d.id, index = bi, j = j, sb = sb, dsp = s.dsp, midi = m, act = act, pos = g.stage.playerPos + Vector3.up * 1.2f, err = err });
            var pp = g.stage.playerPos + Vector3.up * 2.2f;
            g.At(s.dsp, () => g.JudgePop(j, pp, "#F2E2C4"));
            return true;
        }

        public void AutoStep()
        {
            var d = Cur; if (d == null || !g.auto) return;
            double heard = g.Heard;
            foreach (var p in d.prompts)
            {
                if (p.state != null || p.autoDone) continue;
                double hb = g.HeardOf(p.b);
                if (heard < hb - 0.005) break;
                p.autoDone = true; if (g.BotSkip(p)) continue; Press(p.act, hb + g.BotErr());
            }
        }
    }
}
