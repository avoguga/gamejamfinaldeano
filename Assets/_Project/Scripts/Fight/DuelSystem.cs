using System;
using System.Collections.Generic;
using LevantaBoi.Core;
using LevantaBoi.Gameplay;
using LevantaBoi.Rhythm;
using UnityEngine;

namespace LevantaBoi.Fight
{
    /// <summary>
    /// O duelo na Roda (porte de js/game/fight.js, V3 com direcao): o Boi CHAMA (demonstra), o Tonho RESPONDE a mesma
    /// frase 4 batidas depois. chifrada = seta para o lado OPOSTO ao do ataque; investida = qualquer seta (janela
    /// larga); oferta = botao; rodada = segurar o botao; toada = seta/botao pela altura da nota. Fora das notas nunca
    /// pune: na ENTRADA a pisada no tempo rende FLOREIO, no FLOREIA o improviso rende figura. Pose no 14.
    /// </summary>
    public sealed class DuelSystem : MonoBehaviour, IFightMode
    {
        public DuelDataSO data;
        public string phaseId = "A";
        public double firstPhraseSb = 192;
        public int phraseCount = 2;
        public float spacing = 3.2f;

        sealed class Call { public double b; public string move, from, dir; public int m; public float hold; public bool emitted; }
        sealed class Resp { public double b; public string move, act, dir, from; public int m; public float hold; public string state; public Judgement j; public bool wide, warned, wrong; }
        sealed class Phrase { public double P; public PhraseDef def; public PoseDef pose; public List<Call> calls = new(); public List<Resp> resp = new(); public string lastStage; public bool perfect = true, posed, tied; public int entN; public double lastEnt = -99; public List<double> flo = new(); public string lastFig; public bool train; public int wrongN; }

        GameContext g;
        readonly List<Phrase> phrases = new();
        double lastLook = -1e9;
        float crowd = 0.5f, missDebt;
        Vector3 C, axis, dodgeOffset; double dodgeT0 = -99; int dodgeDir;

        void Awake() => Services.Register<IFightMode>(this);
        /// <summary>Ponto do impacto no duelo (entre Tonho e Boi, na altura do peito): o VFX do julgamento nasce aqui.</summary>
        Vector3 HitPoint() => Vector3.Lerp(g.stage.tonPos, g.stage.boiPos, 0.55f) + Vector3.up * 1.3f;
        void OnDestroy() => Services.Unregister<IFightMode>(this);

        public bool InFight(double sb) => sb >= firstPhraseSb - 2 && sb < firstPhraseSb + phraseCount * 16;

        public void Build(GameContext ctx)
        {
            g = ctx;
            C = g.track.ArenaCenter;
            var end = g.track.Sample(g.track.TbEnd - 4);
            axis = new Vector3(end.tangent.x, 0, end.tangent.z).normalized;
            phrases.Clear();
            var ph = data.Phase(phaseId);
            var tmp = new List<SongNote>();
            for (int k = 0; k < phraseCount; k++)
            {
                var tpl = ph.phrases[k % ph.phrases.Count];
                double P = firstPhraseSb + k * 16;
                var p = new Phrase { P = P, def = tpl, train = k == 0, pose = data.poses.Count > 0 ? data.poses[k % data.poses.Count] : new PoseDef { name = "BOA!" } };
                var notes = new List<int>();
                foreach (var c in tpl.call) { g.song.NotesIn(P + 8 + c.o - 0.01, P + 8 + c.o + 0.3, tmp); notes.Add(tmp.Count > 0 ? tmp[0].m : 74); }
                var sorted = new List<int>(notes); sorted.Sort(); int med = sorted[sorted.Count / 2];
                int ci = 0;
                for (int i = 0; i < tpl.call.Count; i++)
                {
                    var c = tpl.call[i]; var M = data.Move(c.move); int m = notes[i];
                    string act = M?.act ?? "golpe", dir = null, from = null;
                    if (c.move == "chifrada") { from = c.side ?? (((k + ci++) % 2) == 1 ? "R" : "L"); dir = from == "L" ? "R" : "L"; act = "dir"; }
                    else if (c.move == "investida") act = "dirAny";
                    else if (c.move == "toada") { if (m > med + 1) { act = "dir"; dir = "R"; } else if (m < med - 1) { act = "dir"; dir = "L"; } else act = "golpe"; }
                    p.calls.Add(new Call { b = P + 4 + c.o, move = c.move, m = m, hold = c.hold, from = from, dir = dir });
                    p.resp.Add(new Resp { b = P + 8 + c.o, move = c.move, act = act, dir = dir, from = from, m = m, hold = c.hold, wide = M != null && M.wide });
                }
                phrases.Add(p);
            }
            g.stage.fightCenter = C; g.stage.fightAxis = axis;
            Stage(firstPhraseSb);
        }

