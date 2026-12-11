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

        /// <summary>Rodas da musica inteira (protoF fight.js FT.build: a ultima frase de cada roda e a frase-foco).</summary>
        [Serializable] public sealed class Round { public string phase = "A", sec = "bossA"; public double b0 = 192; public int n = 4; }
        public List<Round> rounds = new()
        {
            new Round { phase = "boi", sec = "boi", b0 = 108, n = 1 },   // O BOI CHAMA: a frase-teaser no largo (protoF BOI_PHRASE_AT)
            new Round { phase = "A", sec = "bossA", b0 = 192, n = 4 },
            new Round { phase = "B", sec = "bossB", b0 = 256, n = 3 },
            new Round { phase = "C", sec = "bossC", b0 = 304, n = 3 },
        };
        [Header("Ciranda (Roda B)")]
        [Tooltip("Cordao de dentro e de fora (protoF 2,7 / 4,4 na escala da roda do protoF, x1,33 aqui).")]
        public float ringInR = 3.6f, ringOutR = 5.9f;
        /// <summary>Fitas por roda (protoF RIBBON_QUOTA): o teto de fitas amarradas ate o fim de cada roda.</summary>
        public static int RibbonQuota(string sec) => sec switch { "boi" => 6, "bossA" => 12, "bossB" => 18, "bossC" => 22, _ => 24 };

        sealed class Call { public double b; public string move, from, dir; public int m; public float hold; public bool emitted, armed; }
        sealed class Resp { public double b; public string move, act, dir, from; public int m; public float hold; public string state; public Judgement j; public bool wide, warned, wrong; }
        sealed class Phrase { public double P; public string sec, focus; public int k; public List<Call> preview = new(); public PhraseDef def; public PoseDef pose; public List<Call> calls = new(); public List<Resp> resp = new(); public string lastStage; public bool perfect = true, posed, tied; public int entN; public double lastEnt = -99; public List<double> flo = new(); public string lastFig; public bool train; public int wrongN; }

        GameContext g;
        readonly List<Phrase> phrases = new();
        double lastLook = -1e9;
        float crowd = 0.5f, missDebt;
        Vector3 C, axis, dodgeOffset; double dodgeT0 = -99; int dodgeDir;

        void Awake() => Services.Register<IFightMode>(this);
        /// <summary>Ponto do impacto no duelo (entre Tonho e Boi, na altura do peito): o VFX do julgamento nasce aqui.</summary>
        Vector3 HitPoint() => Vector3.Lerp(g.stage.tonPos, g.stage.boiPos, 0.55f) + Vector3.up * (1.3f * Sizes.Boi);
        void OnDestroy() => Services.Unregister<IFightMode>(this);

        // janelas de briga por roda (o largo do Boi 104-124 fica separado das rodas 190-352)
        readonly List<(double a, double b)> windows = new();
        public bool InFight(double sb) { foreach (var w in windows) if (sb >= w.a && sb < w.b) return true; return false; }
        Vector3 arenaC, arenaAxis0, boiC, boiAxis;
        /// <summary>Centro e eixo do largo do Boi (protoF fight.js stage3D sec 'boi': TB(103) + 1,7 u adiante).</summary>
        public (Vector3 c, Vector3 axis) BoiLargo => (boiC, boiAxis);
        public double EndSb => phrases.Count > 0 ? phrases[phrases.Count - 1].P + 16 : firstPhraseSb + phraseCount * 16;
        /// <summary>Roda (sec) em sb, ou null.</summary>
        public string SecAt(double sb) { var p = At(sb); return p?.sec; }

        public IEnumerable<CpDef> Cps()
        {
            foreach (var p in phrases)
            {
                yield return new CpDef { id = "f" + p.P, b = p.P, kind = "fight" };
                yield return new CpDef { id = "f" + p.P + "c", b = p.P + 4, kind = "fight" };
                if (p.focus != null) yield return new CpDef { id = "f" + p.P + "x", b = p.P + 8, kind = "fight" };
            }
        }

        public IEnumerable<(string id, double P)> FocusPhrases() { foreach (var p in phrases) if (p.focus != null) yield return (p.focus, p.P); }

        public void Build(GameContext ctx)
        {
            g = ctx;
            C = g.track.ArenaCenter;
            var end = g.track.Sample(g.track.TbEnd - 4);
            axis0 = axis = new Vector3(end.tangent.x, 0, end.tangent.z).normalized;
            phrases.Clear();
            if (rounds == null || rounds.Count == 0) rounds = new List<Round> { new Round { phase = phaseId, b0 = firstPhraseSb, n = phraseCount } };
            foreach (var rd in rounds)
            {
                var ph = data.Phase(rd.phase); if (ph == null) { Debug.LogWarning("[Duelo] fase sem dados: " + rd.phase); continue; }
                for (int k = 0; k < rd.n; k++)
                {
                    bool last = k == rd.n - 1 && ph.focusPhrase != null && !string.IsNullOrEmpty(ph.focusPhrase.focus);
                    AddPhrase(rd.b0 + k * 16, rd.sec, last ? ph.focusPhrase : ph.phrases[k % ph.phrases.Count], k);
                }
            }
            var fa = phrases.Find(p => p.sec != "boi"); firstPhraseSb = fa != null ? fa.P : firstPhraseSb;
            windows.Clear();
            foreach (var rd in rounds)
            {
                double a = rd.b0 - (rd.sec == "boi" ? 4 : 2), b = rd.b0 + rd.n * 16;
                if (windows.Count > 0 && a <= windows[^1].b + 1e-6) windows[^1] = (windows[^1].a, Math.Max(b, windows[^1].b)); else windows.Add((a, b));
            }
            arenaC = C; arenaAxis0 = axis0;
            {
                var s = g.track.Sample((float)g.beatMap.TB(103));
                boiAxis = new Vector3(s.tangent.x, 0, s.tangent.z).normalized; boiC = s.pos + boiAxis * (1.7f * 1.33f);
            }
            g.stage.fightCenter = C; g.stage.fightAxis = axis;
            Stage(firstPhraseSb);
        }

        static readonly int[] ToadaM = { 79, 83, 86 };   // C2.5: grave / media / aguda (G5, B5, D6) = <- / ESPACO / ->

        void AddPhrase(double P, string sec, PhraseDef tpl, int k)
        {
            var tmp = new List<SongNote>();
            int idx = phrases.Count;
            var p = new Phrase { P = P, sec = sec, k = k, def = tpl, train = k == 0, focus = string.IsNullOrEmpty(tpl.focus) ? null : tpl.focus, pose = data.poses.Count > 0 ? data.poses[idx % data.poses.Count] : new PoseDef { name = "BOA!" } };
            if (p.focus != null)
            {   // V4: frase-foco = a CHAMA do Boi e o ritmo do foco (o Boi demonstra), RESPONDE vazia (so ouvir); o foco entra em P+12
                var f = g.tl != null ? g.tl.focus.Find(x => x.id == p.focus) : null;
                if (f != null) foreach (var rr in f.rel) p.preview.Add(new Call { b = P + rr.b - 8, move = rr.act == "ginga" ? "chifrada" : rr.hold > 0 ? "rodada" : "oferta", hold = rr.hold, m = 74 });
                phrases.Add(p); return;
            }
            var notes = new List<int>();
            foreach (var c in tpl.call) { g.song.NotesIn(P + 8 + c.o - 0.01, P + 8 + c.o + 0.3, tmp); notes.Add(tmp.Count > 0 ? tmp[0].m : 74); }
            var sorted = new List<int>(notes); sorted.Sort(); int med = sorted[sorted.Count / 2];
            var uq = new HashSet<int>(notes);
            int ci = 0;
            for (int i = 0; i < tpl.call.Count; i++)
            {
                var c = tpl.call[i]; var M = data.Move(c.move); int m = notes[i];
                string act = M?.act ?? "golpe", dir = null, from = null;
                if (c.move == "chifrada") { from = c.side ?? (((idx + ci++) % 2) == 1 ? "R" : "L"); dir = from == "L" ? "R" : "L"; act = "dir"; }
                else if (c.move == "investida") act = "dirAny";
                else if (c.move == "toada")
                {   // C2.5: teclado de 3 alturas fixas; a coluna vem do contorno (abaixo / igual / acima da mediana da frase)
                    int col = uq.Count < 2 ? 0 : m < med ? -1 : m > med ? 1 : 0;
                    m = ToadaM[col + 1];
                    if (col > 0) { act = "dir"; dir = "R"; } else if (col < 0) { act = "dir"; dir = "L"; } else act = "golpe";
                }
                p.calls.Add(new Call { b = P + 4 + c.o, move = c.move, m = m, hold = c.hold, from = from, dir = dir });
                p.resp.Add(new Resp { b = P + 8 + c.o, move = c.move, act = act, dir = dir, from = from, m = m, hold = c.hold, wide = M != null && M.wide });
            }
            phrases.Add(p);
        }

        Phrase At(double sb) { for (int i = phrases.Count - 1; i >= 0; i--) if (sb >= phrases[i].P) return sb < phrases[i].P + 16 ? phrases[i] : null; return null; }

        public void ResetFrom(double sb)
        {
            lastLook = sb - 0.25; ringLast = double.NaN;
            if (finB0 >= sb) finB0 = double.NaN;
            foreach (var p in phrases)
            {
                if (p.P + 16 <= sb) continue;
                p.lastStage = null; p.posed = false; p.tied = false; p.flo.Clear(); p.lastFig = null; p.entN = 0;
                p.perfect = true; p.wrongN = 0;
                foreach (var c in p.calls) if (c.b >= sb - 0.01) { c.emitted = false; c.armed = false; }
                foreach (var c in p.preview) if (c.b >= sb - 0.01) c.emitted = false;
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
                if (Math.Abs(c.b - 0.5 - sb) < 1e-6 && !c.armed)
                {   // ANIMADOR: o Boi pre-arma a chamada meio tempo antes (antecipacao visivel, contato em b); som e evento seguem em b
                    c.armed = true; int alt0 = c.from == "R" ? 1 : 0; string mv0 = c.move; double b0 = c.b; float len0 = c.move == "rodada" ? 2 : c.move == "investida" ? 1.5f : 1;
                    g.At(dsp, () => g.boi?.SetMove(mv0, b0, len0, alt0));
                }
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
                    // ANIMADOR (aprovado pelo lider): pre-arma a resposta do Tonho meio tempo antes, com o contato em b; o toque so
                    // confirma (ActorRig mantem moveStart se move/alt/hit batem), o erro sobrescreve com "tropeco"
                    string tm = data.Move(r.move)?.tonho ?? "golpe"; int talt = r.dir == "L" ? 1 : 0;
                    float tlen = r.hold > 0 ? r.hold + 0.5f : r.move == "investida" ? 2 : 1;
                    var rr = r; g.At(g.cond.DspOfSb(b - 0.5), () => { if (rr.state == null) g.tonho?.SetMove(tm, b, tlen, talt); });
                }
            }
            foreach (var c in ph.preview)
            {   // frase-foco: o Boi demonstra o ritmo do foco na CHAMA
                if (Math.Abs(c.b - sb) > 1e-6 || c.emitted) continue;
                c.emitted = true; CallSound(c.move, dsp, c.m, 0.8f);
                g.events.RaiseFight(new FightEvent { kind = "preview", move = c.move, sb = sb, dsp = dsp, midi = c.m, hitSb = c.b + 8 });
                string mv = c.move; double b = c.b; float len = c.hold > 0 ? c.hold + 1 : 1;
                g.At(dsp, () => g.boi?.SetMove(mv, b, len));
            }
            if (Math.Abs(sb - (ph.P + 14)) < 1e-6 && ph.focus == null) g.Sfx("prato", dsp, 0.45f);
            double rel = sb - ph.P;
            foreach (var (o, st0) in new[] { (0.0, "entrada"), (4.0, "chama"), (8.0, "responde"), (12.0, "floreia"), (14.0, "pose") })
            {
                string st = st0 == "floreia" && ph.focus != null ? "foco" : st0;
                if (ph.focus != null && st0 == "pose") continue;
                if (Math.Abs(rel - o) > 1e-6 || ph.lastStage == st) continue;
                ph.lastStage = st;
                int nR = 0; foreach (var q in phrases) if (q.sec == ph.sec) nR++;
                g.events.RaiseFight(new FightEvent { kind = "stage", stage = st, name = ph.def.name, sb = sb, dsp = dsp, index = ph.k, from = ph.sec, hitSb = nR });   // index/hitSb: frase k de n da roda (from)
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
        // PLAYTEST_1: CEDO/TARDE no erro da briga (como no foco): CEDO pelo ultimo aperto antes da janela, TARDE via LateHint.
        double lastPress = double.NegativeInfinity; JudgeEvent? lastMiss;
        public bool Press(string act, double heard)
        {
            var w = g.Win; double sbP = g.SbOfHeard(heard);
            if (lastMiss is JudgeEvent lm) { double le = heard - g.HeardOf(lm.sb); lastMiss = null; if (le > 0 && le <= w.raspou + 0.5 * g.Spb(lm.sb)) { lm.err = le; g.events.RaiseLateHint(lm); } }
            lastPress = heard;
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
                    g.AddScore(best.move == "chifrada" ? 300 : j == Judgement.Espelho ? 250 : j == Judgement.Bom ? 100 : 50, HitPoint(), "resposta");
                    var M = data.Move(best.move);
                    string tm = M?.tonho ?? "golpe";
                    int talt = best.dir == "L" ? 1 : 0;
                    g.tonho?.SetMove(tm, best.b, best.hold > 0 ? best.hold + 0.5f : best.move == "investida" ? 2 : 1, talt);   // confirma o pre-armado
                    if (j == Judgement.Espelho && talt == 0 && best.hold <= 0 && (tm == "golpe" || tm == "corte" || tm == "estocada"))
                    { double bF = best.b; g.At(s.dsp, () => g.tonho?.SetMove("corteForte", bF, 1f, talt)); }   // ANIMADOR/JUICE: no ESPELHO o corte chega mais forte (clipe comeca no contato)
                    if (ph.sec == "bossB" && (best.act == "dir" || best.act == "dirAny")) g.st.ringIn = !g.st.ringIn;   // V3 Ciranda: a seta troca de cordao
                    if (best.dir != null || best.act == "dirAny") { dodgeDir = (best.dir ?? act) == "L" ? -1 : 1; dodgeT0 = best.b; }
                    if (best.move == "chifrada") { double b = best.b; g.At(s.dsp, () => g.boi?.SetMove("tonto", b, 1.5f)); }
                    Meter(+1);
                    g.events.RaiseFightJudge(new JudgeEvent { source = "fight", index = ph.resp.IndexOf(best), act = best.act, j = j, sb = sb, dsp = s.dsp, midi = best.m, pos = HitPoint(), train = ph.train, err = err });
                    var pp = g.stage.tonPos + Vector3.up * 2.4f; var bp = g.stage.boiPos + Vector3.up * (2f * Sizes.Boi);
                    g.At(s.dsp, () => { g.JudgePop(j, pp, "#F2E2C4"); g.stage.Kick(j == Judgement.Espelho ? 6 : 3); });
                    return true;
                }
                double rel = sbP - ph.P;
                if (rel >= 12 && rel < 14.25 && ph.focus == null) { Florear(ph, act, heard); return true; }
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
                    g.AddScore(20); Meter(0.12f); g.feverHit?.Invoke(jj);   // V4 C3: pisada no tempo na ENTRADA conta pra corrente do FEVER
                    ph.entN = ph.lastEnt == q.sb - 1 ? ph.entN + 1 : 1; ph.lastEnt = q.sb;
                    if (ph.entN % 4 == 0) { g.AddScore(80); g.st.povo++; var pp = g.stage.tonPos + Vector3.up * 2.4f; g.At(s2.dsp, () => g.Reward("FLOREIO!")); }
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
            g.AddScore(j == Judgement.Espelho ? 60 : 30, g.stage.tonPos + Vector3.up * 2.2f, "floreio");
            if (j == Judgement.Espelho || j == Judgement.Bom) g.feverHit?.Invoke(j);   // V4 C3: floreio no tempo conta pro FEVER
            ph.flo.Add(q.sb);
            string fig = null; int n = ph.flo.Count;
            if (n >= 4) { bool ok = true; for (int i = n - 3; i < n; i++) if (Math.Abs(ph.flo[i] - ph.flo[i - 1] - 0.5) > 0.01) ok = false; if (ok) fig = "BALANCO"; }
            if (fig == null && n >= 3) { bool ok = true; for (int i = n - 2; i < n; i++) if (Math.Abs(ph.flo[i] - ph.flo[i - 1] - 1) > 0.01) ok = false; if (ok) fig = "PISADA"; }
            if (fig != null && ph.lastFig != fig) { ph.lastFig = fig; g.AddScore(200); var pp = g.stage.tonPos + Vector3.up * 2.6f; string f = fig; g.At(s.dsp, () => g.Reward(f + "!")); }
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
            g.events.RaiseFightJudge(new JudgeEvent { source = "fight", index = ph.resp.IndexOf(r), act = r.act, j = Judgement.Raspou, wrong = true, train = ph.train, why = "lado", sb = sb, dsp = s.dsp, midi = r.m, pos = HitPoint(), err = err });
            var pp = g.stage.tonPos + Vector3.up * 2.4f; bool tr = ph.train;
            g.At(s.dsp, () => g.Pop(tr ? "PRO OUTRO LADO!" : "TORTO!", pp, "#FFD23F"));
        }

        void Miss(Phrase ph, Resp r, string why)
        {
            ph.perfect = false; r.j = Judgement.Miss; g.st.chain = 0; g.st.mult = 1; g.PublishScore();   // erro quebra a corrente
            double eOff = double.NaN, lim = r.wide ? g.Win.dodgeEarly : g.Win.raspou;
            if (why == "perdeu") { double e = lastPress - g.HeardOf(r.b); if (e < -lim && e >= -g.Spb(r.b) - lim) eOff = e; }
            if (why == "perdeu" && double.IsNaN(eOff)) lastMiss = new JudgeEvent { source = "fight", index = ph.resp.IndexOf(r), act = r.act, j = Judgement.Miss, sb = r.b, pos = HitPoint(), why = "tarde" };
            g.events.RaiseFightJudge(new JudgeEvent { source = "fight", index = ph.resp.IndexOf(r), act = r.act, j = Judgement.Miss, sb = g.SbNow, dsp = AudioSettings.dspTime, pos = HitPoint(), train = ph.train, why = why, err = eOff });
            g.JudgePop(Judgement.Miss, g.stage.tonPos + Vector3.up * 2.4f, "#E8879C");
            Meter(-1);
            if (ph.train || g.Assist >= 2) { g.tonho?.SetMove("tropeco", g.SbNow, 1.5f); return; }   // V4 (C1/C2): treino e assistencia nao tiram folego
            var M = data.Move(r.move);
            if (M != null && M.hurt)
            {   // Rodada 4: levar o golpe do Boi = rebobinar curto (sem folego)
                g.tonho?.SetMove("tropeco", g.SbNow, 2);
                g.Sfx("tum", AudioSettings.dspTime + 0.01, 0.5f);
                g.critical?.Invoke("briga:" + r.move, r.b, "resp:" + ph.P + ":" + ph.resp.IndexOf(r));
            }
            else g.tonho?.SetMove("tropeco", g.SbNow, 1f);   // passo que nao fere: so pontos/corrente (o pre-arme precisa ser desfeito)
        }

        void Meter(float d) => crowd = Mathf.Clamp01(crowd + d * 0.08f);

        // ------------------------------------------------------------ quadro a quadro
        public void Tick(float dt, double sb)
        {
            Stage(sb);
            var ph = At(sb); if (ph == null) return;
            double rel = sb - ph.P;
            if (g.auto) AutoFloreio(ph, rel);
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
                    else if (g.auto && g.Heard >= g.HeardOf(r.b) - 0.005 && !g.BotSkip(r) && g.BotOnce(r)) Press(r.act == "dir" ? r.dir : r.act == "dirAny" ? "R" : r.act, g.HeardOf(r.b) + g.BotErr());
                }
            }
            if (rel >= 14 && !ph.posed && ph.focus == null) Pose(ph);
        }

        /// <summary>Bot humano (autoMiss/autoSd): pisa no tempo na ENTRADA (rel 0..3) e floreia no improviso (rel 12..14).</summary>
        void AutoFloreio(Phrase ph, double rel)
        {
            int k = (int)Math.Floor(rel + 0.05);
            bool ent = k >= 0 && k < 4, flo = k >= 12 && k <= 14 && ph.focus == null;
            if (!ent && !flo) return;
            double b = ph.P + k; if (g.Heard < g.HeardOf(b) - 0.005) return;
            string key = "flo:" + ph.P + ":" + k;
            if (g.BotSkip(key) || !g.BotOnce(key)) return;
            Press("golpe", g.HeardOf(b) + g.BotErr());
        }

        void Pose(Phrase ph)
        {
            ph.posed = true;
            bool ok = ph.resp.TrueForAll(r => r.state == "ok");
            var pp = g.stage.tonPos + Vector3.up * 3f;
            g.Pop(ok ? ph.pose.name : "VAI, TONHO!", pp, ok ? "#" + ColorUtility.ToHtmlStringRGB(ph.pose.color) : "#8a84a0");
            g.tonho?.SetMove(ok ? "mesura" : "pisada", ph.P + 14, 2);
            if (ok && !ph.tied) { ph.tied = true; TieNext(ph.sec); g.AddScore(400, g.stage.boiPos + Vector3.up * (2.6f * Sizes.Boi), "fita"); g.st.povo++; }
            // Rodada 4: sem folego (antes a pose perfeita devolvia 1)
        }

        // ------------------------------------------------------------ fitas do Boi (protoF GM.tieNext): ate a cota da roda
        void TieNext(string sec)
        {
            if (g.st.tied >= Math.Min(24, RibbonQuota(sec))) return;
            g.st.tied++; g.PublishScore();
            var pp = g.stage.boiPos + Vector3.up * (2.6f * Sizes.Boi); int n = g.st.tied;
            g.Pop("FITA " + n + "/24", pp, "#FFC233");
            g.Sfx("triangulo", AudioSettings.dspTime + 0.02, 0.5f, 1 + (n % 5) * 0.12f);
            if (n % 2 == 0) g.st.povo++;
        }

        // ------------------------------------------------------------ finishers dos focos da briga (protoF fight.js)
        double finB0 = double.NaN; string finBoi;
        public bool OnFocusSuccess(string what, double sb)
        {
            switch (what)
            {
                case "lacoDeReis": Finisher(sb, "rodopio"); for (int i = 0; i < 3; i++) TieNext(SecAt(sb - 2) ?? "bossA"); g.Caption("LAÇO DE REIS!"); break;
                case "ciranda": Finisher(sb, "rodopio"); for (int i = 0; i < 3; i++) TieNext(SecAt(sb - 2) ?? "bossB"); g.Caption("CIRANDA!"); break;
                case "boiCaiu":
                    TieNext("bossC"); g.st.boiDown = true; g.st.boiDownSb = sb; g.Caption("O BOI CAIU!");
                    g.boi?.SetMove("cai", sb, 1.5f); break;
                default: return false;
            }
            g.events.RaiseFight(new FightEvent { kind = "finisher", move = what, sb = sb, dsp = AudioSettings.dspTime });
            return true;
        }

        /// <summary>2 compassos fixos a partir da linha de compasso da saida: estocada (close), fitas voando e o Boi rodando, mesura.</summary>
        void Finisher(double sb, string boiMove)
        {
            double b0 = Math.Round(sb / 2) * 2; finB0 = b0; finBoi = boiMove;
            g.tonho?.SetMove("estocada", b0 + 1, 2);
            g.At(g.cond.DspOfSb(b0 + 2), () => g.tonho?.SetMove("mesura", b0 + 2, 2));
            g.At(g.cond.DspOfSb(b0), () => g.boi?.SetMove(boiMove, b0, 4));
            var pp = C + Vector3.up * 2.2f;
            g.At(g.cond.DspOfSb(b0 + 1), () => { g.Pop("✦", pp, "#FFC233"); g.stage.Kick(6); });
        }

        // posicoes na roda (protoF FT.stage3D): frente a frente; a cada frase os dois rodam 1/8 da roda (em degraus de
        // batida na ENTRADA); a investida atravessa a roda e troca os lados; o Tonho esquiva para o lado da seta
        Vector3 axis0;
        void Stage(double sb)
        {
            double k = 0; int sw = 0; float invE = -1; string sec = SecAt(sb);
            if (sec == null) foreach (var p in phrases) if (p.P > sb) { if (p.P - sb > 16) return; sec = p.sec; break; }   // antes de uma roda: ja no lugar dela
            // REV_BOI #8: so se a roda esta perto (16 batidas); no fim do largo (sb 124) a proxima roda esta a ~68 batidas e o Boi
            // ia 1 quadro para la (253 u) antes do StageBoiRun retomar
            if (sec == "boi") { C = boiC; axis0 = boiAxis; } else { C = arenaC; axis0 = arenaAxis0; }
            foreach (var p in phrases)
            {
                if (p.sec != sec) continue;
                if (sb >= p.P) k += LBMath.Smooth((float)(Math.Floor(Math.Min(2, sb - p.P)) / 2));
                foreach (var rr in p.resp)
                {
                    if (rr.move != "investida") continue;
                    if (sb >= rr.b + 0.5) sw++; else if (sb >= rr.b - 0.5) invE = Mathf.Clamp01((float)(sb - (rr.b - 0.5)));
                }
            }
            float th = (float)((Math.Max(0, k - 1)) * Math.PI / 4) + sw * Mathf.PI;   // a 1a frase fica no eixo de chegada
            axis = Quaternion.AngleAxis(-th * Mathf.Rad2Deg, Vector3.up) * axis0;
            float dk = (float)((sb - dodgeT0) / 1.0);
            float dodge = dk >= 0 && dk < 1 ? Mathf.Sin(dk * Mathf.PI) * 1.4f * dodgeDir : 0;
            var side = new Vector3(axis.z, 0, -axis.x);
            float sp = spacing * (0.5f + 0.5f * Sizes.Boi);   // BoiScale: so o lado do Boi cresce
            var ton = C - axis * sp + side * dodge;
            var boi = C + axis * sp;
            if (invE >= 0)
            {   // investida: o Boi passa ao lado do Tonho (que sai de capa) e os lados ficam trocados
                float e = invE * invE * (3 - 2 * invE);
                boi = C + axis * (sp - e * 2 * sp) + side * (1.2f * Sizes.Boi * Mathf.Sin(invE * Mathf.PI));   // BOI-ARTE: folga para o Boi 1.35
                // CAMERA: o Tonho tambem cruza (antes ficava e teleportava 2x spacing quando o eixo vira); passa por fora (-side)
                ton = C + axis * (-sp + e * 2 * sp) + side * (dodge - 1.8f * Mathf.Sin(invE * Mathf.PI));
            }
            if (g.boi != null) g.boi.DanceIdle = g.st.boiDown ? "caido" : "bambole";   // PANCADA: o Boi cai e fica
            bool ciranda = sec == "bossB" && InFight(sb);
            Cordoes(ciranda); g.stage.ringRun = ciranda;
            if (ciranda)
            {   // V3 10 CIRANDA (protoF SG.ringAt): o Tonho corre no anel em volta do Boi (1 volta a cada 16 batidas, as setas
                // escolhem o sentido); o Boi fica no meio e investe pelo raio na direcao dele
                var (rp, rf) = RingAt(sb, ton);
                // BOI-ARTE: a investida vai e VOLTA (seno), sem depender da troca de eixo (que fazia o Boi saltar 3 u num quadro)
                float lunge = invE >= 0 ? Mathf.Sin(invE * Mathf.PI) * 5.3f : 0;
                var toT = rp - C; toT.y = 0; var dT = toT.sqrMagnitude > 1e-4f ? toT.normalized : axis;
                // o Boi investe pelo raio mas para antes do Tonho: saia do Boi 1.35 (2.1*BS) + o corpo do Tonho (0.4)
                float maxL = Mathf.Max(0, toT.magnitude - (2.1f * Sizes.Boi + 0.4f));
                ton = rp; boi = C + dT * Mathf.Min(lunge, maxL);
                (ton, boi) = Glide(ton, boi, sb);
                g.stage.tonPos = ton; g.stage.boiPos = boi; g.stage.fightCenter = C; g.stage.fightAxis = axis; g.stage.fightPhrase0 = firstPhraseSb;
                g.tonho?.SetPose(ton, rf, 0, 0, 0);
                g.boi?.SetPose(boi, dT, 0, 0, 0);
                return;
            }
            (ton, boi) = Glide(ton, boi, sb);
            g.stage.tonPos = ton; g.stage.boiPos = boi; g.stage.fightCenter = C; g.stage.fightAxis = axis; g.stage.fightPhrase0 = firstPhraseSb;
            g.tonho?.SetPose(ton, (boi - ton).normalized, 0, 0, 0);
            g.boi?.SetPose(boi, (ton - boi).normalized, 0, 0, 0);
        }

        double ringLast = double.NaN; float ringA, ringDir = 1, ringR = -1;
        // BOI-ARTE/CAMERA: nenhum dos dois anda mais que 10 u por batida (a investida cruza ~7,5 u em 1 batida); salto grande
        // (outra roda, rebobinar, sb voltou) e teletransporte de verdade e passa direto
        Vector3 lastTon, lastBoi; double lastGlideSb = double.NaN;
        (Vector3, Vector3) Glide(Vector3 ton, Vector3 boi, double sb)
        {
            double dsb = sb - lastGlideSb;
            if (!double.IsNaN(lastGlideSb) && dsb > 0 && dsb < 0.5)
            {
                float mx = (float)(10 * dsb);
                if ((boi - lastBoi).magnitude < 8) boi = Vector3.MoveTowards(lastBoi, boi, mx);
                if ((ton - lastTon).magnitude < 8) ton = Vector3.MoveTowards(lastTon, ton, mx);
            }
            lastTon = ton; lastBoi = boi; lastGlideSb = sb;
            return (ton, boi);
        }

        (Vector3 pos, Vector3 fwd) RingAt(double sb, Vector3 from)
        {
            if (double.IsNaN(ringLast) || Math.Abs(sb - ringLast) > 1) { ringA = Mathf.Atan2(from.z - C.z, from.x - C.x); ringLast = sb; if (ringR < 0) ringR = ringOutR; }
            float st = g.input ? g.input.Steer : 0;
            if (Mathf.Abs(st) > 0.3f) ringDir = st > 0 ? 1 : -1;
            float dsb = (float)(sb - ringLast); ringLast = sb; ringA += ringDir * dsb * Mathf.PI * 2 / 16;
            float want = g.st.ringIn ? ringInR : ringOutR; float mx = Mathf.Max(0.02f, dsb * 4f); ringR += Mathf.Clamp((want - ringR) * 0.35f, -mx, mx);   // CAMERA: troca de cordao sem pulo (no max 4 u por batida)
            var pos = new Vector3(C.x + Mathf.Cos(ringA) * ringR, C.y, C.z + Mathf.Sin(ringA) * ringR);
            var fwd = new Vector3(-Mathf.Sin(ringA) * ringDir, 0, Mathf.Cos(ringA) * ringDir);
            return (pos, fwd);
        }

        // os dois cordoes no chao (o de agora aceso: dentro creme, fora ouro; o outro apagado): a troca tem que se ler de cima
        GameObject[] cordoes; Material[] cordMat;
        void Cordoes(bool on)
        {
            if (cordoes == null)
            {
                if (!on) return;
                cordoes = new GameObject[2]; cordMat = new Material[2];
                for (int i = 0; i < 2; i++)
                {
                    float r = i == 0 ? ringInR : ringOutR;
                    var go = new GameObject(i == 0 ? "Cordao_Dentro" : "Cordao_Fora"); go.transform.SetParent(transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = Annulus(r - 0.13f, r + 0.13f, 64);
                    cordMat[i] = new Material(PsxMaterials.Lit(Color.white, 1)); cordMat[i].SetFloat("_Cull", 0);
                    var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = cordMat[i]; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    cordoes[i] = go;
                }
            }
            for (int i = 0; i < 2; i++)
            {
                cordoes[i].SetActive(on); if (!on) continue;
                cordoes[i].transform.position = new Vector3(C.x, C.y + 0.22f, C.z);   // protoF 0,22: acima do chao pintado da roda
                bool cur = (i == 0) == g.st.ringIn;
                var col = cur ? (i == 0 ? LBMath.Hex("#E8D8B0") : LBMath.Hex("#E8B04A")) : LBMath.Hex("#5A5478");
                cordMat[i].SetColor("_BaseColor", col);
            }
        }

        static Mesh Annulus(float r0, float r1, int n)
        {
            var v = new Vector3[n * 2]; var t = new int[n * 12];   // as duas faces (o PSX Lit pode cortar a de tras)
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2 / n; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v[i * 2] = d * r0; v[i * 2 + 1] = d * r1;
                int j = (i + 1) % n;
                t[i * 6] = i * 2; t[i * 6 + 1] = j * 2; t[i * 6 + 2] = i * 2 + 1;
                t[i * 6 + 3] = i * 2 + 1; t[i * 6 + 4] = j * 2; t[i * 6 + 5] = j * 2 + 1;
            }
            for (int k = 0; k < n * 6; k += 3) { t[n * 6 + k] = t[k]; t[n * 6 + k + 1] = t[k + 2]; t[n * 6 + k + 2] = t[k + 1]; }
            var m = new Mesh { name = "Cordao", vertices = v, triangles = t }; m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }
}
