using System;
using LevantaBoi.Core;
using UnityEngine;

namespace LevantaBoi.Gameplay
{
    /// <summary>
    /// A corrida (porte de js/game/run.js, V3): direcao analogica em +-3,5 u, fitas que tocam a toada (coleta
    /// preditiva no grid), obstaculos na batida (pulo, golpe no mascarado), swoop e linha completa.
    /// O mundo anda em tb; o som fica em sb.
    /// </summary>
    public sealed class RunSystem
    {
        public const float XMAX = 3.5f, TON_W = 0.28f, RAD = 0.62f;
        readonly GameContext g;
        double lastLook = -1e9;
        float swoopX; double swoopSb, lastSwoop = double.NegativeInfinity; string swoopClip;
        public Vector3 Pos, Fwd = Vector3.right, Side = Vector3.back;
        public float Lean, JumpY, Bank;

        public RunSystem(GameContext ctx) { g = ctx; }

        public void Reset(double sb) { lastLook = sb - 0.25; swoopX = g.st.x; swoopSb = sb; }

        /// <summary>V4 (C6): no Cortejo (1o clipe, sb &lt; 48) a fita pega com 0,8 u.</summary>
        static float Rad(Fita f) => f.b < 48 ? 0.8f : RAD;

        float PredictX(double dt) => Mathf.Clamp(g.st.x + g.st.v * (float)dt, -XMAX, XMAX);

        // ------------------------------------------------------------ lookahead (cada semicolcheia, ~120 ms antes)
        public void Lookahead(double sb, double dsp)
        {
            if (sb <= lastLook + 1e-6) return; lastLook = sb;
            var ch = g.chart; if (ch == null) return;
            double now = AudioSettings.dspTime;
            foreach (var f in ch.fitas)
            {
                if (f.b < sb - 1e-6) continue; if (f.b > sb + 1e-6) break;
                if (f.state != ItemState.None || f.sched || g.Mode != GamePhase.Run) continue;
                float xp = PredictX(Math.Max(0, dsp - now));
                if (Mathf.Abs(xp - f.x) < Rad(f) + (f.gold ? 0.1f : 0)) { f.sched = true; Collect(f, dsp, true); }
            }
            foreach (var o in ch.obst)
            {
                if (o.state != ItemState.None) continue;
                double d = o.b - sb;
                if (o.auto)
                {   // automatico (varal, Rodada 5: platibanda/cesto fora da tensao): o Tonho pula sozinho meio tempo antes, so animacao
                    // (sem julgamento nem erro). O espelho de chao (Feel/PressPads) mostra a passagem; o cesto ainda e chutado pelo Boi.
                    if (o.kind == "cesto" && Math.Abs(sb - o.kick) < 1e-6) g.Sfx("casco", dsp, 0.8f);
                    if (Math.Abs(d - g.CueLead) < 1e-6 && (o.hasX || o.kind != "cesto")) g.events.RaiseRunObstacleWarn(Warn(o, sb, dsp, false, true));
                    if (Math.Abs(d - 0.5) < 1e-6) { var oo = o; double t0 = o.b - 0.45; g.At(dsp, () => { if (oo.state != ItemState.None) return; g.st.jumpT0 = t0; g.st.jumpLen = 0.9f; g.tonho?.SetMove("salto", t0, 0.9f); }); }
                    continue;
                }
                if (o.tension)
                {   // Rodada 5, momento de tensao: coracao (bumbo grave, tum-tum) em cada batida da contagem e o prato invertido que
                    // termina NA tecla. Sem zabumba/chocalho de aviso: a contagem e o coracao. A marca e a tecla 3D (Feel).
                    if (o.kind == "cesto" && Math.Abs(sb - o.kick) < 1e-6) g.Sfx("casco", dsp, 0.8f);
                    double st0 = TensionStart(o);
                    if (d > 0.99 && Math.Abs(d - Math.Round(d)) < 1e-6 && sb > st0 + 1e-6)
                    {
                        float v = d < 1.01 ? 0.9f : 0.7f;
                        g.Sfx("coracao", dsp, v); g.Sfx("coracao", dsp + 0.25 * g.Spb(sb), v * 0.5f, 1.08f);
                    }
                    if (Math.Abs(d - 2) < 1e-6)
                    {
                        var rc = g.sfx ? g.sfx.Get("pratoInv").clip : null;
                        if (rc) { double end = g.cond.DspOfSb(o.b); if (end - rc.length > dsp - 0.05) g.Sfx("pratoInv", end - rc.length, 0.6f); }
                    }
                    if (Math.Abs(d - g.CueLead) < 1e-6) g.events.RaiseRunObstacleWarn(Warn(o, sb, dsp, true, false, true));
                    continue;
                }
                if (o.kind == "cesto" && Math.Abs(sb - o.kick) < 1e-6) { g.Sfx("casco", dsp, 0.8f); g.events.RaiseRunObstacleWarn(Warn(o, sb, dsp, true)); }
                else if ((Math.Abs(d - 2) < 1e-6 || Math.Abs(d - 1) < 1e-6) && o.kind != "cesto")
                {
                    bool one = Math.Abs(d - 1) < 1e-6;
                    g.Sfx("zab", dsp, one ? 0.55f : 0.4f, one ? 1.12f : 1f);
                }
                if (o.kind != "cesto" && Math.Abs(d - g.CueLead) < 1e-6)
                {   // PLAYTEST_1 P3: a marca no objeto sai CueLead batidas antes (FACIL 3); os zabumbas continuam em 2 e 1
                    g.events.RaiseRunObstacleWarn(Warn(o, sb, dsp, o.jumpable || o.golpe));
                }
                if (o.kind == "cesto" && (Math.Abs(d - 2) < 1e-6 || Math.Abs(d - 1) < 1e-6)) g.Sfx("chocalho", dsp, 0.6f, Math.Abs(d - 1) < 1e-6 ? 1.26f : 1f);
            }
        }

