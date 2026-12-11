using System;
using LevantaBoi.Core;
using LevantaBoi.Gameplay;
using LevantaBoi.Rendering;
using LevantaBoi.Rhythm;
using UnityEngine;

namespace LevantaBoi.Feel
{
    /// <summary>
    /// Rodada 5 (REV_GAMEPLAY_UNITY, momentos de tensao): a parte de sentir de cada tecla grande da corrida. Ouve o evento
    /// Tension do gameplay (start/move/ok/miss/end) e, no foco da corrida, FocusPrompt/FocusJudge. Tudo no relogio da musica:
    ///  - tarjas (StageContext.tensionK, desenhadas pelo HUD) e o plano de tensao (tensionCamK/Push, CameraRig) entram em 0,75 batida;
    ///  - o mundo perde cor e escurece fora do Tonho e do alvo (_PSX_Tension, PSX_Post);
    ///  - camera lenta visual 0,4x (HitStop.SetSlow: atores, povo, particulas) da batida 1 da contagem ate a tecla; o Tonho agacha;
    ///  - musica rala (HitDuck.TensionK: so alfaias e caixas ficam); o coracao e o prato invertido sao do gameplay (grade);
    ///  - a tecla 3D (KeyCap3D) sobe, pulsa na contagem e afunda no aperto.
    /// Acerto: hitstop 90 ms, estilhacos + confete + flash dourado (2 quadros, REDUZIR FLASHES tira), FOV kick, a musica volta
    /// inteira NO instante em que a tecla soa e o plano volta a perseguicao em 1 batida. Erro: cinza; o rebobinar faz o resto.
    /// REDUZIR MOVIMENTO: sem plano de tensao, sem camera lenta, sem agachar, tarjas inteiras de uma vez (so a cor e a tecla).
    /// </summary>
    internal sealed class TensionFx
    {
        enum R { Counting, Ok, Miss, End }
        readonly FeelDirector d;
        internal readonly KeyCap3D key = new();
        bool on; R res; string where, id, obj, verb; double startSb, hitSb, endSb; Vector3 target, fwd; float resAt = -99;
        float letter, camK, push, spot, duck; bool slowOn;
        double holdFrom = double.NaN, holdLen;
        static readonly int TensionId = Shader.PropertyToID("_PSX_Tension"), Tension2Id = Shader.PropertyToID("_PSX_Tension2");
        public const float SlowRate = 0.4f;

        public TensionFx(FeelDirector dir) { d = dir; }

        public bool On => on;
        public float Letter => letter;
        public float Duck => duck;

        // ------------------------------------------------------------ eventos
        public void OnTension(TensionEvent e)
        {
            switch (e.kind)
            {
                case "start":
                    on = true; res = R.Counting; where = e.where; id = e.id; obj = e.obj; verb = e.verb;
                    startSb = e.startSb; hitSb = e.hitSb; endSb = e.endSb; target = e.pos; fwd = e.fwd; resAt = -99; holdFrom = double.NaN; pend.Clear(); curIdx = -1;
                    if (where == "run") key.Arm(hitSb, false);
                    break;
                case "move": if (on && e.id == id) target = e.pos; break;
                case "ok":
                    if (!on || e.id != id) break;
                    if (where == "run") key.Press(true);   // a capa afunda JA (fisico); o estouro sai quando o som soa
                    Resolve(R.Ok, e.dsp, e.pos.sqrMagnitude > 1e-6f ? e.pos : target);
                    break;
                case "miss":
                    if (!on || e.id != id) break;
                    key.Press(false); Resolve(R.Miss, 0, target);
                    break;
                case "end":
                    if (!on || e.id != id) break;
                    if (where == "run") key.Hide();
                    Resolve(R.End, 0, target);
                    break;
            }
        }

        // foco: os prompts avisados esperam numa fila; a tecla mostra o mais cedo ainda nao julgado
        readonly System.Collections.Generic.SortedList<double, (int idx, float hold)> pend = new();
        int curIdx = -1; float curHold;
        public void OnFocusPrompt(PromptEvent e)
        {
            if (!on || where != "focus" || e.id != id || res != R.Counting) return;
            pend[e.promptSb] = (e.index, e.hold);
        }

        public void OnFocusJudge(JudgeEvent e)
        {
            if (!on || where != "focus" || e.source != "focus" || e.id != id) return;
            float h = 0;
            for (int i = 0; i < pend.Count; i++) if (pend.Values[i].idx == e.index) { h = pend.Values[i].hold; pend.RemoveAt(i); break; }
            bool ok = e.j != Judgement.Miss, hold = ok && h > 0;
            if (curIdx != e.index) key.Arm(e.sb, h > 0);   // julgado antes de a tecla mostrar este prompt
            key.Press(ok, hold); curIdx = -2;
            if (hold) { holdFrom = e.sb; holdLen = h; } else holdFrom = double.NaN;
            if (ok) d.FireAt(e.dsp, () => { d.ShardsAt(d.TonPosPublic + Vector3.up * 1.4f, e.j == Judgement.Espelho ? 10 : 6); d.PulseTonho(0.12f); });
        }

