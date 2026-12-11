using System;
using System.Collections.Generic;
using LevantaBoi.Core;
using LevantaBoi.Gameplay;
using LevantaBoi.Rendering;
using LevantaBoi.Rhythm;
using UnityEngine;

namespace LevantaBoi.Feel
{
    /// <summary>
    /// JUICE: o diretor de game feel. Ouve so eventos que ja existem (GameEventsSO) e da corpo a cada acao:
    /// squash/stretch do Tonho, recuo e brilho do Boi, empurrao direcional de camera, zoom de punho, hitstop no duelo,
    /// bandeirinhas do BAQUE VIRADO, confete pelo selo e o hype global (_PSX_Hype) para o povo/mundo.
    /// Todo efeito de som-junto sai quando o som SOA (dsp + latencia de saida), como o A.at do protoF.
    /// Nunca mexe em janela, julgamento ou relogio. REDUZIR TREMIDA / REDUZIR FLASHES zeram movimento / flash.
    /// Liga sozinho depois da cena (como o PSXVfx), pendurado no ClipLookDriver.
    /// </summary>
    [DefaultExecutionOrder(600)]   // depois do CameraRig (500): soma o empurrao na pose que o rig acabou de escrever
    public sealed class FeelDirector : MonoBehaviour
    {
        public GameEventsSO events;
        [Tooltip("Liga as bandeirinhas do BAQUE VIRADO na borda de cima da tela.")]
        public bool feverFrame = true;
        [Tooltip("Aro proprio no chao em volta dos obstaculos (CueMarks). DESLIGADO: o cue unico do ui-ux ja marca o AGORA (decisao do lider).")]
        public bool cueRings = false;

        internal readonly FeelCamera cam = new();
        internal readonly ActorFeel tonho = new("Tonho", 0.6f), boi = new("Boi", 0.6f);   // ~1,08/0,96 no ESPELHO por cima do squash dos clipes
        internal readonly FeverFrame frame = new();
        internal readonly CueMarks marks = new();
        internal readonly MirrorShards shards = new();
        SongConductor cond; StageContext stage;
        readonly List<(double dsp, Action a)> timed = new();

        // hype: corrente propria (todo acerto conta, todo erro zera), FEVER, picos e quedas
        int streak; bool fever; float spike, dip, hype; int lastGrade = -1;
        float prevJumpY;
        // pos (ARTE, PSX_Post): x dessatura no erro, y vinheta (antecipacao do foco), z tinta dourada da borda no FEVER
        float desat, vig, vigTarget, tint; bool tintWarn;
        static readonly int FeelId = Shader.PropertyToID("_PSX_Feel"), FeelTintId = Shader.PropertyToID("_PSX_FeelTint");
        static readonly Color Ouro = new Color(1f, 0.761f, 0.2f), Cinza = new Color(0.541f, 0.51f, 0.588f);   // #FFC233, #8A8296

        // AfterSceneLoad so roda no 1o load (quirk do projeto): o gancho no sceneLoaded cobre testes e recargas de cena
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook() { UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnLoaded; UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnLoaded; }
        static void OnLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => Boot();

        static void Boot()
        {
            if (FindFirstObjectByType<FeelDirector>()) return;
            var look = FindFirstObjectByType<ClipLookDriver>(); if (!look || !look.events) return;
            var fd = look.gameObject.AddComponent<FeelDirector>(); fd.events = look.events;
            fd.enabled = false; fd.enabled = true;   // o OnEnable do AddComponent rodou sem o barramento: reassina com ele
        }

