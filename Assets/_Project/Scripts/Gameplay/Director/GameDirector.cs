using System;
using System.Collections.Generic;
using LevantaBoi.Core;
using LevantaBoi.Rhythm;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace LevantaBoi.Gameplay
{
    /// <summary>
    /// O diretor da fatia vertical (o main.js + fsm.js do protoF): monta relogio do mundo, pista, chart e sistemas,
    /// roda a maquina de estados (titulo, corrida, foco, briga, rebobinar, transicao, resultado) e distribui o
    /// lookahead da grade e a entrada. Fluxo da fatia: Apito (sb 12) -> Cortejo -> Tunel -> Telhados -> Foco "ABRE ALAS!"
    /// (bar 96) -> transicao -> Roda A (uma frase de duelo, sb 192) -> resultado.
    /// </summary>
    [DefaultExecutionOrder(-600)]
    public sealed class GameDirector : MonoBehaviour
    {
        [Header("Dados")]
        public SongDataSO song;
        public ChartDataSO timeline;
        public ClipSetSO clips;
        public GameEventsSO events;
        public NoteBankSO noteBank;
        public SfxBankSO sfxBank;

        [Header("Cena")]
        public TrackComponent track;
        public WorldBuilder world;
        public RunVisuals visuals;
        public ActorRig tonho, boi;
        public ActorRig mascaradoPrefab;
        public MenuAudio menuAudio;
        public GameObject estandartePrefab;

        static Material PsxFromGltf(Material src)
        {
            var c = src && src.HasProperty("baseColorFactor") ? src.GetColor("baseColorFactor") : Color.white;
            var m = new Material(PsxMaterials.Lit(c)); var tex = src && src.HasProperty("baseColorTexture") ? src.GetTexture("baseColorTexture") : null;
            if (tex) m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Cull", 0); return m;
        }

        [Header("Fatia")]
        public double startSb = 12;
        public double runEndSb = 192;   // a corrida vai da rua ate a roda (boi largo e ladeira inclusos); o pulo direto para a roda so se a briga nao existir
        public double fightJumpSb = 190;
        public double fightStartSb = 192;
        public double fightEndSb = 224;
        public FinaleSystem Finale { get; private set; }   // Levanta + Festa + Fim (352-456)
        public bool autoPlay;
        [Tooltip("Bot humano (teste de sensacao): fracao de notas que o piloto erra e o erro de tempo (s).")] public float autoMiss; public double autoSd;
        public bool startOnPress = true;

        public GameContext Ctx { get; private set; }
        public GamePhase Mode { get; private set; } = GamePhase.Title;
        public RunSystem Run { get; private set; }
        public FocusSystem Focus { get; private set; }
        public CheckpointSystem Cp { get; private set; }
        public FeverSystem Fever { get; private set; }
        public ClipGrades Grades { get; private set; }
        IFightMode fight;
        SongConductor cond; AudioScheduler sched; PlayerInputReader input;
        readonly StageContext stage = new();
        readonly List<(Obstacle o, ActorRig rig)> mascs = new();
        readonly HashSet<Obstacle> mascArmado = new(), mascApanhou = new();   // ANIMADOR: golpe telegrafado / recuo, 1 vez por mascarado
        string lastClip;
        bool transitionArmed, fightJumped, fadePending;

        /// <summary>Menus de titulo e pausa (desenhados pelo Hud).</summary>
        public MenuState Menu { get; } = new();
        public bool Paused { get; private set; }
        int menuFrame = -1;

        void Awake()
        {
            Services.Register(this);
            Services.Register(stage);
            Services.Register(Menu);
            GameOptions.Load();
            // o GameEventsSO sobrevive a troca de cena (voltar ao titulo recarrega a Fatia): solta os ouvintes da cena velha
            // (FeverSystem/ClipGrades/diretor antigos). O diretor acorda antes de todo ouvinte do canal (ordem -600).
            if (events) events.ClearAll();
        }

        void OnDestroy()
        {
            Services.Unregister(this); Services.Unregister(stage); Services.Unregister(Menu);
            if (cond) cond.Resumed -= OnAudioResumed;
            if (Paused) { AudioListener.pause = false; Time.timeScale = 1; }
        }

        /// <summary>Gancho de teste: ajusta o diretor antes do Start (ex. comecar perto do foco, piloto automatico).</summary>
        public static Action<GameDirector> BeforeStart;
        /// <summary>Resultados > R: a proxima cena comeca direto neste sb (inicio do trecho mais fraco).</summary>
        static double? replaySb;
        /// <summary>O trecho que o R repete (o de rank mais baixo da partida): (sb inicial, titulo).</summary>
        public (double sb, string title)? RetryTrecho { get; private set; }

        void Start()
        {
            if (replaySb is double rs) { startSb = rs; startOnPress = false; replaySb = null; }   // Resultados > R TRECHO
            BeforeStart?.Invoke(this);
            HitStop.Clear();   // estatico: a camera lenta de uma tensao nao sobrevive a troca de cena
            cond = Services.Get<SongConductor>(); sched = Services.Get<AudioScheduler>(); input = Services.Get<PlayerInputReader>();
            cond.Bind(song);
            var beat = timeline.BuildBeatMap();
            cond.TrackMap = beat;
            var sampler = new TrackSampler(timeline, beat);
            track.Init(sampler);
            var chart = RunChart.Compile(timeline, song, clips);
            foreach (var e in chart.Errors) Debug.LogWarning("[Timeline] " + e);
            Ctx = new GameContext
            {
                cond = cond, sched = sched, events = events, stage = stage, chart = chart, track = sampler, beatMap = beat, tl = timeline, song = song, clips = clips,
                melody = new Melody(song), notes = noteBank, sfx = sfxBank, input = input, tonho = tonho, boi = boi,
                getMode = () => Mode, setMode = SetMode, auto = autoPlay, autoMiss = autoMiss, autoSd = autoSd,
            };
            Ctx.fail = r => Cp.Fail(r);
            Ctx.critical = (r, b, k) => Cp.Critical(r, b, k);   // Rodada 4: rebobinar curto
            Ctx.st.startSb = startSb;
            Run = new RunSystem(Ctx);
            Focus = new FocusSystem(Ctx);
            foreach (var f in chart.focus) Focus.Register(f, f.bar, f.prompts);
            Focus.onSuccess = OnFocusSuccess;
            Cp = new CheckpointSystem(Ctx) { playModeFor = PlayModeFor, onRestore = OnRestore, focusEndAfter = Focus.EndAfter, markFocusSkipped = Focus.MarkSkipped };
            Ctx.assistLevel = () => Cp.AssistLevel;
            Fever = new FeverSystem(Ctx);
            Grades = new ClipGrades(Ctx);
            Cp.onCarried = sb => { Grades.MarkCarried(sb); Ctx.Caption("O POVO CARREGOU"); };
            events.Fever += OnFever;
            events.CpRewind += _ => { Ctx.BotForget(); mascArmado.Clear(); mascApanhou.Clear(); foreach (var (_, r) in mascs) r.ResetMask(); };   // bot humano: decide de novo a cada tentativa
            events.RunMiss += e => { double s = cond.Sb; if (s >= 128 && s < 158) boiGap = Math.Max(6f, boiGap - 1); };   // protoF: cada fita perdida traz o Boi 1 u
            fight = Services.Get<IFightMode>();
            fight?.Build(Ctx);
            if (fight != null)
            {   // no largo do Boi (104-124) a corrida para: o que o chart tiver ali sai (a frase do Boi manda)
                chart.fitas.RemoveAll(f => fight.InFight(f.b) && f.b < 150);
                chart.obst.RemoveAll(o => fight.InFight(o.b) && o.b < 150);
            }
            if (fight != null)
            {
                fightEndSb = fight.EndSb;
                foreach (var (fid, P) in fight.FocusPhrases())
                {   // frase-foco da briga (protoF fight.js): o foco entra em P+12, prompts em P+o, cp 2 batidas antes
                    var f = timeline.focus.Find(x => x.id == fid); if (f == null) { Debug.LogWarning("[Foco] sem definicao: " + fid); continue; }
                    var pr = new List<PromptDef>(); foreach (var rr in f.rel) pr.Add(new PromptDef { b = P + rr.b, act = rr.act, hold = rr.hold });
                    Focus.Register(f, P + 12, pr);
                }
            }
            // o fim da musica (sem falha): Morre, palmas, Levantada, garupa, festa com a MESURA
            Finale = new FinaleSystem(Ctx, world.transform, (p, n) => { if (visuals) visuals.Burst(p, n); });
            {
                var endS = sampler.Sample(sampler.TbEnd - 4);
                Finale.Build(sampler.ArenaCenter, fight != null ? stage.fightAxis : new Vector3(endS.tangent.x, 0, endS.tangent.z));
                var fm = timeline.focus.Find(x => x.where == "cine" && x.onSuccess == "mesura");
                if (fm != null)
                {
                    var pr = new List<PromptDef>(); foreach (var rr in fm.rel) pr.Add(new PromptDef { b = FinaleSystem.Festa + rr.b, act = rr.act, hold = rr.hold });
                    Focus.Register(fm, FinaleSystem.Festa + (fm.barRel > 0 ? fm.barRel : 24), pr);
                }
                else Debug.LogWarning("[Foco] sem definicao da MESURA (cine)");
            }
            Cp.Build(fight != null ? fight.Cps() : FightCps());
            world.Build(sampler, beat, chart, startSb - 4, runEndSb + 6, timeline.setPieces);
            world.BuildArena(sampler.ArenaCenter, out _);
            visuals.Init(Ctx);
            SpawnMascarados();
            sched.OnGrid += OnGrid;
            input.Pressed += OnPressed;
            input.Pause += OnPauseKey;
            cond.Resumed += OnAudioResumed;
            input.Skip += OnSkipKey;
            PlaceAtStart();
            if (!startOnPress) Begin(); else { SetMode(GamePhase.Title); OpenMenu(MenuState.Page.Main); if (menuAudio) menuAudio.TituloMusica(true); }
        }

        IEnumerable<CpDef> FightCps()
        {
            yield return new CpDef { id = "f" + fightStartSb, b = fightStartSb, kind = "fight" };
            yield return new CpDef { id = "f" + fightStartSb + "c", b = fightStartSb + 4, kind = "fight" };
        }

        void SpawnMascarados()
        {
            foreach (var o in Ctx.chart.obst)
            {
                if (o.kind != "masc") continue;
                var go = new GameObject("Mascarado_" + o.id); go.transform.SetParent(world.transform, false);
                var rig = go.AddComponent<ActorRig>(); rig.kind = ActorRig.Kind.Mascarado; rig.DanceIdle = "mascGinga";   // ANIMADOR: ginga larga provocativa (laco de 2 tempos) rig.Speed01 = 0.8f;
                var s = Ctx.track.Sample((float)Ctx.beatMap.TB(o.b));
                rig.SetPose(s.Lateral(o.x), -s.tangent, 0, 0, 0);
                mascs.Add((o, rig));
            }
        }

        void PlaceAtStart()
        {
            stage.tb = (float)Ctx.beatMap.TB(startSb);
            Run.Update(0, startSb, stage.tb, false);
            tonho.SetPose(Run.Pos, Run.Fwd, 0, 0, 0);
            PublishStage(startSb);
        }

        void Begin()
        {
            Menu.page = MenuState.Page.None;
            events.RaiseTitleCard("", 0);
            // comecando no meio (teste/atalho): o que ficou para tras nao conta como erro
            foreach (var f in Ctx.chart.fitas) if (f.b < startSb - 1e-6) f.state = ItemState.Skip;
            foreach (var o in Ctx.chart.obst) if (o.b < startSb - 1e-6) o.state = ItemState.Skip;
            Focus.MarkSkipped(-1e9, startSb - 0.01);
            // comecando numa secao adiantada: as fitas que uma run boa ja teria amarrado (protoF main.js preTie)
            int preTie = startSb >= 416 ? 24 : startSb >= 352 ? 21 : startSb >= 304 ? 18 : startSb >= 256 ? 12 : startSb >= 192 ? 6 : startSb >= 128 ? 2 : 0;
            Ctx.st.tied = Math.Max(Ctx.st.tied, preTie);
            {   // PLAYTEST_1 P7: no FACIL, 1 a cada 2 obstaculos de tecla na 1a frase de cada secao sai (o prop fica de cenario)
                string clip = null; int n = 0;
                foreach (var o in Ctx.chart.obst)
                {
                    o.easy = false;
                    if (o.auto || !Ctx.FacilThin(o.b) || !(o.jumpable || o.golpe || o.kind == "cesto")) continue;   // Rodada 5: automatico nao conta nem some (o Tonho precisa pular)
                    var c = Ctx.clips.At(o.b)?.id; if (c != clip) { clip = c; n = 0; }
                    if (n++ % 2 == 1) { o.easy = true; if (o.state == ItemState.None) o.state = ItemState.Skip; }
                }
                // playtest ("muito apertado"): entre duas teclas de obstaculo no minimo 1 batida (FACIL 2), e nenhuma colada num foco
                // da corrida (da marca do foco, bar - CueLead - 1, ate 1 batida depois do fim). A que sobra vira cenario.
                double gap = Ctx.Facil ? 2 : 1, prev = double.NegativeInfinity;
                foreach (var o in Ctx.chart.obst)
                {
                    if (o.easy || o.auto || !(o.jumpable || o.golpe || o.kind == "cesto")) continue;
                    bool nearFocus = false;
                    foreach (var f in Ctx.chart.focus) if (f.where == "run" && o.b >= f.bar - Ctx.CueLead - 1 && o.b <= f.bar + f.bars * 2 + 1) nearFocus = true;
                    if (o.b - prev < gap - 1e-6 || nearFocus) { o.easy = true; if (o.state == ItemState.None) o.state = ItemState.Skip; Debug.Log($"[Densidade] {o.kind}@{o.b} vira cenario ({(nearFocus ? "colado no foco" : "colado no anterior")})"); }
                    else prev = o.b;
                }
                Focus.ResetFrom(startSb);
                Ctx.tensionKeys.Clear();
                foreach (var o in Ctx.chart.obst) if (o.tension && !o.easy) Ctx.tensionKeys.Add(o.id);
            }
            if (startSb >= 352) { Ctx.st.boiDown = startSb < 383; Ctx.st.boiUp = !Ctx.st.boiDown; Ctx.st.boiDownSb = startSb - 4; }
            Finale?.ResetFrom(startSb);
            Focus.ResetFrom(startSb);
            Run.Reset(startSb);
            Cp.TakeStart(startSb);
            double dsp0 = cond.Play(startSb);
            var c0 = clips ? clips.At(startSb) : null;      // comecando no meio de um clipe: entra nele ja
            if (c0 != null) EnterClip(c0, startSb, dsp0);
            sched.ResetGrid(startSb);
            SetMode(PlaymodeOrRun(startSb));
            Ctx.PublishScore();
        }

        GamePhase PlaymodeOrRun(double sb) => PlayModeFor(sb);
        GamePhase PlayModeFor(double sb) => Finale != null && FinaleSystem.Owns(sb) ? GamePhase.Cine : fight != null && fight.InFight(sb) ? GamePhase.Fight : GamePhase.Run;

        void SetMode(GamePhase m)
        {
            if (Mode == m) return;
            Mode = m;
            stage.mode = m switch
            {
                GamePhase.Run => StageContext.Mode.Run, GamePhase.Focus => StageContext.Mode.Focus, GamePhase.Fight => StageContext.Mode.Fight,
                GamePhase.Rewind => StageContext.Mode.Rewind, GamePhase.CountIn => StageContext.Mode.CountIn, GamePhase.Results => StageContext.Mode.Results,
                GamePhase.Transition or GamePhase.Cine => StageContext.Mode.Cine, _ => StageContext.Mode.Title,
            };
            tonho.DanceIdle = m == GamePhase.Fight ? "pisada" : "run";
        }

        // ------------------------------------------------------------ grade (lookahead ~120 ms)
        void OnGrid(double sb, double dsp)
        {
            if (Ctx == null) return;
            var m = Mode;
            if (m == GamePhase.Run || m == GamePhase.Focus) { Run.Lookahead(sb, dsp); }
            if (m == GamePhase.Run || m == GamePhase.Focus || m == GamePhase.Fight || m == GamePhase.Cine) Focus.Lookahead(sb, dsp);
            if (fight != null && (m == GamePhase.Fight || m == GamePhase.Focus) && fight.InFight(sb)) fight.Lookahead(sb, dsp);
            if (m != GamePhase.Rewind && m != GamePhase.CountIn && clips != null)
            {
                var c = clips.clips.Find(x => Math.Abs(x.b0 - sb) < 1e-6);
                if (c != null && c.id != lastClip) EnterClip(c, sb, dsp);
            }
        }

        void EnterClip(ClipDef c, double sb, double dsp)
        {
            lastClip = c.id;
            events.RaiseClipEnter(new ClipEvent { id = c.id, sb = sb, dsp = dsp, title = c.title, mec = c.mec, pal = c.pal, bars = (int)((c.b1 - c.b0) / 2) });
            if (!string.IsNullOrEmpty(c.title)) Ctx.At(dsp, () => events.RaiseTitleCard(c.title, 1.6f));
        }

        // ------------------------------------------------------------ entrada
        void OnPressed(string act, double realTime)
        {
            if (Ctx == null || Paused) return;
            if (Mode == GamePhase.Title) return;   // o titulo e um menu (MenuInput)
            if (Mode == GamePhase.Results) { if (Menu.resultsHold) return; if (act == "golpe" || act == "ginga") SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex >= 0 ? SceneManager.GetActiveScene().name : "Fatia"); return; }
            if (Mode == GamePhase.Rewind || Mode == GamePhase.CountIn) { if (act == "golpe" || act == "ginga") Cp.AcceptSkip(); return; }   // V4: Espaco aceita o "deixa passar" no rebobinar
            double heard = cond.HeardOfInput(realTime);
            switch (Mode)
            {
                case GamePhase.Focus: Focus.Press(act, heard); break;
                case GamePhase.Run: Run.Press(act, heard); break;
                case GamePhase.Fight: fight?.Press(act, heard); break;
                case GamePhase.Cine: Finale?.Press(act, heard); break;
            }
        }

        // ------------------------------------------------------------ quadro a quadro
        void Update()
        {
            if (Ctx == null) return;
            if (Mode == GamePhase.Results && !Menu.Open) ResultsKeys();
            if (Menu.Open) MenuInput();
            if (Paused) return;
            DebugKeys();
            if (Mode == GamePhase.Title)
            {
                PublishStage(startSb);
                if (stage.titleOn) { tonho.SetPose(stage.titleSpawn, stage.titleFacing, 0, 0, 0); tonho.DanceIdle = "pisada"; }   // no largo do titulo, de frente
                else tonho.SetPose(Run.Pos, Run.Fwd, 0, 0, 0);
                tonho.Speed01 = 0; return;
            }
            Ctx.PumpTimed();
            Ctx.cond.SetLayers(Ctx.st.chain, Ctx.st.fever);   // agbe 8, gongue 16, sanfona8va 32, FEVER (song.json chainMin/fever)
            float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
            double sb = cond.Sb;
            float tb = (float)cond.Tb;
            switch (Mode)
            {
                case GamePhase.Run:
                    Focus.Update(sb); if (Mode != GamePhase.Run) break;
                    Cp.Update(sb);
                    Run.Update(dt, sb, tb, true);
                    if (Ctx.auto) Run.AutoPress(sb, Ctx.Heard);
                    if (sb >= runEndSb && !transitionArmed) JumpToFight();
                    StageBoiRun(sb, dt);
                    if (fight != null && fight.InFight(sb)) { SetMode(GamePhase.Fight); fight.Tick(dt, sb); }   // CAMERA: posa a briga no mesmo quadro (sem 1 quadro na arena)
                    break;
                case GamePhase.Focus:
                    Focus.Update(sb); Focus.AutoStep();
                    Cp.Update(sb);
                    if (stage.focusWhere == "run" || Mode == GamePhase.Run) Run.Update(dt, sb, tb, false);
                    else if (stage.focusWhere == "cine" || Mode == GamePhase.Cine) Finale?.Update(dt, sb);
                    else fight?.Tick(dt, sb);
                    break;
                case GamePhase.Fight:
                    if (fadePending && sb >= fightStartSb - 0.3) { fadePending = false; events.RaiseFade(0, 0.35f); }
                    Focus.Update(sb); Cp.Update(sb);
                    fight?.Tick(dt, sb);
                    if (sb < fightEndSb && fight != null && !fight.InFight(sb)) { SetMode(GamePhase.Run); break; }   // fim do largo do Boi: volta a correr
                    if (sb >= fightEndSb) { if (Finale != null && sb < FinaleSystem.Fim) SetMode(GamePhase.Cine); else Results(); }
                    break;
                case GamePhase.Cine:
                    Focus.Update(sb); if (Mode == GamePhase.Focus) break;
                    Finale.Update(dt, sb);
                    if (sb >= FinaleSystem.Fim) Results();
                    break;
                case GamePhase.Rewind:
                case GamePhase.CountIn:
                    Cp.TickRewind();
                    tb = Cp.TbOverride ?? tb;
                    if (PlayModeFor(sb) == GamePhase.Run || Mode == GamePhase.Rewind) Run.Update(dt, sb, tb, false);
                    break;
                case GamePhase.Transition:
                    if (fightJumped && cond.Timeline.Last.sb >= fightJumpSb - 0.01 && Ctx.Heard >= cond.Timeline.Last.dsp && sb >= fightJumpSb)
                    {
                        fadePending = true;
                        SetMode(GamePhase.Fight);
                    }
                    break;
            }
            // Tonho na pista (corrida) ou na roda (briga posiciona pelo stage)
            if (Mode == GamePhase.Run || Mode == GamePhase.Rewind || Mode == GamePhase.CountIn || (Mode == GamePhase.Focus && stage.focusWhere == "run"))
            {
                tonho.Speed01 = Mathf.Clamp01((float)(Ctx.beatMap.BaseSpeed(sb) * Ctx.beatMap.FocusMul(sb)) * 1.2f);
                tonho.SetPose(Run.Pos, Run.Fwd, Run.Lean, Run.JumpY, Run.Bank);
            }
            else if (Mode == GamePhase.Cine || (Mode == GamePhase.Focus && stage.focusWhere == "cine")) tonho.Speed01 = stage.rideOn ? 1f : 0.7f;
            else if (Mode == GamePhase.Fight || Mode == GamePhase.Focus) { tonho.Speed01 = stage.ringRun ? 1f : 0.6f; tonho.DanceIdle = stage.ringRun ? "run" : "pisada"; }
            stage.tb = Mode == GamePhase.Rewind && Cp.TbOverride.HasValue ? Cp.TbOverride.Value : tb;
            PublishStage(sb);
            UpdateMascarados(sb);
        }

        void PublishStage(double sb)
        {
            stage.sb = (float)sb;
            if (boi && Ctx != null) boi.boiRibbonsTied = Ctx.st.tied;   // as fitas do Boi enchem de cor
            stage.playerPos = Mode == GamePhase.Fight || Mode == GamePhase.Cine || (Mode == GamePhase.Focus && stage.focusWhere != "run") ? stage.tonPos : Run.Pos;
            stage.playerFwd = Run.Fwd; stage.playerSide = Run.Side; stage.playerX = Ctx.st.x; stage.playerV = Ctx.st.v; stage.jumpY = Run.JumpY; stage.lean = Run.Lean;
            stage.inFight = Mode == GamePhase.Fight || (Mode == GamePhase.Focus && stage.focusWhere == "fight") || (Mode == GamePhase.Transition && fightJumped);
            stage.clipId = lastClip; stage.autoPlay = Ctx != null && Ctx.auto;
            stage.rewindTargetSb = Cp.Rw != null ? Cp.Rw.sbTarget : double.NaN;
        }

        // ------------------------------------------------------------ o Boi na corrida (protoF stage.js: largo 99-128, ladeira 128-190)
        float boiGap = 11, boiGapS = 11; bool chapeuDito;
        void StageBoiRun(double sb, float dt)
        {
            if (!boi || fight == null || sb >= 190) return;
            var bm = Ctx.beatMap; var tr = Ctx.track;
            var (bc, bax) = fight.BoiLargo;
            var spot = bc + bax * (3.2f * (0.5f + 0.5f * Sizes.Boi));   // BoiScale: mesma distancia da briga   // onde o Boi fica na frase do largo
            Vector3 p, f = bax; float jumpY = 0;
            if (sb < 99) { boi.SetPose(spot + Vector3.down * 60, bax, 0, 0, 0); return; }   // fora de cena
            if (sb < 104) { float e = LBMath.Smooth((float)((sb - 99) / 5)); p = spot + bax * ((1 - e) * 14 * 1.33f); f = -bax; boi.DanceIdle = sb < 103 ? "run" : "scrape"; }
            else if (sb < 128)
            {   // depois da frase: leva o chapeu do Kel e foge pela rua
                float k = (float)Math.Max(0, sb - 124); p = spot + bax * (k * k * 1.6f * 1.33f); boi.DanceIdle = sb >= 124 ? "run" : "bambole";
                if (sb >= 124.5 && !chapeuDito) { chapeuDito = true; Ctx.Caption("O BOI LEVOU O CHAPÉU!"); }
            }
            else
            {
                double ahead; float lat = Mathf.Sin((float)sb * 0.5f) * 1.4f;
                if (sb < 158)
                {   // CORRE: o Boi vem atras, a distancia segue o jogador (6..14 u)
                    boiGapS += (Mathf.Clamp(boiGap, 6 * Sizes.Boi, 14) - boiGapS) * Mathf.Min(1, dt * 3);
                    ahead = bm.TB(sb) - boiGapS / 4 - (sb < 130 ? (130 - sb) * 0.8 : 0); lat *= 0.6f;
                }
                else if (sb < 161) { float k = LBMath.Smooth((float)((sb - 158) / 3)); ahead = bm.TB(sb) + Mathf.Lerp(-1.5f, 4.5f, k); jumpY = Mathf.Sin(k * Mathf.PI) * 3.4f * 1.33f * Sizes.Boi; }   // salta por cima do Tonho
                else ahead = bm.TB(Math.Min(sb, 184)) + 4.5;
                var s = tr.Sample((float)ahead); f = new Vector3(s.tangent.x, 0, s.tangent.z).normalized;
                p = s.pos + s.side * lat;
                if (sb >= 184)
                {   // entra na roda: vai para o lugar da Roda A
                    var end = tr.Sample(tr.TbEnd - 4); var ax = new Vector3(end.tangent.x, 0, end.tangent.z).normalized;
                    float e = LBMath.Smooth((float)((sb - 184) / 6)); p = Vector3.Lerp(s.pos, tr.ArenaCenter + ax * 3.2f, e); f = Vector3.Slerp(f, -ax, e);
                }
                boi.DanceIdle = "run";
                if (sb < 184) foreach (var o in Ctx.chart.obst) if (o.kind == "cesto" && !double.IsNaN(o.kick) && sb >= o.kick - 0.25 && sb < o.kick + 0.4) { boi.DanceIdle = "kick"; break; }   // coice no cesto
            }
            // (o pulo NAO entra em p: o ActorRig ja soma up*jumpY no LateUpdate; antes ia 2x alto, BOI-ARTE)
            boi.SetPose(p, f, 0, jumpY, 0);
        }

        void UpdateMascarados(double sb)
        {
            foreach (var (o, rig) in mascs)
            {
                var s = Ctx.track.Sample((float)Ctx.beatMap.TB(o.b));
                bool joined = o.state == ItemState.Ok;
                bool passed = o.state != ItemState.None && !joined;
                var p = s.Lateral(o.x);
                if (joined) { p = s.Lateral(o.x + 3.2f) ; rig.DanceIdle = "giro"; } else rig.DanceIdle = "mascGinga";
                // ANIMADOR: o golpe do mascarado arma 1 tempo antes, contato em o.b; quando o Tonho acerta, recua (a mascara voa)
                if (o.state == ItemState.None && sb >= o.b - 1 && sb < o.b && mascArmado.Add(o)) rig.SetMove("mascGolpe", o.b, 1.5f);
                if (joined && mascApanhou.Add(o)) { rig.SetMove("mascApanha", sb, 1.5f); rig.FlyMask(s.tangent); }   // a mascara voa ao longo da rua (ANIMADOR MaskFly)
                rig.SetPose(p, joined ? s.tangent : -s.tangent, 0, 0, 0);
                // depois que passa, sai de cena antes de a camera (3 tb atras) chegar nele
                rig.gameObject.SetActive(sb < o.b + 1.5);
            }
        }

        // ------------------------------------------------------------ fluxo da fatia
        void OnFocusSuccess(string what, double sb)
        {
            if (what == "abreAlas") { Ctx.Caption("ABRE ALAS!"); visuals.Burst(Run.Pos + Vector3.up * 2, 80); return; }
            if (what == "mesura")
            {   // festa (protoF fight.js finisher mesura): Tonho e Boi se curvam juntos, o povo explode
                double b0 = Math.Round(sb / 2) * 2;
                tonho.SetMove("mesura", b0, 2); if (boi) boi.SetMove("mesura", b0, 2);
                Ctx.Caption("MESURA!"); visuals.Burst(stage.fightCenter + Vector3.up * 2.4f, 120); stage.Kick(6);
                events.RaiseFinale(new FightEvent { kind = "mesura", sb = sb, dsp = cond.DspOfSb(b0) });
                return;
            }
            if (fight != null && fight.OnFocusSuccess(what, sb)) visuals.Burst(stage.fightCenter + Vector3.up * 2.2f, 80);
        }

        void OnRestore(double sbT)
        {
            Run.Reset(sbT);
            Focus.ResetFrom(sbT);
            fight?.ResetFrom(sbT);
            Finale?.ResetFrom(sbT);
            lastClip = clips?.At(sbT)?.id;
            if (sbT < runEndSb) { transitionArmed = false; fightJumped = false; }
        }

        /// <summary>Fim da rua: escurece, pula a musica para 2 batidas antes da Roda A e entra no duelo.</summary>
        public void JumpToFight()
        {
            if (transitionArmed) return;
            transitionArmed = true;
            Focus.ResetFrom(1e9);
            SetMode(GamePhase.Transition);
            events.RaiseFade(1, 0.5f);
            double barSb = Quantizer.NextBar(cond.Sb + 0.6);
            double at = cond.DspOfSb(barSb);
            cond.SeekAt(at, fightJumpSb);
            fightJumped = true;
            Ctx.At(at, () => events.RaiseTitleCard("RODA A\nEMBAIXADA", 1.4f));
            Cp.TakeStart(fightStartSb);
        }

        // FEVER: o som (contrato AUDIO V4). Camadas pelo SetLayers; aqui so o que e pontual.
        void OnFever(FeverEvent e)
        {
            switch (e.kind)
            {
                case "on":
                    {
                        double bar = cond.DspOfSb(Quantizer.NextBar(cond.Sb + 0.05));
                        Ctx.Sfx("apito", bar, 0.6f); Ctx.Sfx("apito", bar + 0.12, 0.6f); Ctx.Sfx("alfaiaUnissono", bar, 0.9f);
                        break;
                    }
                case "warn": cond.MuteStemBeat("gongue", e.dsp); break;
            }
        }

        void Results()
        {
            SetMode(GamePhase.Results);
            if (estandartePrefab)
            {   // o Estandarte (UNITY-ASSETS env_estandarte) fincado ao lado do Tonho na roda
                var e = Instantiate(estandartePrefab, world.transform); e.name = "Estandarte_Resultado";
                // ao lado do Tonho, do lado de fora do quadro do resultado (a camera "results" do CameraRig: em diagonal a frente dele)
                var f = stage.fightCenter - stage.tonPos; f.y = 0; f = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
                var side = Vector3.Cross(Vector3.up, f).normalized;
                var toCam = (f * 0.6f + side * 0.8f).normalized; var right = (f * 0.8f - side * 0.6f).normalized;
                e.transform.position = stage.tonPos + right * 1.5f - toCam * 0.4f;
                e.transform.rotation = Quaternion.LookRotation(toCam, Vector3.up);
                foreach (var r in e.GetComponentsInChildren<Renderer>()) r.sharedMaterials = System.Array.ConvertAll(r.sharedMaterials, m => PsxFromGltf(m));
            }
            events.RaiseFade(0f, 0.5f);   // sem veu: a roda, o Tonho e o Estandarte ficam legiveis a direita do painel
            var st = Ctx.st;
            Fever.Off("fim");
            Grades.Final(cond.Sb);
            string grades = string.Join("\n", Grades.Lines());
            RetryTrecho = WeakestTrecho();
            events.RaiseResults($"{(Ctx.auto ? "AUTOMÁTICO\n" : "")}{(Ctx.Facil ? "MODO FÁCIL\n" : "")}{(cond.Sb >= FinaleSystem.Fim - 0.5 ? "FIM DA BRINCADEIRA" : "FIM DA FATIA")}\n\nPONTOS  {st.score}\nCOMBO MÁX.  {st.maxChain}\nDE NOVO  {st.rewinds}\n\n{grades}\nNOTA  {Grades.Overall()}\n{(RetryTrecho != null ? $"TRECHO  {RetryTrecho.Value.title}" : "")}\n\naperte ESPACO para jogar de novo");
            double t = cond.DspOfSb(Quantizer.NextBar(cond.Sb + 2));
            Ctx.At(t, () => cond.Stop());
        }

        // ------------------------------------------------------------ menus (titulo e pausa: layout do protoF, REV_UX 10)
        void OpenMenu(MenuState.Page p, int sel = 0)
        {
            Menu.page = p; Menu.sel = sel; menuFrame = Time.frameCount;
            RebuildMenu();
        }

        void RebuildMenu()
        {
            var L = new List<MenuState.Item>();
            void Add(string k, string t) => L.Add(new MenuState.Item { key = k, label = t });
            void Tog(string k, string t, bool on, string hint = null) => L.Add(new MenuState.Item { key = k, label = t, on = on, value = on ? "LIGADO" : "DESLIGADO", hint = hint });
            switch (Menu.page)
            {
                case MenuState.Page.Main: Add("jogar", "JOGAR"); Add("assistir", "VER A RODA"); Add("como", "COMO JOGAR"); Add("opc", "OPÇÕES"); break;   // SPEC_UI_GAME §8: CALIBRAR mora em OPCOES
                case MenuState.Page.Pause: Add("continuar", "CONTINUAR"); Add("recomecar", "RECOMEÇAR TRECHO"); Add("opc", "OPÇÕES"); Add("sair", "SAIR PARA O TÍTULO"); break;
                case MenuState.Page.Opc:
                    // protoF GM.MENU_OPC: a mesma lista no titulo e na pausa (FILTRO PSX so no titulo)
                    // PLAYTEST_1 P7: um so ajuste de facil = o MODO BRINCANTE
                    L.Add(new MenuState.Item { key = "brincante", label = "DIFICULDADE", value = cond.Latency.brincante ? "FÁCIL (BRINCANTE)" : "NORMAL", on = cond.Latency.brincante, hint = "FÁCIL: JANELAS 2X, AVISO MAIS CEDO, MAIS FÔLEGO, INÍCIO MAIS CALMO" });
                    Tog("assist", "AJUDA AUTOMÁTICA", GameOptions.Assist, "ERROU MUITO? O JOGO FACILITA O TRECHO");
                    int ms = Mathf.RoundToInt((float)(cond.Latency.inputOffset * 1000));
                    L.Add(new MenuState.Item { key = "offset", label = "AJUSTE DO TEMPO", value = (ms > 0 ? "+" : "") + ms + " MS", slider = true, on = ms != 0, hint = "← → DE 5 EM 5 MS · OU USE CALIBRAR" });
                    if (Menu.optFrom != MenuState.Page.Pause) Tog("psx", "FILTRO PSX", GameOptions.Psx);
                    Tog("flash", "REDUZIR FLASHES", GameOptions.ReduceFlash);
                    Tog("tremida", "REDUZIR MOVIMENTO", GameOptions.ReduceShake, "MENOS TREMIDA NA CÂMERA E MENOS ANIMAÇÃO NA TELA");   // UI_REF: movimento reduzido (camera + HUD)
                    Tog("pontos", "MOSTRAR PONTOS", GameOptions.ShowScore);
                    if (Menu.optFrom != MenuState.Page.Pause) Add("calib", "CALIBRAR");   // SPEC_UI_GAME §8 (so no titulo: precisa da musica parada)
                    Add("voltar", "VOLTAR");
                    break;
            }
            Menu.items = L.ToArray();
            Menu.sel = Mathf.Clamp(Menu.sel, 0, Mathf.Max(0, Menu.items.Length - 1));
        }

        static bool Hit(params UnityEngine.InputSystem.Controls.ButtonControl[] bs) { foreach (var b in bs) if (b != null && b.wasPressedThisFrame) return true; return false; }

        void MenuInput()
        {
            if (Menu.bootUp) return;   // UI-UX: a tela de boot (aviso de luzes) esta na frente; o Hud a fecha com qualquer tecla
            if (Time.frameCount == menuFrame) return;   // a tecla que abriu o menu nao conta
            var kb = Keyboard.current; var gp = Gamepad.current;
            bool up = Hit(kb?.upArrowKey, kb?.wKey, gp?.dpad.up), dn = Hit(kb?.downArrowKey, kb?.sKey, gp?.dpad.down);
            bool lf = Hit(kb?.leftArrowKey, kb?.aKey, gp?.dpad.left), rt = Hit(kb?.rightArrowKey, kb?.dKey, gp?.dpad.right);
            bool ok = Hit(kb?.spaceKey, kb?.enterKey, kb?.numpadEnterKey, kb?.jKey, gp?.buttonSouth);
            bool back = Hit(kb?.backspaceKey, gp?.buttonEast);   // Esc / Start chegam pelo OnPauseKey
            if (Menu.page == MenuState.Page.Main && Hit(kb?.cKey)) { StartCalib(); return; }   // atalho do protoF (nao aparece)
            MenuNav(up, dn, lf, rt, ok, back);
        }

        /// <summary>Um passo de navegacao no menu aberto (publico para os testes).</summary>
        public void MenuNav(bool up, bool dn, bool lf, bool rt, bool ok, bool back)
        {
            var M = Menu; int n = M.items.Length;
            if (M.page == MenuState.Page.Como) { if (ok || back) OpenMenu(MenuState.Page.Main, 2); return; }
            if (M.page == MenuState.Page.Calib) { if (calib != null && calib.Tick(ok, lf, rt, ok, back)) { if (back && menuAudio) menuAudio.Voltar(); BackToCalibItem(); } return; }
            if (n == 0) return;
            if (up || dn) { M.sel = (M.sel + (dn ? 1 : n - 1)) % n; if (menuAudio) menuAudio.Mover(M.sel); return; }
            if (back) { MenuBack(); return; }
            var it = M.items[M.sel];
            if (it.key == "offset")
            {   // AJUSTE DO TEMPO: atraso da tecla, de 5 em 5 ms, +-250 ms (protoF A.cal.input)
                if (!(lf || rt)) return;
                cond.Latency.inputOffset = Math.Round(Math.Clamp(cond.Latency.inputOffset + (rt ? 0.005 : -0.005), -0.25, 0.25), 3);
                cond.SaveLatency(); RebuildMenu(); if (menuAudio) menuAudio.Mover(M.sel + (rt ? 1 : 0)); return;
            }
            if ((lf || rt) && M.page == MenuState.Page.Opc && it.value != null && !it.slider) ok = true;   // seta tambem liga/desliga
            if (!ok) return;
            if (menuAudio)
            {
                if (it.key == "jogar" || it.key == "assistir") menuAudio.Jogar();
                else if (it.key == "voltar") { }   // MenuBack toca o voltar
                else if (it.key == "continuar" || it.key == "recomecar") menuAudio.Despausa(true);
                else if (it.key == "sair") menuAudio.Despausa(false);
                else if (it.value != null && !it.slider) menuAudio.Opcao(!it.on);
                else menuAudio.Selecionar();
            }
            switch (it.key)
            {
                case "jogar": Begin(); break;
                case "assistir": autoPlay = true; Ctx.auto = true; Begin(); break;   // pedido do usuario: o piloto perfeito joga sozinho (pausa/Esc seguem)
                case "como": OpenMenu(MenuState.Page.Como); break;
                case "calib": StartCalib(); break;
                case "assist": GameOptions.Assist = !GameOptions.Assist; GameOptions.Save(); RebuildMenu(); break;
                case "opc": M.optFrom = M.page; OpenMenu(MenuState.Page.Opc); break;
                case "voltar": MenuBack(); break;
                case "continuar": Resume(); break;
                case "recomecar": Resume(); Cp.Restart(); break;
                case "sair": Resume(); SceneManager.LoadScene(SceneManager.GetActiveScene().name); break;
                case "brincante": cond.Latency.brincante = !cond.Latency.brincante; cond.SaveLatency(); RebuildMenu(); break;
                case "psx": GameOptions.Psx = !GameOptions.Psx; GameOptions.Save(); RebuildMenu(); break;
                case "flash": GameOptions.ReduceFlash = !GameOptions.ReduceFlash; GameOptions.Save(); RebuildMenu(); break;
                case "tremida": GameOptions.ReduceShake = !GameOptions.ReduceShake; GameOptions.Save(); RebuildMenu(); break;
                case "pontos": GameOptions.ShowScore = !GameOptions.ShowScore; GameOptions.Save(); RebuildMenu(); break;
            }
        }

        void MenuBack()
        {
            var M = Menu;
            if (M.page == MenuState.Page.Calib) { MenuNav(false, false, false, false, false, true); return; }   // o Tick toca o voltar
            if (menuAudio && M.page != MenuState.Page.Pause) menuAudio.Voltar();
            if (M.page == MenuState.Page.Opc) OpenMenu(M.optFrom, M.optFrom == MenuState.Page.Main ? 3 : 2);
            else if (M.page == MenuState.Page.Como) OpenMenu(MenuState.Page.Main, 2);
            else if (M.page == MenuState.Page.Pause) { if (menuAudio) menuAudio.Despausa(true); Resume(); }
        }


        CalibrationFlow calib;
        // o CALIBRAR volta para as OPCOES com a linha CALIBRAR escolhida
        void BackToCalibItem()
        {
            Menu.optFrom = MenuState.Page.Main; OpenMenu(MenuState.Page.Opc);
            Menu.sel = Mathf.Max(0, System.Array.FindIndex(Menu.items, i => i.key == "calib"));
        }

        public void StartCalib()
        {
            if (Mode != GamePhase.Title) return;
            calib ??= new CalibrationFlow(cond, menuAudio, Menu.calib);
            OpenMenu(MenuState.Page.Calib); calib.Start();
        }

        /// <summary>
        /// ↓/S/dpad-baixo ("PularTrecho"). PLAYTEST_1 P1: era tambem um atalho de teste para a briga, e a mesma tecla navega
        /// o menu de pausa, entao pausar e descer no menu levava o jogo para o boss. Agora so aceita o "o mestre deixa passar"
        /// no rebobinar/contagem, e nunca com menu aberto. O atalho para a briga virou F8 (DebugKeys).
        /// </summary>
        public void OnSkipKey()
        {
            if (Ctx == null || Paused || Menu.page != MenuState.Page.None) return;
            if (Mode == GamePhase.Rewind || Mode == GamePhase.CountIn) Cp.AcceptSkip();   // "o mestre deixa passar"
        }

        /// <summary>Resultados (SPEC_UI_GAME): ESPACO de novo (OnPressed), R = repete o trecho mais fraco, ESC = menu (OnPauseKey).</summary>
        void ResultsKeys()
        {
            var kb = Keyboard.current; if (kb == null || !kb.rKey.wasPressedThisFrame || RetryTrecho == null) return;
            replaySb = RetryTrecho.Value.sb; SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        (double, string)? WeakestTrecho()
        {
            if (clips == null) return null;
            ClipDef best = null; float bk = float.MaxValue;
            foreach (var c in clips.clips)
            {
                if (!Grades.stats.ContainsKey(c.id)) continue;
                int mx = ClipGrades.MaxOf(c.id); if (mx <= 0) continue;
                float k = Grades.score.TryGetValue(c.id, out var p) ? (float)p / mx : 0;
                if (k < bk) { bk = k; best = c; }
            }
            return best == null ? null : (Math.Floor(best.b0 / 2) * 2, string.IsNullOrEmpty(best.title) ? best.id.ToUpperInvariant() : best.title);
        }

        void OnPauseKey()
        {
            if (Ctx == null) return;
            if (Mode == GamePhase.Results) { SceneManager.LoadScene(SceneManager.GetActiveScene().name); return; }   // Resultados > ESC MENU (a cena abre no titulo)
            if (Mode == GamePhase.Title) { if (Menu.page != MenuState.Page.Main) MenuBack(); return; }
            if (Paused) { if (Time.frameCount != menuFrame) MenuBack(); return; }
            PauseGame();
        }

        /// <summary>Pausa de verdade: o AudioListener.pause congela o relogio dsp (como o ctx.suspend do protoF) e o jogo para junto.</summary>
        public void PauseGame()
        {
            if (Paused || Ctx == null || Mode == GamePhase.Title || Mode == GamePhase.Results) return;
            Paused = true; cond.Pause(true); Time.timeScale = 0;
            OpenMenu(MenuState.Page.Pause);
            if (menuAudio) menuAudio.Pausa();
        }

        public void Resume()
        {
            if (!Paused) return;
            Paused = false; Menu.page = MenuState.Page.None;
            Time.timeScale = 1; cond.Pause(false);
        }

        void OnAudioResumed(double pauseDsp, double d) { Ctx?.ShiftTimed(pauseDsp, d); Cp?.Shift(pauseDsp, d); }

        void OnApplicationFocus(bool has) { if (!has && !Application.isBatchMode && Application.isPlaying) PauseGame(); }

        void DebugKeys()
        {
            var kb = Keyboard.current; if (kb == null) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (kb.f8Key.wasPressedThisFrame && (Mode == GamePhase.Run || Mode == GamePhase.Focus)) JumpToFight();   // atalho de teste (antes era ↓); nunca no jogo publicado
#endif
            if (kb.f9Key.wasPressedThisFrame) { Ctx.auto = !Ctx.auto; Ctx.Caption(Ctx.auto ? "PILOTO AUTOMATICO" : "MAOS NO TECLADO"); }
            if (kb.bKey.wasPressedThisFrame) { cond.Latency.brincante = !cond.Latency.brincante; cond.SaveLatency(); Ctx.Caption(cond.Latency.brincante ? "MODO BRINCANTE (janelas x2)" : "MODO NORMAL"); }
            if (kb.leftBracketKey.wasPressedThisFrame) { cond.Latency.audioOffset -= 0.01; cond.SaveLatency(); Ctx.Caption($"ATRASO DO SOM {cond.Latency.audioOffset * 1000:0} ms"); }
            if (kb.rightBracketKey.wasPressedThisFrame) { cond.Latency.audioOffset += 0.01; cond.SaveLatency(); Ctx.Caption($"ATRASO DO SOM {cond.Latency.audioOffset * 1000:0} ms"); }
        }
    }
}