        void Collect(Fita f, double dsp, bool honest)
        {
            var st = g.st;
            f.state = ItemState.Got; st.chain++; st.maxChain = Math.Max(st.maxChain, st.chain); st.mult = GameState.MultOf(st.chain);
            if (st.chain % 8 == 0) g.At(dsp, () => { g.Reward("LINHA!"); g.stage.Kick(3); if (g.Mode != GamePhase.Focus) g.tonho?.SetMove("giro", f.b, 1); });
            var pos = g.track.Lateral((float)g.beatMap.TB(f.b), f.x) + Vector3.up * 0.8f;
            g.AddScore(f.gold ? 500 : 10, pos, f.gold ? "ouro" : "fita");   // a corrente ja multiplica dentro do AddScore
            g.PlayNote(f.b, dsp, honest ? (f.gold ? 1f : 0.85f) : 0.5f, f.m);
            if (f.gold) g.Sfx("triangulo", dsp, 0.5f, 1.5f);
            g.events.RaiseRunCollect(new NoteEvent { sb = f.b, dsp = dsp, midi = f.m, vel = honest ? 0.85f : 0.5f, gold = f.gold, pos = pos, line = f.line });
            if (f.line >= 0 && g.chart.LineComplete(f.line))
            {
                g.AddScore(200);
                g.events.RaiseRunLineFull(new NoteEvent { sb = f.b, dsp = dsp, line = f.line, pos = pos });
                g.At(dsp, () => g.stage.Kick(10));   // V4: o grito LINHA! e a cada 8 fitas seguidas
            }
        }

        // ------------------------------------------------------------ entrada
        string CtxAct(double heard)
        {
            var w = g.Win;
            foreach (var o in g.chart.obst)
            {
                if (o.state != ItemState.None || !o.golpe) continue;
                double d = heard - g.HeardOf(o.b);
                if (d > -0.55 && d < w.raspou + 0.05 && Mathf.Abs(g.st.x - o.x) < o.w + 1.0f) return "golpe";
            }
            return "ginga";
        }

        Vector3 ObstPos(Obstacle o) => g.track.Sample((float)g.beatMap.TB(o.b)).Lateral(o.hasX ? o.x : 0);
        ObstacleWarnEvent Warn(Obstacle o, double sb, double dsp, bool press, bool auto = false, bool tension = false)
        {
            var fr = g.track.Sample((float)g.beatMap.TB(o.b));
            return new ObstacleWarnEvent { sb = sb, dsp = dsp, kind = o.kind, side = Math.Sign(o.x), hitSb = o.b, press = press, pos = fr.Lateral(o.hasX ? o.x : 0), right = fr.side, fwd = fr.tangent, halfW = o.w, auto = auto, tension = tension };
        }