        void OnEnable()
        {
            Feel.Dir = this;
            if (!events) return;
            events.RunCollect += OnCollect; events.RunMiss += OnRunMiss; events.RunHit += OnRunHit; events.RunJump += OnJump; events.RunGolpe += OnGolpe;
            events.FightJudge += OnFightJudge; events.FocusJudge += OnFocusJudge; events.FocusExit += OnFocusExit; events.Fight += OnFight;
            events.Fever += OnFever; events.Reward += OnReward; events.ClipGrade += OnGrade; events.Finale += OnFinale; events.Results += OnResults;
            events.CpRewind += OnRewind; events.CpFail += OnFail;
            events.FocusAnticipa += OnFocusAnticipa; events.RunObstacleWarn += OnWarn;
            LevantaBoi.UI.Hud.UiCue += OnUiCue;
        }

        void OnDisable()
        {
            if (Feel.Dir == this) Feel.Dir = null;
            cam.Undo(); tonho.Restore(); boi.Restore(); frame.Hide();
            Shader.SetGlobalFloat(Feel.HypeId, 0); Feel.Hype = 0; Shader.SetGlobalVector(FeelId, Vector4.zero);
            LevantaBoi.UI.Hud.UiCue -= OnUiCue;
            if (!events) return;
            events.RunCollect -= OnCollect; events.RunMiss -= OnRunMiss; events.RunHit -= OnRunHit; events.RunJump -= OnJump; events.RunGolpe -= OnGolpe;
            events.FightJudge -= OnFightJudge; events.FocusJudge -= OnFocusJudge; events.FocusExit -= OnFocusExit; events.Fight -= OnFight;
            events.Fever -= OnFever; events.Reward -= OnReward; events.ClipGrade -= OnGrade; events.Finale -= OnFinale; events.Results -= OnResults;
            events.CpRewind -= OnRewind; events.CpFail -= OnFail;
            events.FocusAnticipa -= OnFocusAnticipa; events.RunObstacleWarn -= OnWarn;
        }

        void OnDestroy() { frame.Destroy(); marks.Destroy(); shards.Destroy(); }

        // ------------------------------------------------------------ ciclo
        void Update() => cam.Undo();   // desfaz o empurrao do quadro anterior se o rig nao reescreveu

        void LateUpdate()
        {
            cond ??= Services.Get<SongConductor>(); stage ??= Services.Get<StageContext>();
            float dt = Mathf.Min(0.05f, Time.deltaTime);   // pausa (timeScale 0) congela o juice junto
            PumpTimed();
            WatchLanding();
            StepHype(dt);
            StepPost(dt);
            float mk = Feel.MotionK;
            cam.Step(dt); tonho.Step(dt, mk); boi.Step(dt, mk);
            var c = Camera.main;
            cam.Apply(c, mk);
            if (feverFrame)
            {
                frame.Ensure(transform, FxShader());
                bool hide = PSXFeature.Sun.w > 0.5f || stage == null || stage.mode == StageContext.Mode.Results || stage.mode == StageContext.Mode.Title;
                frame.Build(c, dt, cond ? cond.Sb : 0, hype, mk, hide);
            }
            marks.Ensure(transform, FxShader());
            bool hideM = stage == null || stage.mode == StageContext.Mode.Results || stage.mode == StageContext.Mode.Title || PSXFeature.Sun.w > 0.5f;
            marks.Build(c, dt, cond ? cond.Sb : 0, mk, Feel.FlashK > 0, hideM || !cueRings);
            shards.Ensure(transform, FxShader());
            shards.Build(c, dt, Feel.FlashK > 0);
        }

        Shader fxShader;
        Shader FxShader()
        {
            if (fxShader) return fxShader;
            var vfx = FindFirstObjectByType<PSXVfx>();
            if (vfx && vfx.fxShader) fxShader = vfx.fxShader;
            if (!fxShader && vfx) { var r = vfx.GetComponentInChildren<MeshRenderer>(); if (r && r.sharedMaterial) fxShader = r.sharedMaterial.shader; }
            if (!fxShader) fxShader = Shader.Find("LevantaBoi/PSX FX");
            return fxShader;
        }

        // ------------------------------------------------------------ quando o som soa
        void At(double dsp, Action a)
        {
            if (!cond || dsp <= 0) { a(); return; }
            double when = dsp + cond.OutputLatency;
            if (when <= cond.DspNow) a(); else timed.Add((when, a));
        }