        Phrase At(double sb) { for (int i = phrases.Count - 1; i >= 0; i--) if (sb >= phrases[i].P) return sb < phrases[i].P + 16 ? phrases[i] : null; return null; }

        public void ResetFrom(double sb)
        {
            lastLook = sb - 0.25;
            foreach (var p in phrases)
            {
                if (p.P + 16 <= sb) continue;
                p.lastStage = null; p.posed = false; p.tied = false; p.flo.Clear(); p.lastFig = null; p.entN = 0;
                p.perfect = true; p.wrongN = 0;
                foreach (var c in p.calls) if (c.b >= sb - 0.01) c.emitted = false;
                foreach (var r in p.resp) if (r.b >= sb - 0.01) { r.state = null; r.warned = false; r.wrong = false; }
            }
        }

        // ------------------------------------------------------------ lookahead: chamadas e telegrafia no grid
        public void Lookahead(double sb, double dsp)
        {
            if (sb <= lastLook + 1e-6) return; lastLook = sb;
            var ph = At(sb); if (ph == null) return;
            for (int i = 0; i < ph.calls.Count; i++)
            {
                var c = ph.calls[i];
                if (Math.Abs(c.b - sb) < 1e-6 && !c.emitted)
                {
                    c.emitted = true; CallSound(c.move, dsp, c.m, 0.8f);
                    g.events.RaiseFight(new FightEvent { kind = "call", index = i, move = c.move, sb = sb, dsp = dsp, midi = c.m, from = c.from, dir = c.dir });
                    int alt = c.from == "R" ? 1 : 0; string mv = c.move; double b = c.b; float len = c.move == "rodada" ? 2 : c.move == "investida" ? 1.5f : 1;
                    g.At(dsp, () => g.boi?.SetMove(mv, b, len, alt));
                }
            }
            for (int i = 0; i < ph.resp.Count; i++)
            {
                var r = ph.resp[i];
                if (Math.Abs(r.b - 1 - sb) < 1e-6 && !r.warned)
                {
                    r.warned = true; CallSound(r.move, dsp, r.m, 0.55f);
                    g.events.RaiseFight(new FightEvent { kind = "telegraph", index = i, move = r.move, sb = sb, dsp = dsp, hitSb = r.b, from = r.from, dir = r.dir, act = r.act });
                    int alt = r.from == "R" ? 1 : 0; string mv = r.move; double b = r.b;
                    g.At(dsp, () => g.boi?.SetMove(mv, b - 0.25, 1.25f, alt));
                }
            }
            if (Math.Abs(sb - (ph.P + 14)) < 1e-6) g.Sfx("prato", dsp, 0.45f);
            double rel = sb - ph.P;
            foreach (var (o, st) in new[] { (0.0, "entrada"), (4.0, "chama"), (8.0, "responde"), (12.0, "floreia"), (14.0, "pose") })
            {
                if (Math.Abs(rel - o) > 1e-6 || ph.lastStage == st) continue;
                ph.lastStage = st;
                g.events.RaiseFight(new FightEvent { kind = "stage", stage = st, name = ph.def.name, sb = sb, dsp = dsp });
                if (st == "entrada") { string nm = ph.def.name; g.At(dsp, () => g.Caption(nm)); }
            }
        }

        void CallSound(string move, double dsp, int m, float vol)
        {
            switch (move)
            {
                case "chifrada": g.Sfx("chocalho", dsp, vol, Mathf.Pow(2, (m - 74) / 12f)); break;
                case "oferta": g.Sfx("triangulo", dsp, vol * 0.8f, 1.4f); break;
                case "rodada": g.Sfx("rufo", dsp, vol); break;
                case "investida": g.Sfx("casco", dsp, vol + 0.2f); break;
                case "toada": g.PlayNote(0, dsp, vol * 0.6f, m - 12); break;
            }
        }