        void FocusKey()
        {
            if (where != "focus" || res != R.Counting || pend.Count == 0) return;
            bool free = key.Result == KeyCap3D.Res.None ? curIdx != pend.Values[0].idx : key.Result != KeyCap3D.Res.Hold && Time.unscaledTime - key.ResAt > 0.3f;
            if (!free) return;
            curIdx = pend.Values[0].idx; curHold = pend.Values[0].hold;
            key.Arm(pend.Keys[0], curHold > 0);
        }

        void Resolve(R r, double dsp, Vector3 at)
        {
            if (res != R.Counting) return;
            res = r; resAt = Time.unscaledTime;
            EndSlow();
            if (r == R.Ok)
            {
                var cond = d.Cond;
                d.FireAt(dsp, () =>
                {   // a banda volta inteira de uma vez, junto com o estouro
                    duck = 0; HitDuck.TensionK = 0;
                    HitStop.Freeze(0.09, cond ? cond.Sb : hitSb);
                    if (where == "run")
                    {
                        d.ShardsAt(at + Vector3.up * 1.2f, 12);
                        d.Confetti(at + Vector3.up * 0.6f, Feel.MotionK > 0 ? 30 : 12, 1.6f);
                        if (Feel.FlashK > 0) d.Vfx()?.GoldFlash();
                        d.Stage?.Kick(6);
                        d.PulseTonho(0.2f);
                        d.cam.Impulse((fwd.sqrMagnitude > 1e-4f ? fwd : Vector3.forward) + Vector3.up * 0.3f, 0.18f);
                    }
                    // foco: o estouro do arremate ja e do diretor (ABRE ALAS / O SALTO); aqui so a banda voltando
                    d.HypeSpike(0.8f); Feel.RaiseMilestone(2);
                });
            }
        }

        void EndSlow() { if (slowOn) { slowOn = false; HitStop.EndSlow(); PSXVfx.TimeK = 1; } }

        /// <summary>Rebobinar/troca de cena: tudo some na hora (o rebobinar tem a sua propria fita VHS).</summary>
        public void Reset()
        {
            on = false; res = R.End; EndSlow(); key.Hide(); pend.Clear(); curIdx = -1; letter = camK = push = spot = duck = 0; HitDuck.TensionK = 0; holdFrom = double.NaN;
            d.tonho.hold = 0; Shader.SetGlobalVector(TensionId, Vector4.zero);
            var st = d.Stage; if (st != null) { st.tensionK = st.tensionCamK = st.tensionPush = 0; st.tensionText = null; st.tensionHold = -1; }
        }