        void PumpTimed()
        {
            if (timed.Count == 0) return;
            double now = cond ? cond.DspNow : double.MaxValue;
            for (int i = 0; i < timed.Count; i++)
                if (timed[i].dsp <= now) { var a = timed[i].a; timed.RemoveAt(i--); try { a(); } catch (Exception e) { Debug.LogException(e); } }
            if (timed.Count > 64) timed.RemoveRange(0, timed.Count - 64);
        }

        // ------------------------------------------------------------ hype
        internal void Spike(float a) => spike = Mathf.Max(spike, Mathf.Clamp01(a));

        void StepHype(float dt)
        {
            float target = Mathf.Min(0.75f, streak / 24f);
            if (fever) target = 1f;
            target = Mathf.Clamp01(target + spike - dip);
            float spb = cond ? (float)cond.SpbAt(cond.Sb) : 0.43f;
            spike = Mathf.Max(0, spike - dt / Mathf.Max(0.2f, spb));   // pico decai em ~1 batida
            dip = Mathf.Max(0, dip - dt * 1.2f);
            hype = Mathf.MoveTowards(hype, target, dt * (target > hype ? 3f : 1.5f));
            Feel.Hype = hype; Shader.SetGlobalFloat(Feel.HypeId, hype);
        }

        void Good(int n = 1) => streak += n;
        void Bad(float d = 0.3f) { streak = 0; dip = Mathf.Max(dip, d); }

        // ------------------------------------------------------------ pos (globais do PSX_Post; o shader ainda limita 0,6/0,5/0,25)
        void StepPost(float dt)
        {
            desat = Mathf.MoveTowards(desat, 0, dt * 3.3f);   // ~150 ms
            vig = Mathf.MoveTowards(vig, vigTarget, dt * 1.5f);
            tintWarn = frame.Warning;
            float tTarget = 0;
            if (fever && frame.St != FeverFrame.State.Exit)
            {
                double sb = cond ? cond.Sb : 0; bool onBeat = sb - Math.Floor(sb) < 0.25;
                tTarget = 0.12f + (onBeat && !tintWarn && Feel.FlashK > 0 ? 0.06f : 0);   // pulso dourado na batida (REDUZIR FLASHES: fixo)
            }
            tint = tTarget > tint ? tTarget : Mathf.MoveTowards(tint, tTarget, dt * 0.5f);
            // AGORA do cue (ui-ux): pulso dourado curto na borda, 2 degraus em 1/4 de batida; nunca com REDUZIR FLASHES
            nowT += dt;
            float spbN = cond ? (float)cond.SpbAt(cond.Sb) : 0.43f, nowP = 0;
            if (Feel.FlashK > 0 && nowT < spbN * 0.25f) nowP = nowT < spbN * 0.125f ? 0.12f : 0.06f;
            float tintOut = Mathf.Max(tint, nowP);
            Shader.SetGlobalVector(FeelId, new Vector4(desat, vig, tintOut, 0));
            Shader.SetGlobalColor(FeelTintId, (tintWarn ? Cinza : Ouro).linear);
        }

        float nowT = 99;
        void Desat(float a) => desat = Mathf.Max(desat, a);

        void OnFocusAnticipa(FocusEvent e) => vigTarget = 0.3f;   // o mundo segura o folego antes do foco

        // resultado (ui-ux): empurrao no carimbo/estrela e o som do AUDIO (Rhythm nao enxerga UI; o Feel repassa)
        int cueTick, cueStar;
        void OnUiCue(string id)
        {
            switch (id)
            {
                case "agora": nowT = 0; break;
                case "agora:ok": break;   // o estilhaco ja sai do julgamento do gameplay
                case "tique": FeelAudio.ResultsTick(cueTick++); break;
                case "estrela": cam.ImpulseScreen(Vector2.down, 1f); FeelAudio.ResultsStar(Mathf.Min(cueStar++, 4)); break;
                case "carimbo": cam.ImpulseScreen(Vector2.down, 2f); FeelAudio.ResultsStamp(); cueTick = 0; cueStar = 0; break;
            }
        }