        // ------------------------------------------------------------ entrada
        public bool Press(string act, double heard)
        {
            var w = g.Win; double sbP = g.SbOfHeard(heard);
            var ph = At(sbP + 0.3) ?? At(sbP);
            if (ph != null)
            {
                Resp best = null; double bd = 1e9;
                foreach (var r in ph.resp)
                {
                    if (r.state != null) continue;
                    double d = heard - g.HeardOf(r.b), lim = r.wide ? w.dodgeEarly : w.raspou;
                    if (d >= -lim && d <= (r.wide ? w.dodgeLate + 0.04 : w.raspou) && Math.Abs(d) < bd) { bd = Math.Abs(d); best = r; }
                }
                if (best != null)
                {
                    double err = heard - g.HeardOf(best.b);
                    bool arrow = act == "L" || act == "R";
                    if (best.act == "dir") { if (act != best.dir) { WeakWrong(ph, best, err, sbP); return true; } }
                    else if (best.act == "dirAny") { if (!arrow) { WeakWrong(ph, best, err, sbP); return true; } }
                    else if (arrow) return true;
                    var j = best.wide ? (Math.Abs(err) < w.bom ? Judgement.Espelho : Judgement.Bom) : w.Judge(err);
                    best.j = j; best.state = best.hold > 0 ? "holding" : "ok"; if (j != Judgement.Espelho) ph.perfect = false;
                    double sb = best.b; if (err > Quantizer.LateNow) sb = Math.Ceiling(sbP * 4 + 1e-6) / 4;
                    var s = g.SchedAt(sb);
                    g.PlayNote(best.b, s.dsp, j == Judgement.Espelho ? 1 : 0.85f, best.move == "toada" ? best.m : -1);
                    RespSound(best.move, s.dsp);
                    g.AddScore(best.move == "chifrada" ? 300 : j == Judgement.Espelho ? 250 : j == Judgement.Bom ? 100 : 50);
                    var M = data.Move(best.move);
                    string tm = M?.tonho ?? "golpe";
                    g.tonho?.SetMove(tm, best.b, best.hold > 0 ? best.hold + 0.5f : best.move == "investida" ? 2 : 1, best.dir == "L" ? 1 : 0);
                    if (best.dir != null || best.act == "dirAny") { dodgeDir = (best.dir ?? act) == "L" ? -1 : 1; dodgeT0 = best.b; }
                    if (best.move == "chifrada") { double b = best.b; g.At(s.dsp, () => g.boi?.SetMove("tonto", b, 1.5f)); }
                    Meter(+1);
                    g.events.RaiseFightJudge(new JudgeEvent { source = "fight", index = ph.resp.IndexOf(best), act = best.act, j = j, sb = sb, dsp = s.dsp, midi = best.m, pos = HitPoint(), train = ph.train });
                    var pp = g.stage.tonPos + Vector3.up * 2.4f; var bp = g.stage.boiPos + Vector3.up * 2f;
                    g.At(s.dsp, () => { g.Pop(JudgementText.Name(j), pp, j == Judgement.Espelho ? "#E8F7FF" : "#F2E2C4"); g.stage.Kick(j == Judgement.Espelho ? 6 : 3); });
                    return true;
                }
                double rel = sbP - ph.P;
                if (rel >= 12 && rel < 14.25) { Florear(ph, act, heard); return true; }
            }
            // fora de nota: nunca pune; pisada no tempo na ENTRADA = floreio
            var q = g.Quantize(heard); var s2 = g.SchedAt(q.sb);
            if (q.sb == g.st.lastStrikeSb) return true; g.st.lastStrikeSb = q.sb;
            g.PlayNote(q.sb, s2.dsp, 0.35f, -1, true);
            g.tonho?.SetMove(act == "golpe" ? "golpe" : "giro", q.sb, 1, act == "L" ? 1 : 0);
            if (ph != null)
            {
                double rel = sbP - ph.P; var jj = g.Win.Judge(q.err);
                if (rel >= -0.25 && rel < 4 && (jj == Judgement.Espelho || jj == Judgement.Bom) && Math.Abs(q.sb - Math.Round(q.sb)) < 0.01)
                {
                    g.AddScore(20); Meter(0.12f);
                    ph.entN = ph.lastEnt == q.sb - 1 ? ph.entN + 1 : 1; ph.lastEnt = q.sb;
                    if (ph.entN % 4 == 0) { g.AddScore(80); g.st.povo++; var pp = g.stage.tonPos + Vector3.up * 2.4f; g.At(s2.dsp, () => g.Pop("FLOREIO!", pp, "#FFC233")); }
                }
            }
            return true;
        }