        // ------------------------------------------------------------ Rodada 5: momentos de tensao
        /// <summary>Inicio da contagem: TensionLead batidas antes (FACIL 5), mas nunca antes de um obstaculo de DESVIO (carroca) ter passado.</summary>
        public double TensionStart(Obstacle o)
        {
            double s = o.b - g.TensionLead;
            foreach (var p in g.chart.obst)
                if (p != o && !p.auto && !RunChart.IsKeyObstacle(p) && p.b < o.b && p.b > s - 1e-6) s = Math.Max(s, p.b + 0.25);
            return s;
        }
        public static string VerbOf(Obstacle o) => o.kind == "masc" ? "GOLPE!" : o.kind == "cesto" ? "REBATE!" : "PULA!";
        void Tension(string kind, Obstacle o, double sb, double dsp)
        {
            var fr = g.track.Sample((float)g.beatMap.TB(o.b));
            g.events.RaiseTension(new TensionEvent
            {
                kind = kind, id = o.id, where = "run", obj = o.kind, act = o.golpe ? "golpe" : "ginga", verb = VerbOf(o), sb = sb, dsp = dsp,
                startSb = TensionStart(o), hitSb = o.b, endSb = o.b, pos = fr.Lateral(o.hasX ? o.x : g.st.x), right = fr.side, fwd = fr.tangent,
            });
        }

        // PLAYTEST_1 (lider): o obstaculo de tecla que fecha sem ser vencido avisa o HUD/juice. RunJump ok=false, sb = hitSb,
        // pos = obstaculo, target = "cedo" (apertou antes da janela, ate 1 batida), "nenhum"; um aperto logo depois do fechamento
        // (ate 1/2 batida) manda um 2o RunJump ok=false target "tarde" para o mesmo obstaculo.
        double lastPressHeard = double.NegativeInfinity; Obstacle lastMissed;
        void MissCue(Obstacle o, double sb)
        {
            if (!(o.jumpable || o.golpe)) return;
            double d = lastPressHeard - g.HeardOf(o.b), spbH = g.Spb(o.b);
            string why = d < -g.Win.dodgeEarly - 0.05 && d >= -spbH - g.Win.dodgeEarly ? "cedo" : "nenhum";
            lastMissed = o;
            g.events.RaiseRunJump(new ActionEvent { sb = o.b, dsp = AudioSettings.dspTime, pos = ObstPos(o), ok = false, target = why, err = why == "cedo" ? d : double.NaN });
        }
        void LateCheck(double heard)
        {
            var o = lastMissed; if (o == null) return;
            double d = heard - g.HeardOf(o.b);
            if (d > 0 && d <= g.Win.dodgeLate + 0.5 * g.Spb(o.b)) g.events.RaiseRunJump(new ActionEvent { sb = o.b, dsp = AudioSettings.dspTime, pos = ObstPos(o), ok = false, target = "tarde", err = d });
            lastMissed = null;
        }