        // estilhaco de espelho no acerto (pos zero = payload antigo: no peito do Tonho)
        internal static int ShardsOf(Judgement j) => j == Judgement.Espelho ? 10 : j == Judgement.Bom ? 5 : 0;
        void Shards(Vector3 at, int n) { if (n <= 0) return; if (at.sqrMagnitude < 1e-6f || at == Vector3.up * 1.2f) at = TonPos + Vector3.up * 1.2f; shards.Burst(at, n, Camera.main); }

        // ------------------------------------------------------------ direcoes
        Vector3 TonPos => stage == null ? Vector3.zero : stage.inFight ? stage.tonPos : stage.playerPos;
        Vector3 Flat(Vector3 d) { d.y = 0; return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.zero; }
        Vector3 ToBoi => stage == null ? Vector3.zero : Flat(stage.boiPos - stage.tonPos);

        // ------------------------------------------------------------ corrida
        // PLAYTEST_1 P3/P6: aro do AGORA no objeto de apertar (CueMarks)
        void OnWarn(ObstacleWarnEvent e) { if (cueRings && e.press && e.pos != Vector3.zero) marks.Add(e.pos, e.hitSb, e.kind); }

        void OnCollect(NoteEvent e)
        {
            Good();
            At(e.dsp, () => tonho.Pulse(e.gold ? 0.07f : 0.035f));
        }

        void OnRunMiss(NoteEvent e) { Bad(0.15f); cam.Impulse(Vector3.down, 0.04f); Desat(0.3f); }

        void OnRunHit(HitEvent e)
        {
            marks.Resolve(e.sb, false, e.kind);
            Bad(0.5f); Desat(0.6f);
            var back = stage != null ? -stage.playerFwd : Vector3.back;
            cam.Impulse(back + Vector3.down * 0.6f, 0.2f);
            tonho.Pulse(-0.14f);
        }

        void OnJump(ActionEvent e)
        {
            // gameplay: ok=false = obstaculo falhou (target cedo|nenhum|tarde; pos = o obstaculo); notempo = pulo perfeito; vazio = pulo sem obstaculo
            if (!e.ok)
            {
                Bad(0.25f); Desat(0.4f); marks.Resolve(e.sb, false);
                cam.Impulse(Vector3.down, 0.06f); tonho.Pulse(-0.08f);
                return;
            }
            if (e.target == "vazio") { At(e.dsp, () => tonho.Pulse(0.08f)); return; }   // so o corpo: nao conta corrente nem estilhaca
            bool perfect = e.target == "notempo";
            Good(); marks.Resolve(e.sb, true);
            At(e.dsp, () => { Shards(e.pos + Vector3.up * 1.2f, perfect ? 10 : 5); tonho.Pulse(perfect ? 0.18f : 0.15f); cam.Impulse(Vector3.up, perfect ? 0.07f : 0.05f); });
        }

        // pouso do pulo: amassa e empurra a camera para baixo (a poeira da saida ja existe no PSXVfx)
        void WatchLanding()
        {
            if (stage == null) return;
            float y = stage.jumpY;
            if (prevJumpY > 0.15f && y <= 0.02f && stage.mode == StageContext.Mode.Run) { tonho.Pulse(-0.12f); cam.Impulse(Vector3.down, 0.05f); }
            prevJumpY = y;
        }