        // ------------------------------------------------------------ por quadro
        public void Step(Camera cam, SongConductor cond, StageContext stage, float dt)
        {
            if (stage == null || cond == null) return;
            double sb = cond.Sb; float spb = (float)cond.SpbAt(sb);
            float mk = Feel.MotionK, ra = Time.unscaledTime - resAt;
            bool rewinding = stage.mode == StageContext.Mode.Rewind || stage.mode == StageContext.Mode.CountIn;
            if (on && res == R.Counting && sb > Math.Max(hitSb, endSb) + 1.5) Resolve(R.End, 0, target);   // seguranca: nenhum evento chegou
            if (on && res != R.Counting && ra > (res == R.Miss ? 2.5f : spb * 1.6f + 0.2f)) on = false;
            float letterT = 0, camT = 0, spotT = 0, duckT = 0;
            if (on)
            {
                float inK = Mathf.Clamp01((float)((sb - startSb) / 0.75));
                if (res == R.Counting)
                {
                    letterT = inK; camT = where == "run" ? inK : 0;
                    spotT = Mathf.Clamp01((float)((sb - startSb - 0.4) / 0.75));
                    duckT = Mathf.Clamp01((float)((sb - startSb) / 1.0));
                    push = Mathf.Clamp01((float)((sb - startSb - 0.75) / Math.Max(0.5, hitSb - startSb - 0.75)));
                    // camera lenta visual: da batida 1 da contagem ate a tecla (a batida continua); o Tonho agacha no ultimo tempo e meio
                    if (where == "run" && mk > 0 && sb >= startSb + 1 && sb < hitSb + 0.3 && !rewinding)
                    {
                        float r = Mathf.Lerp(1, SlowRate, LBMath.Smooth(Mathf.Clamp01((float)((sb - startSb - 1) / 0.75))));
                        HitStop.SetSlow(r, sb); PSXVfx.TimeK = r; slowOn = true;
                    }
                    d.tonho.hold = where == "run" ? -0.12f * mk * LBMath.Smooth(Mathf.Clamp01((float)((sb - (hitSb - 1.5)) / 1.0))) : 0;
                }
                else
                {
                    d.tonho.hold = 0;
                    float outK = res == R.Miss ? 1 : 1 - Mathf.Clamp01((ra - 0.12f) / Mathf.Max(0.2f, spb));
                    letterT = (res == R.Miss ? 1 : outK) * inK;
                    camT = where == "run" && res != R.Miss ? outK : where == "run" ? 1 : 0;
                    spotT = res == R.Miss ? 0 : outK * (res == R.Ok ? Mathf.Clamp01(1 - ra / 0.25f) : 1);
                    duckT = res == R.Ok ? 0 : res == R.Miss ? Mathf.Clamp01(1 - ra / 0.25f) : outK;
                }
                if (rewinding) { letterT = 0; camT = 0; spotT = 0; duckT = 0; }
            }
            else { d.tonho.hold = 0; EndSlow(); }
            // tarjas: entram/saem em degraus (PSX); REDUZIR MOVIMENTO: inteiras ou nada
            float stepK = mk > 0 ? Mathf.Floor(letterT * 8) / 8f : (letterT > 0.01f ? 1 : 0);
            letter = stepK;
            camK = mk > 0 ? camT : 0;
            spot = Mathf.MoveTowards(spot, spotT, dt * 4f);
            duck = res == R.Ok && on ? Mathf.Min(duck, duckT) : duckT;
            HitDuck.TensionK = duck;

            stage.tensionK = letter; stage.tensionCamK = camK; stage.tensionPush = mk > 0 ? push : 0;
            stage.tensionTarget = target;
            stage.tensionShot = obj == "masc" ? 1 : obj == "platibanda" ? 2 : obj == "cesto" ? 3 : 0;
            stage.tensionSide = stage.playerX > 0.3f ? -1 : 1;   // a camera fica do lado do meio da rua
            stage.tensionText = !on || rewinding ? null : res == R.Miss ? "-" + CheckpointSystem.MultaTensao : res == R.Counting ? verb : null;
            stage.tensionHold = -1;
            if (on && !double.IsNaN(holdFrom) && key.Result == KeyCap3D.Res.Hold)
            {
                float hk = (float)((sb - holdFrom) / Math.Max(0.05, holdLen));
                if (hk >= 1) { key.HoldDone(); holdFrom = double.NaN; } else stage.tensionHold = Mathf.Clamp01(hk);
            }

            // spot do pos: o Tonho e o alvo ficam com cor; o resto escurece
            Vector4 t1 = Vector4.zero, t2 = Vector4.zero;
            Vector2 keyVp = new(0.5f, 0.5f);
            if (cam)
            {
                var ton = d.TonPosPublic;
                var vh = cam.WorldToViewportPoint(ton + Vector3.up * 2.3f); var vf = cam.WorldToViewportPoint(ton); var vc = cam.WorldToViewportPoint(ton + Vector3.up * 1.1f);
                float rT = Mathf.Clamp(Mathf.Abs(vh.y - vf.y) * 0.75f, 0.12f, 0.45f);
                bool tgtOk = where == "run" && target.sqrMagnitude > 1e-6f;
                var vt = tgtOk ? cam.WorldToViewportPoint(target + Vector3.up * (obj == "masc" ? 1.2f : 0.6f)) : vc;
                bool tgtVis = tgtOk && vt.z > 0.3f;
                float rG = obj == "platibanda" ? 0.3f : 0.18f;
                if (vc.z > 0.2f) { t1 = new Vector4(vc.x, vc.y, rT, spot); t2 = tgtVis ? new Vector4(vt.x, vt.y, rG, 0) : new Vector4(vc.x, vc.y, rT, 0); }
                // a tecla: entre o Tonho e o alvo, um pouco acima (corrida); a direita do Tonho (foco)
                Vector2 a = new(vh.x, vh.y + 0.04f);
                if (where == "focus") keyVp = new Vector2(vc.x + 0.2f, vc.y);
                else keyVp = tgtVis ? Vector2.Lerp(new Vector2(a.x, a.y + 0.06f), new Vector2(vt.x, vt.y + 0.16f), 0.6f) : a + new Vector2(0.16f, 0.04f);
                keyVp.x = Mathf.Clamp(keyVp.x, 0.18f, 0.82f); keyVp.y = Mathf.Clamp(keyVp.y, 0.3f, 0.74f);
            }
            Shader.SetGlobalVector(TensionId, on && spot > 0.001f ? t1 : Vector4.zero);
            Shader.SetGlobalVector(Tension2Id, t2);
            FocusKey();
            key.Build(cam, sb, keyVp, mk, Feel.FlashK > 0, dt, spb);
            stage.tensionKeyVp = key.Vp;
        }

        public void Destroy() { key.Destroy(); }
    }
}