        public void Press(string act, double heard)
        {
            if (act == "L" || act == "R") return;
            if (HitStop.Slow) HitStop.EndSlow();   // Rodada 5: a tecla quebra a camera lenta da tensao (o passo do Tonho anda no relogio real)
            LateCheck(heard); lastPressHeard = heard;
            if (g.oneButton) act = CtxAct(heard);
            var st = g.st; var w = g.Win; var ch = g.chart;
            if (act == "golpe")
            {
                foreach (var o in ch.obst)
                {
                    if (o.state != ItemState.None || !o.golpe) continue;
                    double d = heard - g.HeardOf(o.b);
                    if (d > -0.55 && d < w.raspou + 0.05 && Mathf.Abs(st.x - o.x) < o.w + 1.0f)
                    {
                        o.struck = true;
                        var j = w.Judge(Math.Max(0, Math.Abs(d) - 0.25)); if (j == Judgement.Miss) j = Judgement.Raspou;
                        var q = g.Quantize(heard); var s = g.SchedAt(q.sb);
                        g.PlayNote(q.sb, s.dsp, 1); g.Sfx("espadas", s.dsp, 0.9f);
                        g.tonho?.SetMove("golpe", q.sb, 1);
                        g.events.RaiseRunGolpe(new ActionEvent { sb = q.sb, dsp = s.dsp, pos = Pos, target = o.id, ok = true });
                        var pp = Pos + Vector3.up * 2.2f;
                        g.At(s.dsp, () => { g.JudgePop(j, pp, "#E8F7FF"); g.stage.Kick(7); HitStop.Freeze(0.05, g.SbNow); });
                        g.AddScore(250, ObstPos(o) + Vector3.up * 1.6f, "mascarado");
                        if (o.tension) Tension("ok", o, q.sb, s.dsp);
                        return;
                    }
                }
                var q2 = g.Quantize(heard); var s2 = g.SchedAt(q2.sb);
                if (q2.sb == st.lastStrikeSb) return; st.lastStrikeSb = q2.sb;
                g.PlayNote(q2.sb, s2.dsp, 0.45f);
                g.tonho?.SetMove("golpe", q2.sb, 1);
                g.events.RaiseRunGolpe(new ActionEvent { sb = q2.sb, dsp = s2.dsp, pos = Pos });
                return;
            }
            // ginga = pulo; no cesto que cai, CONTRA no impacto (protoF run.js V3/V4 C6: amarra fita, ESTRELA!, conta para o FEVER)
            var qj = g.Quantize(heard); var sj = g.SchedAt(qj.sb);
            foreach (var o in ch.obst)
            {
                if (o.state != ItemState.None || o.kind != "cesto" || !o.hasX || o.auto) continue;
                double d = heard - g.HeardOf(o.b);
                if (Math.Abs(d) > w.contra * 1.6 || Mathf.Abs(st.x - o.x) >= 1.2f) continue;
                o.state = ItemState.Ok; st.contras++;
                double cb = Math.Max(o.b, qj.sb); var sc = g.SchedAt(cb);
                g.Sfx("espadas", sj.dsp, 0.9f); g.PlayNote(o.b, sc.dsp, 1);
                g.AddScore(300, ObstPos(o) + Vector3.up * 1.2f, "contra"); if (st.tied < 24) st.tied++; g.PublishScore();
                g.tonho?.SetMove("cruzado", o.b, 1);
                var op = ObstPos(o) + Vector3.up * 1.5f;
                g.events.RaiseRunGolpe(new ActionEvent { sb = cb, dsp = sc.dsp, pos = op, target = o.id, ok = true });
                g.At(sj.dsp, () => { g.Pop("ESTRELA!", op, "#E8F7FF"); g.stage.Kick(7); HitStop.Freeze(0.06, g.SbNow); });
                if (o.tension) Tension("ok", o, cb, sc.dsp);
                return;
            }
            st.jumpT0 = g.SbOfHeard(heard); st.jumpLen = 0.9f;
            bool over = false, onTime = false; Vector3 at = Pos; double jErr = double.NaN; Obstacle tOk = null;
            foreach (var o in ch.obst)
            {
                if (o.state != ItemState.None || !o.jumpable || o.auto) continue;   // Rodada 5: o automatico nao e julgado nem pontua
                double d = heard - g.HeardOf(o.b);
                if (d >= -w.dodgeEarly - 0.05 && d <= w.dodgeLate + 0.04)
                {
                    o.jumped = true; over = true; if (o.tension) tOk = o;
                    if (Math.Abs(d) <= w.bom) { onTime = true; at = ObstPos(o); }
                    if (double.IsNaN(jErr) || Math.Abs(d) < Math.Abs(jErr)) jErr = d;   // PLAYTEST_1 P3: no lugar e na hora certa = buff
                }
            }
            g.Sfx("ganza", sj.dsp, 0.8f); g.Sfx("sino", sj.dsp, 0.25f, 1.5f);
            g.tonho?.SetMove("salto", qj.sb, 0.9f);
            // ok = pulo de verdade; target "notempo" = venceu um obstaculo dentro do BOM, null = venceu, "vazio" = pulou sem obstaculo
            // (o vazio nao conta pro FEVER nem pra nota do clipe). ok=false = aviso de erro (MissCue: cedo/nenhum/tarde).
            g.events.RaiseRunJump(new ActionEvent { sb = qj.sb, dsp = sj.dsp, pos = onTime ? at : Pos, ok = true, target = onTime ? "notempo" : over ? null : "vazio", err = over ? jErr : 0 });
            if (onTime) { g.AddScore(150, at + Vector3.up * 1.2f, "notempo"); g.At(sj.dsp, () => g.Reward("NO TEMPO!")); }
            g.stage.Kick(5);
            if (tOk != null) Tension("ok", tOk, qj.sb, sj.dsp);
        }