        void RespSound(string move, double dsp)
        {
            if (move == "chifrada") { g.Sfx("espadas", dsp, 0.9f); g.Sfx("sino", dsp, 0.3f, 1.5f); }
            else if (move == "investida") g.Sfx("espadas", dsp, 0.7f, 0.7f);
            else if (move == "rodada") g.Sfx("triangulo", dsp, 0.5f, 1.2f);
        }

        void Florear(Phrase ph, string act, double heard)
        {
            var q = g.Quantize(heard); var s = g.SchedAt(q.sb);
            if (q.sb == g.st.lastStrikeSb) return; g.st.lastStrikeSb = q.sb;
            var j = g.Win.Judge(q.err); if (j == Judgement.Miss) j = Judgement.Raspou;
            g.PlayNote(q.sb, s.dsp, 0.8f); g.Sfx(act == "golpe" ? "alfaia" : "ganza", s.dsp, 0.5f);
            g.AddScore(j == Judgement.Espelho ? 60 : 30);
            ph.flo.Add(q.sb);
            string fig = null; int n = ph.flo.Count;
            if (n >= 4) { bool ok = true; for (int i = n - 3; i < n; i++) if (Math.Abs(ph.flo[i] - ph.flo[i - 1] - 0.5) > 0.01) ok = false; if (ok) fig = "BALANCO"; }
            if (fig == null && n >= 3) { bool ok = true; for (int i = n - 2; i < n; i++) if (Math.Abs(ph.flo[i] - ph.flo[i - 1] - 1) > 0.01) ok = false; if (ok) fig = "PISADA"; }
            if (fig != null && ph.lastFig != fig) { ph.lastFig = fig; g.AddScore(200); var pp = g.stage.tonPos + Vector3.up * 2.6f; string f = fig; g.At(s.dsp, () => g.Pop(f + "!", pp, "#FFC233")); }
            g.tonho?.SetMove(act == "golpe" ? "corte" : "tesoura", q.sb, 1, act == "L" ? 1 : 0);
            Meter(0.5f);
        }

        /// <summary>
        /// V4 (REV_GAMEPLAY C2): seta para o lado errado = RASPOU fraco ("passo torto"), sem custo. So a 2a da mesma frase
        /// vira erro de verdade, e nunca na 1a frase (treino) nem com a assistencia alta.
        /// </summary>
        void WeakWrong(Phrase ph, Resp r, double err, double sbP)
        {
            ph.wrongN++;
            if (!ph.train && ph.wrongN >= 2 && g.Assist < 2) { r.state = "x"; Miss(ph, r, "lado"); return; }
            r.state = "ok"; r.j = Judgement.Raspou; r.wrong = true; ph.perfect = false; g.st.chain = 0; g.st.mult = 1;
            double sb = r.b; if (err > Quantizer.LateNow) sb = Math.Ceiling(sbP * 4 + 1e-6) / 4;
            var s = g.SchedAt(sb);
            g.PlayNote(r.b, s.dsp, 0.55f, (r.m > 0 ? r.m : 74) - 1);
            g.AddScore(30); Meter(-0.3f);
            g.tonho?.SetMove("tropeco", r.b, 1);
            g.events.RaiseFightJudge(new JudgeEvent { source = "fight", index = ph.resp.IndexOf(r), act = r.act, j = Judgement.Raspou, wrong = true, train = ph.train, why = "lado", sb = sb, dsp = s.dsp, midi = r.m, pos = HitPoint() });
            var pp = g.stage.tonPos + Vector3.up * 2.4f; bool tr = ph.train;
            g.At(s.dsp, () => g.Pop(tr ? "PRO OUTRO LADO!" : "TORTO!", pp, "#FFD23F"));
        }

