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
    [DefaultExecutionOrder(600)]   // depois do CameraRig (500); o empurrao vai pelo StageContext.feelOffset (o rig aplica no quadro seguinte)
    public sealed class FeelDirector : MonoBehaviour
    {
        public GameEventsSO events;
        [Tooltip("Liga as bandeirinhas do BAQUE VIRADO na borda de cima da tela.")]
        public bool feverFrame = true;
        [Tooltip("Espelho de chao 3D nos obstaculos de apertar da corrida (PressPads). Playtest 12/2026: substitui o aro 2D do HUD na corrida.")]
        public bool pressPads = true;
        [Tooltip("Brilho dourado de borda no FEVER. DESLIGADO: o HUD do ui-ux ja desenha a borda magenta/amarela do DANCE DANCE! (sem dobrar).")]
        public bool feverEdge = false;

        internal readonly FeelCamera cam = new();
        internal readonly ActorFeel tonho = new("Tonho", 0.6f), boi = new("Boi", 0.6f);   // ~1,08/0,96 no ESPELHO por cima do squash dos clipes
        internal readonly FeverFrame frame = new();
        internal readonly PressPads marks = new();
        internal readonly MirrorShards shards = new();
        internal readonly RewindFx rewind = new();
        TensionFx tension;
        internal TensionFx Tension => tension ??= new TensionFx(this);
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
            if (!TryGetComponent<FeelEarly>(out var early)) early = gameObject.AddComponent<FeelEarly>();
            early.dir = this;
            if (!events) return;
            events.RunCollect += OnCollect; events.RunMiss += OnRunMiss; events.RunHit += OnRunHit; events.RunJump += OnJump; events.RunGolpe += OnGolpe;
            events.FightJudge += OnFightJudge; events.FocusJudge += OnFocusJudge; events.FocusExit += OnFocusExit; events.Fight += OnFight;
            events.Fever += OnFever; events.Reward += OnReward; events.ClipGrade += OnGrade; events.Finale += OnFinale; events.Results += OnResults;
            events.CpRewind += OnRewind; events.CpFail += OnFail;
            events.FocusAnticipa += OnFocusAnticipa; events.RunObstacleWarn += OnWarn;
            events.Tension += OnTension; events.FocusPrompt += OnFocusPrompt;
            LevantaBoi.UI.Hud.UiCue += OnUiCue;
        }

        void OnDisable()
        {
            if (Feel.Dir == this) Feel.Dir = null;
            Tension.Reset(); PSXVfx.TimeK = 1; HitDuck.TensionK = 0;
            if (stage != null) stage.feelOffset = Vector3.zero; tonho.Restore(); boi.Restore(); frame.Hide(); rewind.Stop(); Shader.SetGlobalVector(RewindId, Vector4.zero);
            Shader.SetGlobalFloat(Feel.HypeId, 0); Feel.Hype = 0; Shader.SetGlobalVector(FeelId, Vector4.zero);
            LevantaBoi.UI.Hud.UiCue -= OnUiCue;
            if (!events) return;
            events.RunCollect -= OnCollect; events.RunMiss -= OnRunMiss; events.RunHit -= OnRunHit; events.RunJump -= OnJump; events.RunGolpe -= OnGolpe;
            events.FightJudge -= OnFightJudge; events.FocusJudge -= OnFocusJudge; events.FocusExit -= OnFocusExit; events.Fight -= OnFight;
            events.Fever -= OnFever; events.Reward -= OnReward; events.ClipGrade -= OnGrade; events.Finale -= OnFinale; events.Results -= OnResults;
            events.CpRewind -= OnRewind; events.CpFail -= OnFail;
            events.FocusAnticipa -= OnFocusAnticipa; events.RunObstacleWarn -= OnWarn;
            events.Tension -= OnTension; events.FocusPrompt -= OnFocusPrompt;
        }

        void OnDestroy() { frame.Destroy(); marks.Destroy(); shards.Destroy(); rewind.Destroy(); tension?.Destroy(); }

        // ------------------------------------------------------------ ciclo

        void LateUpdate()
        {
            cond ??= Services.Get<SongConductor>(); stage ??= Services.Get<StageContext>();
            float dt = Mathf.Min(0.05f, Time.deltaTime);   // pausa (timeScale 0) congela o juice junto
            WatchLanding();
            StepHype(dt);
            StepPost(dt);
            float mk = Feel.MotionK;
            tonho.Step(dt, mk); boi.Step(dt, mk);
            var c = Camera.main;
            if (feverFrame)
            {
                frame.Ensure(transform, FxShader());
                bool hide = PSXFeature.Sun.w > 0.5f || stage == null || stage.mode == StageContext.Mode.Results || stage.mode == StageContext.Mode.Title;
                frame.Build(c, dt, cond ? cond.Sb : 0, hype, mk, hide);
            }
            marks.Ensure(transform, FxShader());
            bool hideM = stage == null || stage.mode == StageContext.Mode.Results || stage.mode == StageContext.Mode.Title || PSXFeature.Sun.w > 0.5f;
            marks.Build(c, dt, cond ? cond.Sb : 0, mk, Feel.FlashK > 0, hideM || !pressPads, stage != null ? stage.playerPos : Vector3.zero);
            shards.Ensure(transform, FxShader());
            shards.Build(c, dt, Feel.FlashK > 0);
            rewind.Ensure(transform, FxShader());
            rewind.Build(c, Mathf.Min(0.05f, Time.unscaledDeltaTime), mk);   // tempo real: o rebobinar corre com a musica arrastando
            // Rodada 5: momento de tensao (tarjas, plano, cor, camera lenta, musica rala, tecla 3D)
            Tension.key.Ensure(transform, FxShader());
            Tension.Step(c, cond, stage, Mathf.Min(0.05f, Time.unscaledDeltaTime));
            if (HitStop.Slow && cond) Shader.SetGlobalFloat(BeatPhaseId, (float)(HitStop.Sb(cond.Sb) % 4096.0));   // o povo assado balanca na camera lenta
        }
        static readonly int BeatPhaseId = Shader.PropertyToID("_BeatPhase");

        // ------------------------------------------------------------ ganchos do TensionFx
        internal SongConductor Cond => cond;
        internal StageContext Stage => stage;
        internal Vector3 TonPosPublic => TonPos;
        internal void FireAt(double dsp, Action a) => At(dsp, a);
        internal void ShardsAt(Vector3 at, int n) => Shards(at, n);
        internal void PulseTonho(float a) => tonho.Pulse(a);
        internal void Confetti(Vector3 at, int n, float r) => Vfx()?.ConfettiBurst(at, n, r);
        internal void HypeSpike(float a) => Spike(a);
        void OnTension(TensionEvent e) => Tension.OnTension(e);
        void OnFocusPrompt(PromptEvent e) => Tension.OnFocusPrompt(e);

        /// <summary>Ordem 450 (antes do CameraRig, 500; pedido da CAMERA): dispara o que soou e escreve o empurrao no
        /// StageContext.feelOffset no MESMO quadro do impacto (junto do hitstop e do kick de FOV). O resto (malhas presas a
        /// camera) fica no LateUpdate de 600, depois do rig, para usar a pose final da camera.</summary>
        internal void EarlyLate()
        {
            cond ??= Services.Get<SongConductor>(); stage ??= Services.Get<StageContext>();
            float dt = Mathf.Min(0.05f, Time.deltaTime);
            PumpTimed();
            cam.Step(dt);
            // empurrao: canal aditivo do CameraRig (StageContext.feelOffset, somado por ULTIMO, teto 0,35 u, zero com REDUZIR TREMIDA)
            if (stage != null) stage.feelOffset = cam.Offset * Feel.MotionK;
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
            if (fever && frame.St != FeverFrame.State.Exit && feverEdge)
            {
                double sb = cond ? cond.Sb : 0; bool onBeat = sb - Math.Floor(sb) < 0.25;
                bool intro = sb < introUntilSb;   // DANCE DANCE!: o 1o compasso pulsa forte na batida
                tTarget = 0.12f + (onBeat && !tintWarn && Feel.FlashK > 0 ? (intro ? 0.13f : 0.06f) : 0);   // pulso dourado na batida (REDUZIR FLASHES: fixo)
            }
            tint = tTarget > tint ? tTarget : Mathf.MoveTowards(tint, tTarget, dt * 0.5f);
            // AGORA do cue (ui-ux): pulso dourado curto na borda, 2 degraus em 1/4 de batida; nunca com REDUZIR FLASHES
            nowT += dt;
            float spbN = cond ? (float)cond.SpbAt(cond.Sb) : 0.43f, nowP = 0;
            if (Feel.FlashK > 0 && !fever && nowT < spbN * 0.25f && nowOk)   // no FEVER a borda magenta/amarela do HUD ja pisca (ui-ux; limite XAG 118)
                nowP = nowT < spbN * 0.125f ? 0.12f : 0.06f;
            float tintOut = Mathf.Max(tint, nowP);
            // REBOBINAR (VHS): dessatura + tinta azulada + scanlines/rasgo do pos (_PSX_Rewind, ARTE); com REDUZIR MOVIMENTO so a cor
            float rk = rewind.K; Color tc = tintWarn ? Cinza : Ouro;
            if (rk > 0) { desat = Mathf.Max(desat, 0.45f * rk); tintOut = Mathf.Max(tintOut, 0.22f * rk); tc = Azul; }
            Shader.SetGlobalVector(RewindId, rk > 0 ? new Vector4(rk, rewind.T, 4f * Feel.MotionK, 0.35f) : Vector4.zero);
            Shader.SetGlobalVector(FeelId, new Vector4(desat, vig, tintOut, 0));
            Shader.SetGlobalColor(FeelTintId, tc.linear);
        }

        float nowT = 99, lastNow = -9; bool nowOk = true; double introUntilSb = double.NegativeInfinity;
        static readonly int RewindId = Shader.PropertyToID("_PSX_Rewind");
        static readonly Color Azul = new Color(0.435f, 0.659f, 1f);   // #6FA8FF
        void ResultsConfetti(int n) { var c = Camera.main; if (c && n > 0) Vfx()?.ConfettiBurst(c.transform.position + c.transform.forward * 6f, n, 4f); }
        void Desat(float a) => desat = Mathf.Max(desat, a);

        void OnFocusAnticipa(FocusEvent e) => vigTarget = 0.3f;   // o mundo segura o folego antes do foco

        // UiCue do HUD (ui-ux): som de UI repassado ao AUDIO (Rhythm nao enxerga UI); tranco/confete no carimbo e no recorde
        void OnUiCue(string id)
        {
            FeelAudio.UiCue(id);   // AUDIO: todo som de UI (§11) num ponto so; ignora agora* e ids desconhecidos
            switch (id)
            {
                case "agora": nowOk = Time.unscaledTime - lastNow >= 0.34f; if (nowOk) { nowT = 0; lastNow = Time.unscaledTime; } break;   // SPEC §10: no maximo 3 pulsos/s
                case "carimbo": cam.ImpulseScreen(Vector2.down, 2f); ResultsConfetti(lastGrade >= 3 ? 60 : lastGrade >= 2 ? 25 : 0); break;   // SPEC §9 t~4,8: medalha grande + tranco de 2 px
                case "recorde": ResultsConfetti(90); break;   // SPEC §9 t~5,4: NOVO RECORDE! + confete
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
        // Playtest 12/2026: espelho de chao 3D no obstaculo de apertar (PressPads), no lugar do aro 2D do HUD
        // Rodada 5 (pedido do usuario): o espelho so fica nos obstaculos que o Tonho passa SEM tecla (automaticos); a tecla e a 3D da tensao
        void OnWarn(ObstacleWarnEvent e) { if (pressPads && e.auto && e.pos != Vector3.zero) marks.Add(e.pos, e.right, e.fwd, e.hitSb, e.sb, e.kind, e.halfW, true); }
        /// <summary>Acerto no espelho: confete de chita sobe do chao dele (alem do estilhaco do acerto).</summary>
        void PadConfetti(double sb, double dsp) { if (pressPads && marks.PosOf(sb, out var pp)) At(dsp, () => Vfx()?.ConfettiBurst(pp, Feel.MotionK > 0 ? 14 : 6, 1.1f)); }

        void OnCollect(NoteEvent e)
        {
            Good();
            At(e.dsp, () => tonho.Pulse(e.gold ? 0.07f : 0.035f));
        }

        void OnRunMiss(NoteEvent e) { Bad(0.15f); Desat(0.3f); }   // SPEC_UI_GAME §6: ERROU nao usa a camera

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
                tonho.Pulse(-0.08f);
                return;
            }
            if (e.target == "vazio") { At(e.dsp, () => tonho.Pulse(0.08f)); return; }   // so o corpo: nao conta corrente nem estilhaca
            bool perfect = e.target == "notempo";
            Good(); PadConfetti(e.sb, e.dsp); marks.Resolve(e.sb, true);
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
            if (hit) { Good(); PadConfetti(e.sb, e.dsp); marks.Resolve(e.sb, true); }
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
                tonho.Pulse(-0.12f);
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
            Tension.OnFocusJudge(e);
            if (e.j == Judgement.Miss) { Bad(0.35f); Desat(0.5f); tonho.Pulse(-0.1f); return; }
            Good();
            At(e.dsp, () => { tonho.Pulse(e.j == Judgement.Espelho ? 0.12f : 0.07f); Shards(e.pos, ShardsOf(e.j)); });
        }

        void OnFocusExit(FocusEvent e)
        {
            vigTarget = 0;
            if (!e.ok) return;
            HitStop.Freeze(0.06, cond ? cond.Sb : e.sb);
            stage?.Kick(4); tonho.Pulse(0.16f);   // FOV e do CameraRig (um dono por canal): pede pelo canal dele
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
                    // o MESMO tempo 1 do apito + alfaiaUnissono (GameDirector) e da abertura do AUDIO: Quantizer.NextBar(sb + 0,05)
                    double dropDsp = cond ? cond.DspOfSb(Quantizer.NextBar(cond.Sb + 0.05)) : e.dsp;
                    At(dropDsp, () =>
                    {   // DANCE DANCE! (o FEVER renomeado): entrada forte no tempo 1 — flash de corte (<= 35%, 2 quadros, PSXVfx; respeita REDUZIR FLASHES),
                        // 1 compasso de pulso de borda forte, estilhacos em volta do Tonho, bandeirinhas curtas caindo
                        if (feverFrame) frame.Enter(); stage?.Kick(5); tonho.Pulse(0.16f); Spike(1); Feel.RaiseMilestone(2);
                        // SPEC_UI_GAME §6/§10: a entrada do FEVER e SEM flash (a borda do HUD pulsa em dither); fica so o estouro de espelhos
                        introUntilSb = (cond ? cond.Sb : 0) + 4;
                        Shards(TonPos + Vector3.up * 1.3f, 16);
                    });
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
                        cam.Impulse(Vector3.up, 0.2f);   // o FinaleSystem ja da Kick(8)
                        boi.Pulse(0.2f); tonho.Pulse(0.14f); Spike(1); Feel.RaiseMilestone(3);
                    });
                    break;
                case "mesura": At(e.dsp, () => { tonho.Pulse(-0.1f); Spike(0.6f); }); break;
                case "rideCollect": Good(); At(e.dsp, () => { tonho.Pulse(0.05f); boi.Pulse(0.04f); }); break;
                case "rideMiss": Bad(0.15f); break;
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
            fever = false; frame.Hide();
            // o confete do resultado agora sai no carimbo da medalha grande / no recorde (UiCue), em sincronia com a revelacao
        }

        void OnRewind(CheckpointEvent e) { Tension.Reset(); marks.Clear(); shards.Clear(); nowT = 99; vig = vigTarget = tint = 0; introUntilSb = double.NegativeInfinity; timed.Clear(); streak = 0; spike = 0; dip = 0; fever = false; frame.Hide(); cam.Reset(); tonho.Reset(); boi.Reset();
            // REBOBINAR estilo Sayonara (pedido do usuario): fita VHS voltando, < 0,5 s; a camera da um tranco para tras
            // Rodada 4 (gameplay): CpRewind sai logo apos o CpFail; e.dsp = re-ancora (~0,35 s depois), enquanto o mundo volta (TbOverride).
            // A fita dura o arrasto + 1 respiro, e nunca passa de 0,45 s (fica fora da contagem de 1 batida).
            double left = e.dsp > 0 ? e.dsp - AudioSettings.dspTime : RewindFx.Dur;
            rewind.Play(Mathf.Clamp((float)left + 0.08f, 0.25f, RewindFx.Dur));
            HitStop.Freeze(1 / 60.0, cond ? cond.Sb : e.sb);   // SPEC_UI_GAME §6: q0 do rebobinar congela
            if (stage != null) cam.Impulse(-stage.playerFwd + Vector3.up * 0.2f, 0.15f);
        }
        void OnFail(CheckpointEvent e) { Bad(0.6f); Desat(0.6f); vigTarget = 0; fever = false; frame.Exit(); }   // o tranco fica com o rebobinar (CpRewind)

        PSXVfx vfx;
        internal PSXVfx Vfx() { if (!vfx) vfx = FindFirstObjectByType<PSXVfx>(); return vfx; }

        // ------------------------------------------------------------ teste/previa
        internal float HypeNow => hype;
        internal int Streak => streak;
    }
}