        // ------------------------------------------------------------ quadro a quadro
        public void Update(float dt, double sb, float tb, bool active)
        {
            var st = g.st; var ch = g.chart;
            if (active)
            {
                const float vmax = 9, acc = 30, dec = 60;
                float sgn = g.stage.steerSign;
                float steer = g.auto ? 0 : (g.input ? g.input.Steer : 0);
                if (g.auto) AutoSteer(sb);
                else if (Mathf.Abs(steer) > 0.05f) { float s = steer * sgn; float a = Mathf.Sign(s) != Mathf.Sign(st.v) && st.v != 0 ? acc + dec : acc; st.v = Mathf.Clamp(st.v + s * a * dt, -vmax, vmax); }
                else { float dv = dec * dt; st.v = Mathf.Abs(st.v) <= dv ? 0 : st.v - Mathf.Sign(st.v) * dv; }
                if (!g.auto)
                {
                    bool brinc = g.cond.Latency.brincante;
                    foreach (var f in ch.fitas)
                    {
                        if (f.state != ItemState.None || f.b <= sb - 0.1) continue; if (f.b >= sb + 0.75) break;
                        if (Mathf.Abs(f.x - st.x) < (brinc ? 0.6f : 0.3f)) st.v += (f.x - st.x) * (brinc ? 14 : 6) * dt * 4;
                        break;
                    }
                }
                st.x += st.v * dt;
                if (Mathf.Abs(st.x) > XMAX) { st.x = Mathf.Sign(st.x) * XMAX; st.v = 0; }
                if (Mathf.Sign(st.v) != Mathf.Sign(st.x - swoopX) || Mathf.Abs(st.v) < 0.5f) { swoopX = st.x; swoopSb = sb; }
                else if (Mathf.Abs(st.x - swoopX) > 4.5f && sb - swoopSb < 1 && sb - lastSwoop >= 8)
                {   // V4 (C6, protoF): balanco = 4,5 u em 1 batida, recarga de 8 batidas, grito so na 1a vez de cada clipe
                    lastSwoop = sb; g.AddScore(50); g.stage.Kick(3);
                    if (g.stage.clipId != swoopClip) { swoopClip = g.stage.clipId; g.Reward("BALANÇO!"); }
                    swoopX = st.x; swoopSb = sb;
                }
            }
            var fr = g.track.Sample(tb);
            Fwd = fr.tangent; Side = fr.side; Bank = fr.bank;
            Pos = fr.pos + fr.side * st.x;
            float jy = 0;
            // Pulo marcado para um instante que ainda nao chegou (k < 0) espera, nao cancela: o pulo automatico do varal marca t0 = b - 0,45
            // num callback que dispara em ~b - 0,5, e o pulo do piloto/tecla marca t0 no tempo OUVIDO, que pode estar a frente do cond.Sb.
            // Antes, k < 0 zerava o jumpT0 e o Tonho nunca saia do chao (bug do playtest: "atravessa os varais").
            if (!double.IsNaN(st.jumpT0)) { double k = (sb - st.jumpT0) / st.jumpLen; if (k >= 1 || k < -1) st.jumpT0 = double.NaN; else if (k > 0) jy = Mathf.Sin((float)k * Mathf.PI) * 1.25f; }
            JumpY = jy; Lean = Mathf.Clamp(-st.v * 3f * Mathf.Deg2Rad, -0.5f, 0.5f);
            if (!active) return;
            // Rodada 5: a contagem da tensao comeca (pelo quadro, para tambem pegar a volta do rebobinar que cai em cima do inicio)
            foreach (var o in ch.obst)
            {
                if (!o.tension || o.tensionOn || o.state != ItemState.None) continue;
                if (sb >= TensionStart(o) - 0.02 && sb < o.b) { o.tensionOn = true; Tension("start", o, sb, AudioSettings.dspTime); }
            }
            // fitas que passaram
            foreach (var f in ch.fitas)
            {
                if (f.b > sb) break; if (f.state != ItemState.None) continue;
                if (sb - f.b > 0.6) { f.state = ItemState.Miss; continue; }
                if (Mathf.Abs(st.x - f.x) < Rad(f) + 0.15f) { double q = Math.Ceiling(sb * 4 + 1e-6) / 4; f.sched = true; Collect(f, g.SchedAt(q).dsp, false); }
                else
                {
                    f.state = ItemState.Miss; st.chain = 0; st.mult = 1; g.PublishScore();
                    g.events.RaiseRunMiss(new NoteEvent { sb = f.b, pos = Pos });
                }
            }
            // obstaculos
            var w = g.Win; double spb = g.Spb(sb);
            foreach (var o in ch.obst)
            {
                if (o.state != ItemState.None) continue;
                if (o.kind == "cesto" && !o.hasX && sb >= o.kick) { o.x = Mathf.Clamp(st.x, -XMAX + 0.4f, XMAX - 0.4f); o.hasX = true; g.events.RaiseRunObstacleWarn(Warn(o, sb, AudioSettings.dspTime, !o.auto, o.auto, o.tension)); if (o.tension) Tension("move", o, sb, AudioSettings.dspTime); }   // P3: posicao final do cesto (o HUD atualiza a marca)
                if (sb < o.b + (w.dodgeLate + 0.06) / spb) continue;
                bool over = Mathf.Abs(st.x - o.x) < o.w + TON_W;
                if (o.golpe && o.struck) { o.state = ItemState.Ok; Unmask(o, false); continue; }
                if (o.jumpable && o.jumped) { o.state = ItemState.Ok; g.AddScore(100, ObstPos(o) + Vector3.up * 1.2f, "pulo"); continue; }   // V4: sem OPA! por pulo
                if (o.auto) { o.state = ItemState.Ok; continue; }   // pulo automatico: nunca erra
                if (over)
                {
                    o.state = ItemState.Hit;
                    if (o.tension) { HitStop.EndSlow(); Tension("miss", o, sb, AudioSettings.dspTime); }
                    g.tonho?.SetMove("tropeco", sb, 2);
                    MissCue(o, sb);
                    g.events.RaiseRunHit(new HitEvent { sb = sb, dsp = AudioSettings.dspTime, pos = Pos, folego = st.folego - 1, kind = o.kind });
                    g.Sfx("tum", AudioSettings.dspTime + 0.01, 0.6f);
                    if (o.golpe) Unmask(o, true);
                    g.critical?.Invoke("bateu:" + o.kind, o.b, o.id); return;   // Rodada 4: bater = rebobinar curto
                    continue;
                }
                o.state = ItemState.Pass;
                if (o.tension) { HitStop.EndSlow(); Tension("end", o, sb, AudioSettings.dspTime); }   // desviou pela raia: sem tecla e sem batida
                if (Mathf.Abs(st.x - o.x) < o.w + TON_W + 0.25f) { g.AddScore(50); g.Pop("UI!", Pos + Vector3.up * 2.4f, "#E8F7FF"); g.Sfx("triangulo", AudioSettings.dspTime + 0.01, 0.4f); g.events.RaiseRunGraze(new ActionEvent { sb = sb, pos = Pos }); }
                if (o.golpe) Unmask(o, true);
            }
        }