        void OnGolpe(ActionEvent e)
        {
            bool hit = e.ok && !string.IsNullOrEmpty(e.target);
            if (hit) { Good(); marks.Resolve(e.sb, true); }
            // o RunSystem manda pos = Tonho no golpe do mascarado: o alvo de verdade e o rig "Mascarado_" + id (GameDirector.SpawnMascarados)
            var masc = hit ? GameObject.Find("Mascarado_" + e.target) : null;
            At(e.dsp, () =>
            {
                tonho.Pulse(hit ? 0.1f : 0.04f);
                if (!hit) return;
                var at = masc ? masc.transform.position : e.pos;
                var dir = Flat(at - TonPos); if (dir == Vector3.zero && stage != null) dir = stage.playerFwd;
                Shards(at + Vector3.up * 1.4f, 8);
                cam.Impulse(dir + Vector3.up * 0.15f, 0.15f);   // empurrao na direcao do mascarado
            });
        }

        // ------------------------------------------------------------ duelo
        void OnFightJudge(JudgeEvent e)
        {
            if (e.j == Judgement.Miss)
            {   // o Boi pegou: a camera e empurrada do Boi para o Tonho, o Tonho amassa
                Bad(0.35f); Desat(0.5f);
                cam.Impulse(-ToBoi + Vector3.down * 0.5f, 0.1f); tonho.Pulse(-0.12f);
                return;
            }
            if (e.wrong) { tonho.Pulse(-0.05f); return; }   // passo torto: so um tranco
            Good();
            bool perfect = e.j == Judgement.Espelho;
            bool dodge = e.act == "dir" || e.act == "dirAny";
            At(e.dsp, () =>
            {
                tonho.Pulse(perfect ? 0.14f : e.j == Judgement.Bom ? 0.08f : 0.04f);
                Shards(e.pos, ShardsOf(e.j));
                if (dodge) return;   // esquiva: so o corpo (a direcao da seta nao vem no evento)
                cam.Impulse(ToBoi, perfect ? 0.12f : 0.06f);
                boi.Push(ToBoi, perfect ? 0.22f : 0.1f); boi.Pulse(perfect ? -0.08f : -0.04f);
                boi.Flash((perfect ? 0.9f : 0.5f) * Feel.FlashK);
                if (perfect) HitStop.Freeze(0.04, cond ? cond.Sb : 0);
            });
        }

        void OnFight(FightEvent e)
        {
            if (e.kind != "finisher") return;
            // o corte: a estocada cai na batida b0+1 (DuelSystem.Finisher); O Boi Caiu cai na hora
            double hitSb = e.move == "boiCaiu" ? e.sb : Math.Round(e.sb / 2) * 2 + 1;
            double dsp = cond ? cond.DspOfSb(hitSb) : 0;
            At(dsp, () =>
            {
                HitStop.Freeze(0.12, cond ? cond.Sb : hitSb);
                cam.Punch(8, cond ? (float)cond.SpbAt(hitSb) * 0.6f : 0.25f, 0.5f);
                cam.Impulse(ToBoi + Vector3.up * 0.2f, 0.25f);
                boi.Push(ToBoi, 0.35f); boi.Pulse(-0.12f); boi.Flash(1f * Feel.FlashK);
                tonho.Pulse(0.18f);
                Spike(1); Feel.RaiseMilestone(3);
                Vfx()?.ConfettiBurst(stage != null ? stage.boiPos + Vector3.up * 2f : Vector3.zero, 50, 3f);
            });
        }

        // ------------------------------------------------------------ foco
        void OnFocusJudge(JudgeEvent e)
        {
            if (e.j == Judgement.Miss) { Bad(0.35f); Desat(0.5f); cam.Impulse(Vector3.down, 0.08f); tonho.Pulse(-0.1f); return; }
            Good();
            At(e.dsp, () => { tonho.Pulse(e.j == Judgement.Espelho ? 0.12f : 0.07f); Shards(e.pos, ShardsOf(e.j)); });
        }

        void OnFocusExit(FocusEvent e)
        {
            vigTarget = 0;
            if (!e.ok) return;
            HitStop.Freeze(0.06, cond ? cond.Sb : e.sb);
            cam.Punch(4, 0.1f, 0.35f); tonho.Pulse(0.16f);
            Spike(0.8f); Feel.RaiseMilestone(2);
        }