        void Miss(Phrase ph, Resp r, string why)
        {
            ph.perfect = false; r.j = Judgement.Miss;
            g.events.RaiseFightJudge(new JudgeEvent { source = "fight", index = ph.resp.IndexOf(r), act = r.act, j = Judgement.Miss, sb = g.SbNow, dsp = AudioSettings.dspTime, pos = HitPoint(), train = ph.train, why = why });
            g.Pop(JudgementText.Name(Judgement.Miss), g.stage.tonPos + Vector3.up * 2.4f, "#E8879C");
            Meter(-1);
            if (ph.train || g.Assist >= 2) { g.tonho?.SetMove("tropeco", g.SbNow, 1.5f); return; }   // V4 (C1/C2): treino e assistencia nao tiram folego
            var M = data.Move(r.move);
            if (M != null && M.hurt)
            {
                g.tonho?.SetMove("tropeco", g.SbNow, 2);
                g.Sfx("tum", AudioSettings.dspTime + 0.01, 0.5f);
                if (g.Hurt(1, "briga:" + r.move)) { g.fail("folego"); }
            }
            else
            {
                missDebt += 0.5f;
                if (missDebt >= 1) { missDebt -= 1; g.tonho?.SetMove("tropeco", g.SbNow, 1.5f); if (g.Hurt(1, "briga:" + r.move)) g.fail("folego"); }
            }
        }

        void Meter(float d) => crowd = Mathf.Clamp01(crowd + d * 0.08f);

        // ------------------------------------------------------------ quadro a quadro
        public void Tick(float dt, double sb)
        {
            Stage(sb);
            var ph = At(sb); if (ph == null) return;
            double rel = sb - ph.P;
            foreach (var r in ph.resp)
            {
                if (r.state == "holding")
                {
                    if (sb >= r.b + r.hold - 0.12) { r.state = "ok"; g.AddScore(150); g.Sfx("triangulo", AudioSettings.dspTime + 0.01, 0.5f, 1.6f); }
                    else if (!(g.input && g.input.GolpeHeld) && !g.auto) { r.state = "x"; Miss(ph, r, "soltou"); if (g.Mode != GamePhase.Fight) return; }
                }
                if (r.state == null)
                {
                    double lim = r.wide ? g.Win.dodgeLate + 0.06 : g.Win.raspou;
                    if (g.Heard > g.HeardOf(r.b) + lim) { r.state = "x"; Miss(ph, r, "perdeu"); if (g.Mode != GamePhase.Fight) return; }
                    else if (g.auto && g.Heard >= g.HeardOf(r.b) - 0.005) Press(r.act == "dir" ? r.dir : r.act == "dirAny" ? "R" : r.act, g.HeardOf(r.b));
                }
            }
            if (rel >= 14 && !ph.posed) Pose(ph);
        }

        void Pose(Phrase ph)
        {
            ph.posed = true;
            bool ok = ph.resp.TrueForAll(r => r.state == "ok");
            var pp = g.stage.tonPos + Vector3.up * 3f;
            g.Pop(ok ? ph.pose.name : "VAI, TONHO!", pp, ok ? "#" + ColorUtility.ToHtmlStringRGB(ph.pose.color) : "#8a84a0");
            g.tonho?.SetMove(ok ? "mesura" : "pisada", ph.P + 14, 2);
            if (ok && !ph.tied) { ph.tied = true; g.AddScore(400); g.st.povo++; }
            if (ok && ph.perfect) g.Heal(1);
        }

        // posicoes na roda: frente a frente no eixo de chegada; o Tonho esquiva para o lado da seta
        void Stage(double sb)
        {
            float dk = (float)((sb - dodgeT0) / 1.0);
            float dodge = dk >= 0 && dk < 1 ? Mathf.Sin(dk * Mathf.PI) * 1.4f * dodgeDir : 0;
            var side = new Vector3(axis.z, 0, -axis.x);
            var ton = C - axis * spacing + side * dodge;
            var boi = C + axis * spacing;
            g.stage.tonPos = ton; g.stage.boiPos = boi; g.stage.fightCenter = C; g.stage.fightAxis = axis; g.stage.fightPhrase0 = firstPhraseSb;
            g.tonho?.SetPose(ton, axis, 0, 0, 0);
            g.boi?.SetPose(boi, -axis, 0, 0, 0);
        }
    }
}