        void Unmask(Obstacle o, bool missed)
        {
            g.st.mascs[o.id] = missed ? "passed" : "joined";
            if (!missed) { g.Caption("ENTROU NA RODA!"); g.st.povo += 3; g.st.cortejo += 3; }
        }

        void AutoSteer(double sb)
        {
            var st = g.st; float tgt = st.x;
            foreach (var f in g.chart.fitas) { if (f.state != ItemState.None || f.b <= sb - 0.05) continue; if (f.b >= sb + 2.5) break; tgt = g.BotSkip(f) ? f.x + (f.x > 0 ? -1.6f : 1.6f) : f.x; break; }
            foreach (var o in g.chart.obst)
            {
                if (o.state != ItemState.None || o.b < sb - 0.5 || o.b > sb + 1.6 || o.jumpable || o.golpe || o.auto) continue;   // varal automatico: pula, nao desvia
                float ox = o.hasX ? o.x : st.x;
                if (Mathf.Abs(tgt - ox) < o.w + 0.6f) tgt = ox + (ox > 0 || (ox == 0 && tgt < 0) ? -1 : 1) * (o.w + 0.75f);
            }
            tgt = Mathf.Clamp(tgt, -XMAX + 0.1f, XMAX - 0.1f);
            float want = Mathf.Clamp((tgt - st.x) * 9, -9, 9);
            st.v += (want - st.v) * 0.5f;
        }

        /// <summary>Piloto automatico: aperta no tempo certo para obstaculos (teste e demonstracao).</summary>
        public void AutoPress(double sb, double heard)
        {
            foreach (var o in g.chart.obst)
            {
                if (o.state != ItemState.None || o.struck || o.jumped || o.auto) continue;
                double hb = g.HeardOf(o.b);
                if (heard >= hb - 0.02 && heard < hb + 0.05) { if (g.BotSkip(o) || !g.BotOnce(o)) continue; Press(o.golpe ? "golpe" : "ginga", hb + g.BotErr()); }
            }
        }
    }
}