        // ------------------------------------------------------------ marcos, FEVER, final
        void OnReward(string text)
        {
            if (text == "BAQUE VIRADO!") return;   // tratado no Fever
            Spike(0.35f); tonho.Pulse(0.08f); Feel.RaiseMilestone(1);
        }

        void OnFever(FeverEvent e)
        {
            switch (e.kind)
            {
                case "on":
                    fever = true; tintWarn = false;
                    At(e.dsp, () => { if (feverFrame) frame.Enter(); cam.Punch(5, 0.08f, 0.4f); tonho.Pulse(0.16f); Spike(1); Feel.RaiseMilestone(2); });
                    break;
                case "warn": tintWarn = true; frame.Warn(cond ? (float)cond.SpbAt(cond.Sb) * 2 : 0.9f); cam.Impulse(Vector3.down, 0.05f); break;
                default:
                    fever = false;
                    if (e.reason == "reset" || e.reason == "roda") frame.Hide(); else frame.Exit();
                    break;
            }
        }

        void OnFinale(FightEvent e)
        {
            switch (e.kind)
            {
                case "levantada":   // o flash de corte e o kick ja vem do FinaleSystem: aqui o corpo e o punho
                    At(e.dsp, () =>
                    {
                        HitStop.Freeze(0.08, cond ? cond.Sb : e.sb);
                        cam.Punch(6, cond ? (float)cond.SpbAt(e.sb) : 0.4f, 0.8f); cam.Impulse(Vector3.up, 0.2f);
                        boi.Pulse(0.2f); tonho.Pulse(0.14f); Spike(1); Feel.RaiseMilestone(3);
                    });
                    break;
                case "mesura": At(e.dsp, () => { tonho.Pulse(-0.1f); Spike(0.6f); }); break;
                case "rideCollect": Good(); At(e.dsp, () => { tonho.Pulse(0.05f); boi.Pulse(0.04f); }); break;
                case "rideMiss": Bad(0.15f); cam.Impulse(Vector3.down, 0.04f); break;
                case "vela": At(e.dsp, () => tonho.Pulse(0.03f)); break;
            }
        }

        // confete na medida do selo (BRINCANTE e EMBAIXADOR: nada)
        internal static readonly int[] GradeConfetti = { 0, 0, 25, 50, 90 };
        void OnGrade(GradeEvent e)
        {
            if (e.grade < 0) return;
            lastGrade = e.grade;
            int n = GradeConfetti[Mathf.Clamp(e.grade, 0, 4)];
            if (n > 0) Vfx()?.ConfettiBurst(TonPos + Vector3.up * 3f, n, 4f);
            if (e.grade >= 3) { Spike(0.7f); Feel.RaiseMilestone(e.grade >= 4 ? 3 : 2); }
        }

        void OnResults(string s)
        {
            cueTick = 0; cueStar = 0;
            fever = false; frame.Hide();
            var c = Camera.main;
            if (c && lastGrade >= 2) Vfx()?.ConfettiBurst(c.transform.position + c.transform.forward * 6f, lastGrade >= 3 ? 80 : 30, 4f);
        }

        void OnRewind(CheckpointEvent e) { marks.Clear(); shards.Clear(); nowT = 99; desat = vig = vigTarget = tint = 0; timed.Clear(); streak = 0; spike = 0; dip = 0; fever = false; frame.Hide(); cam.Reset(); tonho.Reset(); boi.Reset(); }
        void OnFail(CheckpointEvent e) { Bad(0.6f); Desat(0.6f); vigTarget = 0; fever = false; frame.Exit(); cam.Impulse(Vector3.down, 0.12f); }

        PSXVfx vfx;
        PSXVfx Vfx() { if (!vfx) vfx = FindFirstObjectByType<PSXVfx>(); return vfx; }

        // ------------------------------------------------------------ teste/previa
        internal float HypeNow => hype;
        internal int Streak => streak;
    }
}
