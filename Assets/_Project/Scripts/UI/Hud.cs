using System;
using System.Collections.Generic;
using LevantaBoi.Core;
using LevantaBoi.Rhythm;
using UnityEngine;
using UnityEngine.UI;

namespace LevantaBoi.UI
{
    /// <summary>
    /// HUD da fatia no guia de estilo do REV_UX §c: desenhado em software num framebuffer de 480x270 (a mesma grade do
    /// RT do PSXDisplay), so pixel inteiro, cor 15 bits, transparencia so opaca/50-50/dithering, e escalado no fim com
    /// filtro Point num RawImage com o mesmo letterbox 16:9 do jogo. Fonte bitmap 5x7 propria (PixelFont) e os 8
    /// icones do conjunto fechado (UiIcons). Uma camada de texto nao-prompt por vez (fix 8).
    /// So escuta o GameEventsSO e le o StageContext/SongConductor: nao conhece o Gameplay.
    /// </summary>
    public sealed class Hud : MonoBehaviour
    {
        public GameEventsSO events;
        public Camera worldCamera;
        [Tooltip("Reserva: o HUD usa a fonte bitmap 5x7 propria (PixelFont), sem arquivo de fonte.")]
        public Font font;
        [Tooltip("Escala inteira (pixel perfeito, com borda) em vez de acompanhar o letterbox do PSXDisplay.")]
        public bool integerScale;
        [Tooltip("Mostra os pontos no canto superior direito (REV_UX c.1: opcional).")]
        public bool showScore = true;

        const int W = HudStyle.W, H = HudStyle.H;

        /// <summary>Obstaculos de corrida que pedem o Espaco e o verbo escrito nas 2 primeiras vezes (fix 2).</summary>
        public static readonly Dictionary<string, string> RunVerbs = new()
        {
            ["varal"] = "PULA!", ["platibanda"] = "PULA!", ["banco"] = "PULA!", ["cesto"] = "REBATE!", ["masc"] = "AMARRA!",
        };

        // ------------------------------------------------------------ estado
        PixelCanvas cv; RawImage screen; AspectRatioFitter fitter; RectTransform screenRt; bool lastInteger;
        GameEventsSO subscribed;
        SongConductor cond; StageContext stage; MenuState menu;
        double sb; float spb = 0.6f, now, dt; int lastHalf = int.MinValue; bool halfTick;
        StageContext.Mode mode = StageContext.Mode.Title;

        // placar e folego
        int score, mult, folego = 3, folegoMax = 3; string scoreStr = "0", multStr = "";
        float heroMirrorsUntil = -1;

        // fade e flash
        float fadeA, fadeTarget, fadeSpeed = 2, flashUntil = -1;

        // titulo e resultado
        string[] resultsLines; float resultsT0;

        // foco
        sealed class FPrompt { public int index; public double b; public float hold; public string act; public int state; public float tEnd; }
        readonly List<FPrompt> fprompts = new();
        bool focusOn, lastMissWasHold, havePromptPos; Vector2Int promptPos; int holdOk;
        string lastWord; float lastWordAt = -9;

        // corrida
        sealed class RunCue { public string kind, verb; public double hitSb, hitAt = double.NaN; public int side; public bool showVerb; }
        readonly List<RunCue> runCues = new();
        readonly Dictionary<string, int> verbShown = new();
        bool introDone; float introSteer;

        // briga
        sealed class FFlag { public double o; public string move, dir; public int state; }
        sealed class FCue { public int index; public double hitSb, judgedSb; public string act, dir, from, move; public bool judged, miss; }
        readonly List<FFlag> flags = new();
        double chamaSb = double.NaN; string fstage, phrase;
        string roundSec; int roundK, roundN; double entradaSb = double.NaN;   // roda atual (frase k de n), para o letreiro e as contas
        readonly List<double> preview = new();   // frase-foco: o ritmo que o Boi mostra na CHAMA
        string callMove, callFrom, callDir; double callSb = double.NaN;
        FCue fcue;
        readonly Dictionary<string, string> hintPhrase = new();   // dica -> frase em que apareceu (so na 1a frase)

        // falha / rebobinar
        double rwDsp0, rwDsp1, resumeSb = double.NaN; bool offerSkip, offerBrincante, failInFight, failPromptValid; Vector2Int failPos;
        readonly Dictionary<string, int> cpFails = new(); int brOffers;

        // fila de texto (uma camada nao-prompt por vez)
        enum MsgKind { Word = 0, Grito = 1, Card = 2, Caption = 3, Fail = 4, Judge = 5 }
        sealed class Msg { public MsgKind kind; public string l1, l2; public string[] lines; public Color32 col; public float t0, dur, deadline; }
        Msg cur; readonly List<Msg> queue = new();

        static readonly Color32 TituloA = HudStyle.Q("#F2A65A"), Estandarte = HudStyle.Q("#D7263D"), Vara = HudStyle.Q("#6B3E26");

        // ------------------------------------------------------------ ciclo de vida
        void Awake()
        {
            var canvas = GetComponent<Canvas>();
            if (!canvas) canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 50; canvas.pixelPerfect = false;
            cv = new PixelCanvas(W, H);
            var go = new GameObject("HUD_Tela", typeof(RectTransform));
            screenRt = go.GetComponent<RectTransform>(); screenRt.SetParent(transform, false);
            Stretch(screenRt);
            screen = go.AddComponent<RawImage>(); screen.texture = cv.Tex; screen.raycastTarget = false; screen.color = Color.white;
            fitter = go.AddComponent<AspectRatioFitter>(); fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent; fitter.aspectRatio = W / (float)H;
            lastInteger = !integerScale; ApplyScaleMode();
        }

        void OnEnable() => Subscribe(events);
        void OnDisable() => Subscribe(null);
        void OnDestroy() { if (cv != null && cv.Tex) Destroy(cv.Tex); }

        void Subscribe(GameEventsSO ev)
        {
            if (subscribed == ev) return;
            var e = subscribed;
            if (e)
            {
                e.ScoreChanged -= OnScore; e.Caption -= OnCaption; e.TitleCard -= OnTitle; e.Fade -= OnFade; e.CutFlash -= OnFlash;
                e.Pop -= OnPop; e.Results -= OnResults; e.FocusAnticipa -= OnFocusAnticipa; e.FocusEnter -= OnFocusEnter; e.FocusPrompt -= OnPrompt;
                e.FocusJudge -= OnFocusJudge; e.FocusExit -= OnFocusExit; e.Fight -= OnFight; e.FightJudge -= OnFightJudge;
                e.CpFail -= OnCpFail; e.CpRewind -= OnRewind; e.CpResume -= OnResume; e.RunObstacleWarn -= OnWarn; e.RunHit -= OnRunHit;
                e.Fever -= OnFever; e.ClipGrade -= OnGrade; e.CpSkip -= OnSkip;
            }
            subscribed = ev; e = ev;
            if (e)
            {
                e.ScoreChanged += OnScore; e.Caption += OnCaption; e.TitleCard += OnTitle; e.Fade += OnFade; e.CutFlash += OnFlash;
                e.Pop += OnPop; e.Reward += OnReward; e.Results += OnResults; e.FocusAnticipa += OnFocusAnticipa; e.FocusEnter += OnFocusEnter; e.FocusPrompt += OnPrompt;
                e.FocusJudge += OnFocusJudge; e.FocusExit += OnFocusExit; e.Fight += OnFight; e.FightJudge += OnFightJudge;
                e.CpFail += OnCpFail; e.CpRewind += OnRewind; e.CpResume += OnResume; e.RunObstacleWarn += OnWarn; e.RunHit += OnRunHit;
                e.Fever += OnFever; e.ClipGrade += OnGrade; e.CpSkip += OnSkip;
            }
        }

        static void Stretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; rt.pivot = new Vector2(0.5f, 0.5f); }

        void ApplyScaleMode()
        {
            if (!screenRt) return;
            if (integerScale)
            {
                fitter.enabled = false;
                float s = Mathf.Max(1, Mathf.Floor(Mathf.Min(Screen.width / (float)W, Screen.height / (float)H)));
                screenRt.anchorMin = screenRt.anchorMax = new Vector2(0.5f, 0.5f); screenRt.anchoredPosition = Vector2.zero;
                screenRt.sizeDelta = new Vector2(W * s, H * s);
            }
            else if (!fitter.enabled || lastInteger) { Stretch(screenRt); fitter.enabled = true; }
            lastInteger = integerScale;
        }

        // ------------------------------------------------------------ V4: FEVER, selo do clipe, deixa passar
        bool feverOn; float feverWarnAt = -9, feverOnAt = -9;
        string gradeTitle, gradeName; Color32 gradeCol; float gradeAt = -99;

        void OnFever(FeverEvent e)
        {
            if (e.kind == "on") { feverOn = true; feverOnAt = now; }
            else if (e.kind == "warn") feverWarnAt = now;
            else feverOn = false;
        }

        void OnGrade(GradeEvent e)
        {
            if (e.grade < 0) return;
            gradeTitle = HudStyle.Pt(string.IsNullOrEmpty(e.title) ? e.clipId.ToUpperInvariant() : e.title);
            var gr = FolguedoGrades.All[e.grade];
            gradeName = gr.name; gradeCol = HudStyle.Q(gr.hex); gradeAt = now;
        }

        void OnSkip(CheckpointEvent e) { offerSkip = false; if (e.carried) OnCaption("O POVO CARREGOU"); }

        void DrawFever()
        {
            if (!feverOn && now - feverWarnAt > 1.5f) return;
            bool warn = now - feverWarnAt < 1.5f && Mathf.FloorToInt((now - feverWarnAt) * 8) % 2 == 0;
            bool beat = feverOn && (sb % 1) < 0.15;
            if (warn) { cv.Text("MAIS 1 ERRO QUEBRA", W - HudStyle.Margem, 40, HudStyle.Ameaca, TextAlign.Right); return; }
            if (feverOn) cv.Text("BAQUE VIRADO X2", W - HudStyle.Margem, 29 - (beat ? 1 : 0), HudStyle.Ouro, TextAlign.Right);
        }

        // aviso no canto inferior direito no inicio do clipe seguinte (a carta nao tem mais selo)
        void DrawGradeNotice()
        {
            float t = now - gradeAt; if (t < 0 || t > 3.2f || gradeName == null) return;
            int x = W - HudStyle.Margem, y = H - 30;
            cv.Text(gradeTitle, x, y, HudStyle.Creme, TextAlign.Right);
            cv.Text(gradeName, x, y + 11, gradeCol, TextAlign.Right);
        }

        // ------------------------------------------------------------ eventos
        void OnScore(ScoreEvent e)
        {
            feverOn = e.fever;
            if (e.folego < folego) heroMirrorsUntil = now + 2 * spb;   // dano: os espelhos sobem na cabeca do Tonho por 2 batidas
            folego = e.folego; folegoMax = Mathf.Max(folegoMax, e.folego);
            if (e.score != score || scoreStr == null) { score = e.score; scoreStr = score.ToString("N0").Replace(',', '.'); }
            if (e.mult != mult) { mult = e.mult; multStr = mult > 1 ? "X" + mult : ""; }
        }

        void OnCaption(string s)
        {
            string t = HudStyle.Pt(s);
            if (t.Length == 0) return;
            if (t.StartsWith("PAROU POR") || t == "VOLTA A RODA!") return;          // a causa da falha ja diz (fix 6)
            if (t == lastWord && now - lastWordAt < 2f) return;                      // "ABRE ALAS!" duplicado (fix 8)
            Post(new Msg { kind = MsgKind.Caption, lines = t.Split('\n'), col = HudStyle.Creme, dur = 2 * spb }, 2 * spb);
        }

        void OnTitle(string s, float sec)
        {
            if (sec > 999) return;   // carta do titulo: a tela de titulo e desenhada aqui
            if (string.IsNullOrEmpty(s)) { if (cur != null && cur.kind == MsgKind.Card) cur = null; queue.RemoveAll(q => q.kind == MsgKind.Card); return; }
            Post(new Msg { kind = MsgKind.Card, lines = HudStyle.Pt(s).Split('\n'), col = HudStyle.Creme, dur = Mathf.Max(0.5f, sec) }, 1f);
        }

        void OnFade(float target, float sec) { fadeTarget = target; fadeSpeed = sec <= 0 ? 999 : Mathf.Abs(target - fadeA) / sec; }
        void OnFlash(float sec) => flashUntil = now + Mathf.Min(0.15f, sec <= 0 ? 0.1f : sec);
        void OnResults(string s) { resultsLines = HudStyle.Pt(s).Split('\n'); resultsT0 = now; }

        void OnPop(string text, Vector3 pos, Color col)
        {
            string t = HudStyle.Pt(text);
            if (t.Length == 0) return;
            if (IsJudge(t, out var jc)) { PostJudge(t, jc); return; }
            if ((t == lastWord || t + "!" == lastWord) && now - lastWordAt < 2f) return;
            if (mode == StageContext.Mode.Rewind || mode == StageContext.Mode.CountIn) return;
            Post(new Msg { kind = MsgKind.Grito, l1 = t, col = HudStyle.Ouro, dur = spb }, 0);
        }

        // ---------------- recompensa: dourado pequeno ao lado do tronco do Tonho, sem caixa, sobe ~10 px e some em 0,9 s.
        // Nunca na area do prompt: direita do tronco, senao esquerda, senao espera (ate 1,5 s, depois descarta)
        readonly List<(string t, float at)> rewardQ = new();
        string rewardTxt; float rewardT0; int rewardX, rewardY; TextAlign rewardAl;
        void OnReward(string text)
        {
            string t = HudStyle.Pt(text);
            if (t.Length == 0 || mode == StageContext.Mode.Rewind || mode == StageContext.Mode.CountIn) return;
            if (rewardQ.Count < 3) rewardQ.Add((t, now));
        }

        bool Blocked(int x0, int y0, int x1, int y1)
        {
            bool Hit(int cx, int cy, int r) => x1 >= cx - r && x0 <= cx + r && y1 >= cy - r && y0 <= cy + r;
            if ((focusOn || fprompts.Count > 0) && havePromptPos && Hit(promptPos.x, promptPos.y, 44)) return true;
            if (runCues.Count > 0 && Hero(out var head, out var feet))
                foreach (var c in runCues)
                {
                    if (sb < c.hitSb - 2.02 || sb > c.hitSb + 1.0) continue;
                    var p = Clamp(new Vector2Int(head.x + c.side * (HalfWidth(head, feet) + 30), head.y - 22), 36, 24, W - 36, 204);
                    if (Hit(p.x, p.y + 4, 33)) return true;
                }
            return x0 < 2 || x1 > W - 2;
        }

        void DrawReward()
        {
            if (rewardTxt != null && now - rewardT0 >= 0.9f) rewardTxt = null;
            if (rewardTxt == null && rewardQ.Count > 0)
            {
                if (now - rewardQ[0].at > 1.5f) { rewardQ.RemoveAt(0); return; }
                if (!Hero(out var head, out var feet)) return;
                int hw = HalfWidth(head, feet), ty = head.y + (feet.y - head.y) * 2 / 5 - 3, tw = PixelFont.TextW(rewardQ[0].t);
                int xr = head.x + hw + 4, xl = head.x - hw - 4;
                if (!Blocked(xr, ty - 12, xr + tw, ty + 7)) { rewardX = xr; rewardAl = TextAlign.Left; }
                else if (!Blocked(xl - tw, ty - 12, xl, ty + 7)) { rewardX = xl; rewardAl = TextAlign.Right; }
                else return;   // espera o prompt sair
                rewardY = ty; rewardTxt = rewardQ[0].t; rewardT0 = now; rewardQ.RemoveAt(0);
            }
            if (rewardTxt == null) return;
            float k = Mathf.Clamp01((now - rewardT0) / 0.9f);
            int rise = Mathf.RoundToInt(10 * (1 - (1 - k) * (1 - k)));
            cv.Text(rewardTxt, rewardX, rewardY - rise, HudStyle.Ouro, rewardAl);
        }

        static bool IsJudge(string t, out Color32 c)
        {
            c = HudStyle.Creme;
            if (t == "ESPELHO!") { c = HudStyle.Espelho; return true; }
            if (t == "BOM") return true;
            if (t == "RASPOU") { c = HudStyle.CremeS; return true; }
            if (t.StartsWith("XI")) { c = HudStyle.Falha; return true; }
            return false;
        }

        void PostJudge(string t, Color32 c)
        {
            if (mode == StageContext.Mode.Rewind || mode == StageContext.Mode.CountIn) return;
            Post(new Msg { kind = MsgKind.Judge, l1 = t, col = c, dur = spb }, 0);
        }

        void OnWarn(ObstacleWarnEvent e)
        {
            if (!e.press) return;   // varal alto etc.: desvia pela direcao, sem tecla
            if (e.kind == null || !RunVerbs.TryGetValue(e.kind, out var verb)) return;
            foreach (var c in runCues) if (c.kind == e.kind && Math.Abs(c.hitSb - e.hitSb) < 0.01) return;
            int n = verbShown.TryGetValue(e.kind, out var v) ? v : 0;
            verbShown[e.kind] = n + 1;
            runCues.Add(new RunCue { kind = e.kind, verb = verb, hitSb = e.hitSb, side = e.side, showVerb = n < 2 });
        }

        void OnRunHit(HitEvent e)
        {
            foreach (var c in runCues) if (c.kind == e.kind && Math.Abs(c.hitSb - e.sb) < 1.5 && double.IsNaN(c.hitAt)) c.hitAt = sb;
        }

        void OnFocusAnticipa(FocusEvent e) { fprompts.Clear(); havePromptPos = false; }
        void OnFocusEnter(FocusEvent e) { focusOn = true; }

        void OnPrompt(PromptEvent e)
        {
            foreach (var p in fprompts) if (p.index == e.index) { p.b = e.promptSb; p.hold = e.hold; p.act = e.act; return; }
            fprompts.Add(new FPrompt { index = e.index, b = e.promptSb, hold = e.hold, act = e.act });
            fprompts.Sort((a, b) => a.b.CompareTo(b.b));
        }

        void OnFocusJudge(JudgeEvent e)
        {
            foreach (var p in fprompts)
            {
                if (p.index != e.index) continue;
                if (e.j == Judgement.Miss) { lastMissWasHold = p.state == 1; p.state = 3; }
                else p.state = p.hold > 0 ? 1 : 2;
                p.tEnd = now;
            }
            IsJudge(JudgementText.Name(e.j), out var c);
            PostJudge(JudgementText.Name(e.j), c);
        }

        void OnFocusExit(FocusEvent e)
        {
            focusOn = false;
            if (!e.ok) return;
            fprompts.Clear();
            string w = HudStyle.Pt(string.IsNullOrEmpty(e.title) ? "BOA!" : e.title);
            lastWord = w; lastWordAt = now;
            Post(new Msg { kind = MsgKind.Word, l1 = w, col = HudStyle.Ouro, dur = 2 * spb }, spb);   // palavra gigante so no sucesso do foco
        }

        void OnFight(FightEvent e)
        {
            switch (e.kind)
            {
                case "stage":
                    fstage = e.stage;
                    if (e.stage == "entrada") { flags.Clear(); chamaSb = e.sb + 4; phrase = e.name; fcue = null; callSb = double.NaN; preview.Clear(); entradaSb = e.sb; }
                    if (!string.IsNullOrEmpty(e.from)) { roundSec = e.from; roundK = e.index; roundN = Mathf.Max(1, (int)e.hitSb); }
                    else if (e.stage == "chama") chamaSb = e.sb;
                    break;
                case "call":
                    while (flags.Count <= e.index) flags.Add(null);
                    flags[e.index] = new FFlag { o = double.IsNaN(chamaSb) ? e.index : e.sb - chamaSb, move = e.move, dir = e.dir, state = 1 };
                    callMove = e.move; callFrom = e.from; callDir = e.dir; callSb = e.sb;
                    break;
                case "preview": preview.Add(e.sb); break;
                case "telegraph":
                    fcue = new FCue { index = e.index, hitSb = e.hitSb, act = e.act, dir = e.dir, from = e.from, move = e.move };
                    if (e.index < flags.Count && flags[e.index] != null) flags[e.index].state = 2;
                    break;
            }
        }

        void OnFightJudge(JudgeEvent e)
        {
            if (e.index >= 0 && e.index < flags.Count && flags[e.index] != null) flags[e.index].state = e.j == Judgement.Miss ? 4 : 3;
            if (fcue != null && fcue.index == e.index) { fcue.judged = true; fcue.miss = e.j == Judgement.Miss; fcue.judgedSb = sb; }
            IsJudge(JudgementText.Name(e.j), out var c);
            PostJudge(JudgementText.Name(e.j), c);
        }

        void OnCpFail(CheckpointEvent e)
        {
            failInFight = stage != null && (stage.inFight || stage.mode == StageContext.Mode.Fight);
            bool foc = e.reason != null && e.reason.StartsWith("focus");
            string cause = foc ? (e.reason == "focus:soltou" ? "SOLTOU CEDO" : e.reason == "focus:tecla" ? "OUTRA TECLA" : e.reason == "focus:perdeu" ? "PERDEU O TEMPO" : lastMissWasHold ? "SOLTOU CEDO" : "PERDEU O TEMPO")
                         : e.reason == "folego" ? (failInFight ? "O BOI PEGOU" : "SEM FÔLEGO")
                         : "PERDEU O TEMPO";
            double back = e.sb - e.targetSb;
            string l2 = back >= 1 ? "VOLTA " + Mathf.RoundToInt((float)back) + " TEMPOS" : null;
            failPromptValid = foc && havePromptPos; failPos = promptPos;
            int n = (cpFails.TryGetValue(e.id ?? "", out var k) ? k : 0) + 1; cpFails[e.id ?? ""] = n;
            bool br = cond != null && cond.Latency.brincante;
            offerBrincante = !br && (n == 2 || n == 4) && brOffers < 2;   // oferta de 1 vez, explicada (fix 9)
            if (offerBrincante) brOffers++;
            if (cur != null && (cur.kind == MsgKind.Judge || cur.kind == MsgKind.Grito)) cur = null;   // o "XI..." do erro da lugar a causa
            Post(new Msg { kind = MsgKind.Fail, l1 = cause, l2 = l2, col = HudStyle.Falha, dur = 6f }, 0);
        }

        void OnRewind(CheckpointEvent e)
        {
            rwDsp0 = cond ? cond.DspNow : 0; rwDsp1 = e.dsp; offerSkip = e.offerSkip; resumeSb = double.NaN;
            fprompts.Clear(); focusOn = false; runCues.Clear(); flags.Clear(); fcue = null; callSb = double.NaN; chamaSb = double.NaN;
        }

        void OnResume(CheckpointEvent e) { resumeSb = e.sb; }

        // ------------------------------------------------------------ fila de texto
        void Post(Msg m, float maxWait)
        {
            if (cur != null && now - cur.t0 >= cur.dur) cur = null;
            if (cur != null && cur.kind == m.kind && cur.l1 == m.l1 && SameLines(cur.lines, m.lines)) { cur.t0 = now; return; }
            if (cur == null || m.kind >= cur.kind)
            {
                // o letreiro/carta interrompido volta depois, se ainda fizer sentido
                if (cur != null && (cur.kind == MsgKind.Card || cur.kind == MsgKind.Caption))
                {
                    float left = cur.dur - (now - cur.t0);
                    if (left > 0.3f) { cur.dur = left; cur.deadline = now + 1.5f; queue.Add(cur); }
                }
                m.t0 = now; cur = m;
            }
            else if (maxWait > 0) { m.deadline = now + maxWait; queue.Add(m); }
        }

        static bool SameLines(string[] a, string[] b)
        {
            if (a == null || b == null) return a == b;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        void PumpQueue()
        {
            if (cur != null && now - cur.t0 >= cur.dur) cur = null;
            if (cur != null && cur.kind == MsgKind.Fail && !double.IsNaN(resumeSb) && sb >= resumeSb + 1) cur = null;
            for (int i = queue.Count - 1; i >= 0; i--) if (now > queue[i].deadline) queue.RemoveAt(i);
            if (cur != null || queue.Count == 0 || !halfTick) return;   // entra so num tempo ou meio tempo
            int best = 0;
            for (int i = 1; i < queue.Count; i++) if (queue[i].kind > queue[best].kind) best = i;
            var m = queue[best]; queue.RemoveAt(best); m.t0 = now; cur = m;
        }

        // ------------------------------------------------------------ quadro a quadro
        void Update()
        {
            if (subscribed != events) Subscribe(events);
            cond ??= Services.Get<SongConductor>(); stage ??= Services.Get<StageContext>(); menu ??= Services.Get<MenuState>();
            if (!worldCamera) worldCamera = Camera.main;
            if (integerScale || lastInteger) ApplyScaleMode();
            dt = Time.unscaledDeltaTime; now = Time.unscaledTime;
            if (cond && cond.Playing) sb = cond.Sb;
            spb = cond && cond.Tempo != null ? Mathf.Clamp((float)cond.Tempo.SpbAt(sb), 0.2f, 2f) : 0.6f;
            int half = (int)Math.Floor(sb * 2);
            halfTick = half != lastHalf || !(cond && cond.Playing); lastHalf = half;
            mode = stage != null ? stage.mode : StageContext.Mode.Title;
            fadeA = Mathf.MoveTowards(fadeA, fadeTarget, fadeSpeed * dt);
            PumpQueue();

            cv.Clear();
            if (mode == StageContext.Mode.Title) { DrawTitle(); }
            else if (mode != StageContext.Mode.Results) DrawGame();
            if (fadeA > 0.01f) cv.Dither(0, 0, W, H, HudStyle.Tinta, fadeA);
            // flash de corte: agora no pos do PSXVfx (ARTE: 35%, 2 quadros, so o centro, respeita REDUZIR FLASHES)
            if (cur != null) DrawMsg(cur);
            if (mode == StageContext.Mode.Results) DrawResults();
            if (menu != null && menu.Paused) DrawPause();
            cv.Upload();
        }

        // ------------------------------------------------------------ projecao e ancoras
        bool Project(Vector3 w, out Vector2Int p)
        {
            p = default;
            if (!worldCamera) return false;
            var vp = worldCamera.WorldToViewportPoint(w);
            if (vp.z <= 0) return false;
            p = new Vector2Int(Mathf.RoundToInt(vp.x * W), Mathf.RoundToInt((1 - vp.y) * H));
            return true;
        }

        bool InFight => stage != null && (stage.inFight || mode == StageContext.Mode.Fight);

        bool Hero(out Vector2Int head, out Vector2Int feet)
        {
            head = feet = new Vector2Int(W / 2, H / 2);
            if (stage == null) return false;
            var p = InFight ? stage.tonPos : stage.playerPos;
            if (!Project(p + Vector3.up * 2.4f, out head) || !Project(p, out feet)) return false;
            return true;
        }

        bool Boi(out Vector2Int head)
        {
            head = new Vector2Int(W / 2, H / 3);
            return stage != null && Project(stage.boiPos + Vector3.up * 3.0f, out head);
        }

        static int HalfWidth(Vector2Int head, Vector2Int feet) => Mathf.Clamp((feet.y - head.y) / 4, 5, 30);

        bool BeatPulse() { double f = sb - Math.Floor(sb); return f < 0.15 && (((long)Math.Floor(sb)) & 1) == 0; }   // tempo 1 (compasso 2/4)

        static Vector2Int Clamp(Vector2Int p, int x0, int y0, int x1, int y1) => new(Mathf.Clamp(p.x, x0, x1), Mathf.Clamp(p.y, y0, y1));

        // ------------------------------------------------------------ jogo
        void DrawGame()
        {
            DrawFolego();
            if (showScore && GameOptions.ShowScore && score > 0)
            {
                cv.Text(scoreStr, W - HudStyle.Margem, 7, HudStyle.Creme, TextAlign.Right);
                if (multStr.Length > 0) cv.Text(multStr, W - HudStyle.Margem, 18, HudStyle.Ouro, TextAlign.Right);
            }
            DrawFever();
            DrawGradeNotice();
            bool rewinding = mode == StageContext.Mode.Rewind || mode == StageContext.Mode.CountIn;
            if (!rewinding)
            {
                if (InFight) { DrawFight(); DrawRound(); }
                if (stage != null && stage.finaleCue != null && !focusOn) DrawFinaleCue();
                if (focusOn || fprompts.Count > 0) DrawFocus();
                DrawRunCues();
                DrawIntroArrows();
                DrawReward();
            }
            else { rewardTxt = null; rewardQ.Clear(); }
            DrawRewind(rewinding);
        }

        // espelhos do chapeu: 8x9 opacos no canto; ao tomar dano sobem na cabeca do Tonho por 2 batidas
        void DrawFolego()
        {
            int max = Mathf.Max(3, folegoMax);
            for (int i = 0; i < max; i++) cv.Blit(UiIcons.Mirror(i < folego), HudStyle.Margem + i * 10, 6);
            if (folego == 1 && BeatPulse())
            {
                int x = HudStyle.Margem - 1, y = 5;
                cv.Rect(x, y, 10, 1, HudStyle.Ameaca); cv.Rect(x, y + 10, 10, 1, HudStyle.Ameaca);
                cv.Rect(x, y, 1, 11, HudStyle.Ameaca); cv.Rect(x + 9, y, 1, 11, HudStyle.Ameaca);
            }
            if (now < heroMirrorsUntil && Hero(out var head, out _))
            {
                int x0 = head.x - max * 10 / 2;
                for (int i = 0; i < max; i++) cv.Blit(UiIcons.Mirror(i < folego), x0 + i * 10, Mathf.Max(24, head.y - 16));
            }
        }

        // icone da acao: ESPACO (toque/segurar) ou setas
        void DrawActIcon(string act, int x, int y, bool pressed = false)
        {
            if (act == "L" || act == "R") cv.BlitC(UiIcons.ArrowKey(act[0], pressed), x, y);
            else if (act == "dir" || act == "dirAny") { cv.BlitC(UiIcons.ArrowKey('L', pressed), x - 8, y); cv.BlitC(UiIcons.ArrowKey('R', pressed), x + 8, y); }
            else cv.BlitC(UiIcons.Keycap(UiIcons.Espaco, pressed), x, y);
        }

        static Color32 ActColor(string act, bool hold) =>
            hold ? HudStyle.Segurar : act == "L" || act == "R" || act == "dir" || act == "dirAny" ? HudStyle.Direcao : HudStyle.Toque;

        // ---------------- foco: octogono r 81 -> 32 acima da cabeca do Tonho, contas, julgamento fora do icone (fix 5)
        Vector2Int FocusAnchor(int r)
        {
            if (!Hero(out var head, out _)) return new Vector2Int(W / 2, 90);
            int cx = head.x, cy = head.y - 40;
            if (cy < 40)
            {   // nao cabe em cima: vai para o lado com mais espaco, nunca por cima do corpo
                int side = head.x < W / 2 ? 1 : -1;
                cx = head.x + side * (r + 26); cy = Mathf.Max(40, head.y);
            }
            return Clamp(new Vector2Int(cx, cy), r + HudStyle.Margem, 40, W - r - HudStyle.Margem - 40, H - 60);
        }

        void DrawFocus()
        {
            const int rT = 32, rB = 81;
            FPrompt act = null, hold = null, prev = null;
            foreach (var p in fprompts)
            {
                if (p.state == 1 && sb < p.b + p.hold + 0.05) hold ??= p;
                if (p.state == 0 && act == null) act = p;
                if (act == null) prev = p;
            }
            var a = FocusAnchor(rT); promptPos = a; havePromptPos = true;
            int pulse = BeatPulse() ? 1 : 0;
            if (hold != null)
            {
                float k = Mathf.Clamp01((float)((sb - hold.b) / Math.Max(0.05, hold.hold)));
                cv.Oct(a.x, a.y, rT, HudStyle.Segurar, 3);
                cv.BlitC(UiIcons.Keycap(UiIcons.Espaco, true), a.x, a.y);
                UiIcons.HoldBar(cv, a.x, a.y + 10, k);
                if (k >= 0.98f && hold.tEnd >= 0) { holdOk++; hold.tEnd = -1; }
            }
            else if (act != null)
            {
                double prevEnd = prev != null ? prev.b + prev.hold : act.b - 1;
                float span = Mathf.Max(0.5f / spb, Mathf.Min(1f, (float)(act.b - prevEnd)));
                float k = Mathf.Clamp01((float)((act.b - sb) / span));
                var col = ActColor(act.act, act.hold > 0);
                cv.Oct(a.x, a.y, rT, HudStyle.Creme, 2);                              // alvo fixo
                cv.Oct(a.x, a.y, Mathf.Lerp(rT, rB, k), col, 3);                      // aro de aproximacao
                DrawActIcon(act.act, a.x, a.y - pulse);
                if (act.hold > 0)
                {
                    UiIcons.HoldBar(cv, a.x, a.y + 10, 0);
                    if (holdOk < 1) cv.Text("SEGURA", a.x, a.y + rT + 4, HudStyle.Creme, TextAlign.Center);
                }
                // contas: os proximos prompts da janela, r 6, sem tecla
                int n = 0;
                foreach (var p in fprompts)
                {
                    if (p == act || p.state != 0) continue;
                    cv.Oct(a.x + rT + 14 + n * 17, a.y, 6, ActColor(p.act, p.hold > 0), 2);
                    if (++n >= 4) break;
                }
            }
            // erro: o octogono cai 4 px e fica cinza 1 batida
            foreach (var p in fprompts) if (p.state == 3 && now - p.tEnd < spb) { cv.Oct(a.x, a.y + 4, rT, HudStyle.Apagado, 3); break; }
        }

        // ---------------- corrida: a tecla ESPACO 2 batidas antes, aro fechando no tempo, verbo nas 2 primeiras vezes (fix 2)
        void DrawRunCues()
        {
            if (runCues.Count == 0) return;
            bool hasHero = Hero(out var head, out var feet);
            int pulse = BeatPulse() ? 1 : 0;
            for (int i = runCues.Count - 1; i >= 0; i--)
            {
                var c = runCues[i];
                if (sb > c.hitSb + 1.0 || sb < c.hitSb - 6) { runCues.RemoveAt(i); continue; }
                if (sb < c.hitSb - 2.02 || !hasHero) continue;
                // TODO(gameplay): ancorar no ponto projetado do obstaculo quando o evento trouxer a posicao
                var p = Clamp(new Vector2Int(head.x + c.side * (HalfWidth(head, feet) + 30), head.y - 22), 36, 24, W - 36, 204);
                if (!double.IsNaN(c.hitAt))
                {
                    if (sb - c.hitAt < 1) { cv.Ring(p.x, p.y + 4, 12, HudStyle.Apagado, 2); cv.BlitC(UiIcons.Keycap(), p.x, p.y + 4); }
                    continue;
                }
                if (sb > c.hitSb + 0.25) continue;
                float k = Mathf.Clamp01((float)((c.hitSb - sb) / 2.0));
                cv.Ring(p.x, p.y, Mathf.Lerp(12, 31, k), HudStyle.Toque, 2);
                cv.BlitC(UiIcons.Keycap(), p.x, p.y - pulse);
                if (c.showVerb) cv.Text(c.verb, p.x, p.y + 11, HudStyle.Creme, TextAlign.Center);
            }
        }

        // ---------------- arranque do cortejo: teclas <- -> ao lado do Tonho por 4 batidas ou ate ele dirigir
        void DrawIntroArrows()
        {
            if (introDone || mode != StageContext.Mode.Run || sb < 16 || stage == null) return;
            if (sb >= 20) { introDone = true; return; }
            if (Mathf.Abs(stage.playerV) > 2f) { introSteer += dt; if (introSteer > 0.4f) { introDone = true; return; } }
            if (!Hero(out var head, out var feet)) return;
            int hw = HalfWidth(head, feet), y = (head.y + feet.y) / 2, pulse = BeatPulse() ? 1 : 0;
            cv.BlitC(UiIcons.ArrowKey('L'), head.x - hw - 15, y - pulse);
            cv.BlitC(UiIcons.ArrowKey('R'), head.x + hw + 15, y - pulse);
        }

        // ---------------- briga: varal da frase (chama/resposta), ataque no Boi, resposta no Tonho (fix 3 e 4)
        void DrawFight()
        {
            DrawVaral();
            bool hasT = Hero(out var tHead, out var tFeet);
            bool hasB = Boi(out var bHead);
            if (!hasT) return;
            int hw = HalfWidth(tHead, tFeet), pulse = BeatPulse() ? 1 : 0;

            // entrada e floreio: aro creme no chao sob o Tonho, pulsando a cada batida
            if (fstage == "entrada" || fstage == "floreia")
            {
                double f = sb - Math.Floor(sb);
                cv.Ring(tFeet.x, tFeet.y, f < 0.2 ? 13 : 11, HudStyle.Creme, 1, 0.45f);
                if (fstage == "entrada" && !double.IsNaN(entradaSb)) BeatPips(tFeet.x, Mathf.Min(H - 12, tFeet.y + 10), sb - entradaSb);   // ENTRADA: 4 contas no tempo (protoF)
                if (fstage == "floreia" && FirstPhrase("floreia"))
                {
                    var a = Clamp(new Vector2Int(tHead.x, tHead.y - 22), 36, 30, W - 36, 200);
                    cv.BlitC(UiIcons.Keycap(), a.x, a.y - pulse);
                    cv.Text("FLOREIA NO TEMPO", a.x, a.y + 11, HudStyle.Creme, TextAlign.Center);
                }
            }

            // frase-foco: na CHAMA o Boi mostra o ritmo do foco (contas acendendo sobre ele)
            if (fstage == "chama" && preview.Count > 0 && hasB)
            {
                var a = Clamp(new Vector2Int(bHead.x, bHead.y - 22), 40, 34, W - 40, 200);
                for (int i = 0; i < preview.Count; i++)
                {
                    double d = sb - preview[i]; bool lit = d > -0.05;
                    cv.Oct(a.x + Mathf.RoundToInt((i - (preview.Count - 1) / 2f) * 16), a.y, lit && d < 0.5 ? 7 : 5, lit ? HudStyle.Ouro : HudStyle.FormaOff, 2);
                }
                if (roundSec == "bossA" || FirstPhrase("preview")) cv.Text("GUARDA ESSE RITMO", a.x, a.y + 10, HudStyle.Creme, TextAlign.Center);
            }

            // CHAMA: mostra o ataque que vem (no Boi), nao a resposta
            if (hasB && !double.IsNaN(callSb) && sb >= callSb - 0.05 && sb <= callSb + 0.6)
                DrawAttack(callMove, callFrom, callDir, bHead, tHead);

            if (fcue == null) return;
            // segurar da rodada depois do acerto: a barra enche por 1 batida
            if (fcue.judged)
            {
                if (!fcue.miss && fcue.move == "rodada" && sb < fcue.judgedSb + 1)
                {
                    var a = Clamp(new Vector2Int(tHead.x, tHead.y - 30), 30, 36, W - 30, 200);
                    cv.Oct(a.x, a.y, 23, HudStyle.Segurar, 3);
                    cv.BlitC(UiIcons.Keycap(UiIcons.Espaco, true), a.x, a.y);
                    UiIcons.HoldBar(cv, a.x, a.y + 10, (float)(sb - fcue.judgedSb));
                }
                return;
            }
            if (sb < fcue.hitSb - 1.05 || sb > fcue.hitSb + 0.2) return;

            // RESPOSTA: octogono fechando sobre o Tonho
            const int rT = 23, rB = 54;
            var c = Clamp(new Vector2Int(tHead.x, tHead.y - 30), rT + 6, 36, W - rT - 6, 200);
            float k = Mathf.Clamp01((float)(fcue.hitSb - sb));
            bool hold = fcue.move == "rodada";
            cv.Oct(c.x, c.y, rT, HudStyle.Creme, 2);
            cv.Oct(c.x, c.y, Mathf.Lerp(rT, rB, k), ActColor(fcue.act, hold), 3);
            if (hasB && (fcue.move == "chifrada" || fcue.move == "investida")) DrawAttack(fcue.move, fcue.from, fcue.dir, bHead, tHead);

            if (fcue.move == "toada")
            {   // pauta sobre o Tonho com a tecla da altura ao lado (alta = ->, media = ESPACO, baixa = <-)
                char lv = fcue.dir == "R" ? 'h' : fcue.dir == "L" ? 'l' : 'm';
                cv.BlitC(UiIcons.Staff(lv, true), c.x, c.y - pulse);
                if (FirstPhrase("toada")) cv.Text("REPITA A MELODIA", c.x, c.y + rT + 4, HudStyle.Creme, TextAlign.Center);
            }
            else if (roundSec == "bossB" && (fcue.act == "dir" || fcue.act == "dirAny"))
            {   // Ciranda: qualquer seta troca de cordao (dentro/fora)
                DrawActIcon("dirAny", c.x, c.y - pulse);
                if (FirstPhrase("ciranda")) cv.Text("TROCA DE CORDÃO", c.x, c.y + rT + 4, HudStyle.Creme, TextAlign.Center);
            }
            else if (fcue.act == "dir")
            {   // a seta e para onde o Tonho vai: ao lado dele, 8 px fora da silhueta, do lado da saida
                int sg = fcue.dir == "L" ? -1 : 1, y = (tHead.y + tFeet.y) / 2;
                cv.BlitC(UiIcons.ArrowKey(sg < 0 ? 'L' : 'R'), tHead.x + sg * (hw + 8 + 7), y - pulse);
            }
            else if (fcue.act == "dirAny")
            {
                DrawActIcon("dirAny", c.x, c.y - pulse);
                if (FirstPhrase("investida")) cv.Text("QUALQUER SETA", c.x, c.y + rT + 4, HudStyle.Creme, TextAlign.Center);
            }
            else
            {
                DrawActIcon("golpe", c.x, c.y - pulse);
                if (hold) UiIcons.HoldBar(cv, c.x, c.y + 10, 0);
            }
        }

        // 4 contas de um compasso: a da batida atual cresce; as ja passadas ficam ouro
        void BeatPips(int cx, int y, double rel)
        {
            int bi = (int)Math.Floor(rel); double fr = rel - bi;
            for (int i = 0; i < 4; i++)
            {
                int x = cx + Mathf.RoundToInt((i - 1.5f) * 12), r = i == bi && fr < 0.25 ? 4 : 3;
                cv.Rect(x - r - 1, y - r - 1, 2 * r + 2, 2 * r + 2, HudStyle.Tinta);
                cv.Rect(x - r, y - r, 2 * r, 2 * r, i <= bi ? HudStyle.Ouro : HudStyle.FormaOff);
            }
        }

        // letreiro da roda (canto esquerdo, sob os espelhos): nome + uma conta por frase (feita / agora / falta)
        void DrawRound()
        {
            if (roundSec == null) return;
            string name = roundSec switch { "boi" => "O BOI CHAMA", "bossA" => "RODA A: EMBAIXADA", "bossB" => "RODA B: CIRANDA", "bossC" => "RODA C: CANTA", _ => null };
            if (name == null) return;
            int x = HudStyle.Margem, y = 20;
            cv.Text(name, x, y, HudStyle.Creme);
            for (int i = 0; i < roundN; i++)
            {
                int px = x + i * 9, py = y + 11; bool curP = i == roundK, done = i < roundK;
                cv.Rect(px, py, 6, 6, HudStyle.Tinta);
                cv.Rect(px + 1, py + 1, 4, 4, done ? HudStyle.Ouro : curP ? (BeatPulse() ? HudStyle.Brilho : HudStyle.Creme) : HudStyle.FormaOff);
            }
        }

        // final (Levanta): a tecla e o verbo de cada trecho, inteiros nos 2 primeiros ciclos e depois somem (protoF hud.js)
        void DrawFinaleCue()
        {
            float a = stage.finaleCueA; if (a <= 0.01f) return;
            bool full = a >= 0.5f; int pulse = BeatPulse() ? 1 : 0;
            switch (stage.finaleCue)
            {
                case "morre":
                    if (!full || !stage.finaleFlyOn || !Project(stage.finaleFly, out var fp)) return;
                    fp = Clamp(fp, 40, 30, W - 40, H - 44);
                    cv.BlitC(UiIcons.ArrowKey('L'), fp.x - 22, fp.y - pulse); cv.BlitC(UiIcons.ArrowKey('R'), fp.x + 22, fp.y - pulse);
                    cv.Text("LEVA O VAGALUME NA NOTA", fp.x, fp.y + 12, HudStyle.Creme, TextAlign.Center);
                    break;
                case "palmas":
                    {
                        if (!Hero(out var head, out var feet)) return;
                        double f = sb - Math.Floor(sb);
                        cv.Ring(feet.x, feet.y, 6 + (float)(1 - f) * 10, f < 0.15 ? HudStyle.Brilho : HudStyle.Toque, 1, 0.45f);   // aro fechando no tempo
                        BeatPips(feet.x, Mathf.Min(H - 10, feet.y + 12), sb - Math.Floor(sb / 4) * 4);
                        if (!full) return;
                        var k = Clamp(new Vector2Int(head.x, head.y - 14), 40, 30, W - 40, 200);
                        cv.BlitC(UiIcons.Keycap(UiIcons.Espaco, f < 0.15), k.x, k.y - pulse);
                        cv.Text("PALMA NO TEMPO!", k.x, k.y + 11, HudStyle.Creme, TextAlign.Center);
                        break;
                    }
                case "garupa":
                    {
                        if (!full || !Hero(out var head, out var feet)) return;
                        int y = Mathf.Clamp((head.y + feet.y) / 2, 30, H - 40), hw = HalfWidth(head, feet);
                        int xl = Mathf.Max(16, head.x - hw - 24), xr = Mathf.Min(W - 16, head.x + hw + 24);
                        cv.BlitC(UiIcons.ArrowKey('L'), xl, y - pulse); cv.Text("DENTRO", xl, y + 11, HudStyle.Creme, TextAlign.Center);
                        cv.BlitC(UiIcons.ArrowKey('R'), xr, y - pulse); cv.Text("FORA", xr, y + 11, HudStyle.Creme, TextAlign.Center);
                        cv.Text("PEGA AS FITAS QUE FALTARAM", W / 2, 40, HudStyle.Creme, TextAlign.Center);
                        break;
                    }
            }
        }

        // a dica aparece so na primeira frase em que o caso surge
        bool FirstPhrase(string key)
        {
            string ph = phrase ?? "";
            if (!hintPhrase.TryGetValue(key, out var first)) { hintPhrase[key] = ph; return true; }
            return first == ph;
        }

        // ataque do Boi: triangulo vermelho no ombro do lado do chifre, apontando para o Tonho; toada = pauta sobre o Boi
        void DrawAttack(string move, string from, string dir, Vector2Int bHead, Vector2Int tHead)
        {
            char toTon = tHead.x < bHead.x ? 'L' : 'R';
            var b = Clamp(bHead, 20, 20, W - 20, 200);
            if (move == "chifrada")
            {
                int side = from == "L" ? -1 : 1;
                cv.BlitC(UiIcons.Threat(toTon), b.x + side * 14, b.y + 6);
            }
            else if (move == "investida") cv.BlitC(UiIcons.Threat(toTon), b.x, b.y - 4);
            else if (move == "toada")
            {
                char lv = dir == "R" ? 'h' : dir == "L" ? 'l' : 'm';
                cv.BlitC(UiIcons.Staff(lv, false), b.x, Mathf.Max(30, b.y - 14));
            }
        }

        void DrawVaral()
        {
            // bandeirinhas em 2x (16x19 -> 32x38): em 1x elas sumiam a 480x270
            const int gap = 44, cx = W / 2, y = 19;
            int x0 = cx - (int)(1.5f * gap) - 24, x1 = cx + 2 * gap + 24;
            for (int x = x0; x <= x1; x++) { int yy = RopeY(x, x0, x1, y); cv.Px(x, yy, HudStyle.Tinta); cv.Px(x, yy - 1, HudStyle.Corda); }
            bool blink = sb * 2 - Math.Floor(sb * 2) < 0.5;
            for (int i = 0; i < flags.Count; i++)
            {
                var f = flags[i]; if (f == null) continue;
                int fx = cx + Mathf.RoundToInt((float)((f.o - 1.5) * gap)), fy = RopeY(fx, x0, x1, y);
                bool big = f.state == 2;
                int st = big && blink ? 1 : f.state;
                var spr = UiIcons.Flag(Shape(f.move), st, FlagIcon(f));
                float s = big ? 2.5f : 2f;
                cv.Blit(spr, fx - Mathf.RoundToInt(spr.w * s) / 2, fy - 1, s);
            }
        }

        static int RopeY(int x, int x0, int x1, int y) { float t = (x - x0) / (float)Mathf.Max(1, x1 - x0); return y + Mathf.RoundToInt(3 * 4 * t * (1 - t)); }

        static char Shape(string move) => move switch { "chifrada" => 'd', "oferta" => 'c', "rodada" => 'b', "investida" => 'a', _ => 'n' };

        static char FlagIcon(FFlag f) => f.move switch
        {
            "chifrada" => f.dir == "L" ? 'L' : 'R',
            "toada" => f.dir == "L" ? 'L' : f.dir == "R" ? 'R' : 'S',
            "oferta" => 'S',
            "rodada" => 'H',
            _ => '\0',
        };

        // ---------------- falha: causa, prompt que falhou em vermelho, rebobinar no centro, contagem UM / VAI! (fix 6)
        void DrawRewind(bool rewinding)
        {
            bool vai = !double.IsNaN(resumeSb) && sb >= resumeSb && sb < resumeSb + 1;
            if (rewinding)
            {
                int seed = (int)(now * 23);
                for (int i = 0; i < 5; i++) cv.RectHalf(0, (seed * 37 + i * 53) % H, W, 1, HudStyle.Creme);   // linhas de VHS 50/50
                if (failPromptValid) cv.Oct(failPos.x, failPos.y, 32, HudStyle.Ameaca, 2);
                cv.BlitC(UiIcons.Rewind(), W / 2, 98);
                double t = cond ? cond.DspNow : rwDsp1;
                float k = (float)((t - rwDsp0) / Math.Max(0.05, rwDsp1 - rwDsp0));
                if (k >= 0.5f) cv.Text("UM", W / 2, 114, HudStyle.Ouro, TextAlign.Center, 2);
            }
            else if (vai) cv.Text("VAI!", W / 2, 114, HudStyle.Ouro, TextAlign.Center, 2);

            bool br = cond != null && cond.Latency.brincante;
            if (offerBrincante && rewinding)
            {
                if (br) Panel("MODO BRINCANTE LIGADO", null, HudStyle.Ligado);
                else Panel("TÁ DIFÍCIL? APERTE B", "MODO BRINCANTE: JANELAS MAIORES", HudStyle.Ouro);
            }
            else if (offerSkip && !failInFight && (rewinding || (!double.IsNaN(resumeSb) && sb < resumeSb + 4)))
                SkipPanel();
        }

        void Panel(string l1, string l2, Color32 c1)
        {
            int w = 264, h = l2 == null ? 22 : 34, x = W / 2 - w / 2, y = 176;
            cv.Rect(x, y, w, h, HudStyle.PainelRoxo);
            cv.Rect(x, y, w, 1, HudStyle.Ouro); cv.Rect(x, y + h - 1, w, 1, HudStyle.Ouro);
            cv.Text(l1, W / 2, y + 8, c1, TextAlign.Center);
            if (l2 != null) cv.Text(l2, W / 2, y + 20, HudStyle.Creme, TextAlign.Center);
        }

        void SkipPanel()
        {
            Panel("O MESTRE DEIXA PASSAR?", null, HudStyle.Creme);
            var key = UiIcons.Keycap(UiIcons.Espaco, false);
            const string rest = "PULA ESTE TRECHO";
            int tw = key.w + 5 + PixelFont.TextW(rest), x = W / 2 - tw / 2, y = 176 + 22;
            cv.Rect(W / 2 - 132, y, 264, 16, HudStyle.PainelRoxo); cv.Rect(W / 2 - 132, y + 15, 264, 1, HudStyle.Ouro);
            cv.Blit(key, x, y);
            cv.Text(rest, x + key.w + 5, y + 4, HudStyle.Creme);
        }

        // ------------------------------------------------------------ textos (uma camada por vez)
        void DrawMsg(Msg m)
        {
            float age = now - m.t0, te = age / Mathf.Max(0.05f, 0.25f * spb);
            int dy = te < 1 ? Mathf.RoundToInt(3 * (1 - OutBack(te))) : 0;   // entrada outBack curta, saida seca
            switch (m.kind)
            {
                case MsgKind.Judge:
                case MsgKind.Grito:
                    cv.Text(m.l1, HudStyle.JulgX, HudStyle.JulgY + dy, m.col, TextAlign.Center);
                    break;
                case MsgKind.Fail:
                {
                    bool br = cond != null && cond.Latency.brincante && offerBrincante;
                    cv.Text(br ? "MODO BRINCANTE LIGADO" : m.l1, W / 2, HudStyle.LetreiroY - 2 + dy, br ? HudStyle.Ligado : m.col, TextAlign.Center, 2);
                    if (m.l2 != null) cv.Text(m.l2, W / 2, HudStyle.LetreiroY + 15, HudStyle.Creme, TextAlign.Center);
                    break;
                }
                case MsgKind.Caption:
                    for (int i = 0; i < m.lines.Length; i++) cv.Text(m.lines[i], W / 2, HudStyle.LetreiroY + 2 + i * 10 + dy, m.col, TextAlign.Center);
                    break;
                case MsgKind.Card: DrawCard(m, dy); break;
                case MsgKind.Word: DrawWord(m); break;
            }
        }

        static float OutBack(float t) { const float c1 = 1.70158f, c3 = c1 + 1; t -= 1; return 1 + c3 * t * t * t + c1 * t * t; }

        // carta de Reisado (creme sobre vinho, fita embaixo); na tela escura vira titulo x2 no centro
        void DrawCard(Msg m, int dy)
        {
            var lines = m.lines;
            if (fadeA > 0.5f)
            {
                int y0 = H / 2 - lines.Length * 10;
                for (int i = 0; i < lines.Length; i++) cv.Text(lines[i], W / 2, y0 + i * 20, i == 0 ? HudStyle.Ouro : HudStyle.Creme, TextAlign.Center, 2);
                return;
            }
            int w = 0; foreach (var l in lines) w = Mathf.Max(w, PixelFont.TextW(l));
            w += 16;
            int x = W / 2 - w / 2, y = HudStyle.LetreiroY - 2 + dy, h = 13 + (lines.Length - 1) * 10;
            cv.Rect(x - 2, y - 2, w + 4, h + 4, HudStyle.Creme);
            cv.Rect(x, y, w, h, HudStyle.Vinho);
            for (int i = 0; i + 3 <= w; i += 4) cv.Rect(x + i, y + h, 3, 2, HudStyle.Fita[(i / 4) % HudStyle.Fita.Length]);
            for (int i = 0; i < lines.Length; i++) cv.Text(lines[i], W / 2, y + 3 + i * 10, HudStyle.Creme, TextAlign.Center, 1, false);
        }

        // palavra gigante: so no sucesso do foco; dithering de 25% e o retangulo do Tonho recortado (fix 8)
        void DrawWord(Msg m)
        {
            int tw = Mathf.Max(1, PixelFont.TextW(m.l1)), sc = Mathf.Clamp((W - 48) / tw, 5, 8);
            var cut = new RectInt(-1, -1, 0, 0);
            if (Hero(out var head, out var feet)) { int hw = HalfWidth(head, feet) + 3; cut = new RectInt(head.x - hw, head.y - 6, hw * 2, feet.y - head.y + 10); }
            var t = new DitherTarget(cv, cut);
            PixelFont.Draw(t, m.l1, W / 2 - tw * sc / 2, 30, m.col, sc);
        }

        sealed class DitherTarget : IPixelTarget
        {
            readonly PixelCanvas cv; readonly RectInt cut;
            public DitherTarget(PixelCanvas cv, RectInt cut) { this.cv = cv; this.cut = cut; }
            public void Px(int x, int y, Color32 c)
            {
                if (((x | y) & 1) != 0) return;
                if (x >= cut.xMin && x < cut.xMax && y >= cut.yMin && y < cut.yMax) return;
                cv.Px(x, y, c);
            }
        }

        // ------------------------------------------------------------ titulo e resultado
        // titulo limpo (protoF R4 §15 + REV_UX 10): nome a esquerda, menu vertical navegavel com o marcador pulsando no tempo
        void DrawTitle()
        {
            bool pulse = ((int)(now / 0.6f) & 1) == 1;
            if (menu != null && menu.page == MenuState.Page.Calib) { DrawCalib(); return; }
            if (menu != null && menu.page == MenuState.Page.Opc) { DrawOptions(30, pulse, true); return; }   // protoF drawOptions(true, 30)
            var tc = pulse ? HudStyle.Ouro : TituloA;
            cv.Text("LEVANTA,", 17, 84, tc, TextAlign.Left, 2);
            cv.Text("BOI!", 17, 104, tc, TextAlign.Left, 2);
            if (menu != null && menu.page == MenuState.Page.Como) DrawComo();
            else if (menu != null && menu.Open)
            {   // protoF MENU_MAIN: x 26, y 120, 12 px por linha, cursor ouro que pulsa
                const int y0 = 132, step = 12;
                cv.Dither(14, y0 - 5, 110, menu.items.Length * step + 8, HudStyle.Tinta, 0.5f);   // fundo para ler sobre as fachadas claras
                DrawMenuList(18, y0, step, 0, pulse);
                cv.Text("↑ ↓ ESCOLHE · " + UiIcons.Espaco + " CONFIRMA", 17, 218, HudStyle.Cinza);
            }
            if (menu == null || menu.page != MenuState.Page.Como) cv.Text("AVISO: LUZES PISCANTES", W / 2, 256, HudStyle.Creme, TextAlign.Center);
        }

        static readonly Color32 OpcLigado = new(0x7D, 0xBE, 0x5A, 255), OpcDesligado = new(0x8A, 0x84, 0xA0, 255);

        // OPCOES (protoF hud.js drawOptions): painel roxo x 70 w 260 (centrado aqui: tela de 480), titulo em ouro,
        // linhas de 13 px, valor alinhado a direita (LIGADO verde, DESLIGADO cinza), dica da linha escolhida no pe
        void DrawOptions(int y, bool pulse, bool title)
        {
            var it = menu.items; const int w = 260; int x = W / 2 - w / 2, h = 30 + it.Length * 13 + 22;
            cv.Rect(x, y, w, h, HudStyle.Tinta); cv.Rect(x + 1, y + 1, w - 2, h - 2, HudStyle.PainelRoxo);
            cv.Text("OPÇÕES", W / 2, y + 8, HudStyle.Ouro, TextAlign.Center);
            int y0 = y + 26;
            for (int i = 0; i < it.Length; i++)
            {
                bool sel = menu.sel == i; int yy = y0 + i * 13;
                if (sel) cv.Text(">", x + 8 + (pulse ? 1 : 0), yy, HudStyle.Ouro);
                cv.Text(it[i].label, x + 18, yy, sel ? HudStyle.Ouro : HudStyle.Creme);
                if (it[i].value == null) continue;
                string v = it[i].value; var c = it[i].slider ? HudStyle.Creme : it[i].on ? OpcLigado : OpcDesligado;
                int vx = x + w - 10;
                if (it[i].slider && sel) { cv.Text("→", vx, yy, HudStyle.Ouro, TextAlign.Right); vx -= PixelFont.TextW("→") + 4; }
                cv.Text(v, vx, yy, c, TextAlign.Right);
                if (it[i].slider && sel) cv.Text("←", vx - PixelFont.TextW(v) - 4, yy, HudStyle.Ouro, TextAlign.Right);
            }
            var cur = menu.sel >= 0 && menu.sel < it.Length ? it[menu.sel] : default;
            string hint = cur.hint ?? (cur.key == "voltar" ? "ESC TAMBÉM VOLTA" : "");
            if (cur.key == "psx" && title) hint = "MUDA O VISUAL NA HORA";
            cv.Text(hint, W / 2, y + h - 14, HudStyle.Cinza, TextAlign.Center);
        }

        // CALIBRAR (protoF drawTitle, ramo calib): tela escurecida; passo 1 bolinhas dos toques; passo 2 quadrado piscando
        void DrawCalib()
        {
            var c = menu.calib;
            cv.Dither(0, 0, W, H, HudStyle.Tinta, 0.6f);
            const int pw = 300; int px = W / 2 - pw / 2;
            cv.Rect(px, 84, pw, 124, HudStyle.Tinta); cv.Rect(px + 1, 85, pw - 2, 122, HudStyle.PainelRoxo);   // a fachada clara do largo atravessava o xadrez
            cv.Text("CALIBRAR", W / 2, 96, HudStyle.Ouro, TextAlign.Center, 2);
            if (c.step == 1)
            {
                cv.Text("1. BATA O " + UiIcons.Espaco + " JUNTO COM O BUMBO", W / 2, 150, HudStyle.Creme, TextAlign.Center);
                for (int i = 0; i < 8; i++) cv.Rect(W / 2 - 32 + i * 8, 166, 5, 5, i < c.taps ? HudStyle.Ouro : HudStyle.FormaOff);
            }
            else
            {
                cv.Rect(W / 2 - 12, 124, 24, 24, c.blink ? (Color32)Color.white : HudStyle.FormaOff);
                cv.Text("2. ← → ATÉ O PISCAR CAIR NO BUMBO · " + UiIcons.Espaco + " CONFIRMA", W / 2, 160, HudStyle.Creme, TextAlign.Center);
                cv.Text("ENTRADA " + c.inputMs + " MS · OLHO " + c.olhoMs + " MS", W / 2, 172, HudStyle.Cinza, TextAlign.Center);
            }
            cv.Text("ESC SAI SEM MUDAR", W / 2, 190, HudStyle.Cinza, TextAlign.Center);
        }

        // COMO JOGAR (o painel do protoF): o botao unico, as setas, o rebobinar
        void DrawComo()
        {   // primeira vez (protoF newcomer pass): um verbo por linha, a tecla ao lado
            const int x = 10, y = 118, w = 312, h = 140;
            cv.Rect(x, y, w, h, HudStyle.Tinta); cv.Rect(x + 1, y + 1, w - 2, h - 2, HudStyle.PainelRoxo);
            cv.Text("COMO JOGAR", x + 8, y + 6, HudStyle.Ouro);
            cv.BlitC(UiIcons.Keycap(), x + 32, y + 27);
            cv.Text("NO TEMPO DA MÚSICA: PULA, AMARRA,", x + 62, y + 20, HudStyle.Creme);
            cv.Text("REBATE E RESPONDE O BOI", x + 62, y + 30, HudStyle.Creme);
            UiIcons.HoldBar(cv, x + 32, y + 46, (float)((now * 0.8) % 1));
            cv.Text("BARRA ROSA: SEGURE ATÉ ENCHER", x + 62, y + 44, HudStyle.Creme);
            cv.Blit(UiIcons.ArrowKey('L'), x + 14, y + 58); cv.Blit(UiIcons.ArrowKey('R'), x + 32, y + 58);
            cv.Text("CORRE PROS LADOS E PEGA FITAS", x + 62, y + 58, HudStyle.Creme);
            cv.Text("NA RODA: SAI DO LADO DO CHIFRE", x + 62, y + 68, HudStyle.Creme);
            cv.Text("ERROU? O JOGO VOLTA UM POUQUINHO.", x + 8, y + 86, HudStyle.Cinza);
            cv.Text("DIFÍCIL? OPÇÕES > MODO BRINCANTE", x + 8, y + 96, HudStyle.Cinza);
            cv.Text("SOM ATRASADO? CALIBRAR. ESC: PAUSA", x + 8, y + 106, HudStyle.Cinza);
            cv.Text(UiIcons.Espaco + " VOLTA", x + 8, y + 124, HudStyle.Ouro);
        }

        // lista do menu aberto: marcador ">" que pulsa, item escolhido em ouro, valor das opcoes a direita
        void DrawMenuList(int x, int y0, int step, int valueX, bool pulse)
        {
            var it = menu.items;
            for (int i = 0; i < it.Length; i++)
            {
                bool sel = menu.sel == i; int y = y0 + i * step;
                if (sel) cv.Text(">", x + (pulse ? 1 : 0), y, HudStyle.Ouro);
                cv.Text(it[i].label, x + 10, y, sel ? HudStyle.Ouro : HudStyle.Creme);
                if (it[i].value == null) continue;
                string v = it[i].slider && sel ? "← " + it[i].value + " →" : it[i].value;
                cv.Text(v, valueX, y, it[i].slider ? HudStyle.Creme : it[i].on ? HudStyle.Ligado : HudStyle.Cinza);
            }
        }

        // PAUSA (protoF hud.js drawPause): tela escurecida em xadrez, painel de 230, PAUSA x2 em ouro; OPCOES = o mesmo painel do titulo
        void DrawPause()
        {
            bool pulse = ((int)(now / 0.6f) & 1) == 1;
            cv.Dither(0, 0, W, H, HudStyle.Tinta, 0.5f);
            if (menu.page == MenuState.Page.Opc) { DrawOptions(40, pulse, false); return; }
            const int w = 230; int x = W / 2 - w / 2, y = 60, h = 40 + menu.items.Length * 16 + 8;
            cv.Rect(x, y, w, h, HudStyle.Tinta); cv.Rect(x + 1, y + 1, w - 2, h - 2, HudStyle.PainelRoxo);
            cv.Text("PAUSA", W / 2, y + 10, HudStyle.Ouro, TextAlign.Center, 2);
            DrawMenuList(x + 30, y + 42, 16, 0, pulse);
            cv.Text("↑ ↓ ESCOLHE · " + UiIcons.Espaco + " CONFIRMA · ESC VOLTA", W / 2, y + h + 8, HudStyle.Creme, TextAlign.Center);
        }

        // o Estandarte: painel interno escuro com texto creme (fix 15)
        void DrawResults()
        {
            if (resultsLines == null) return;
            float age = now - resultsT0;
            // estandarte de resultado a esquerda (~55% da tela): a direita fica a roda, com o Tonho e o Estandarte fincado
            const int ex = 12, ew = 252, ey = 14, ehMax = 236;
            int eh = Mathf.Min(ehMax, Mathf.RoundToInt(age * 460));
            cv.Rect(ex - 7, ey - 5, ew + 14, 5, Vara);
            cv.Rect(ex, ey, ew, eh, HudStyle.Vinho); cv.Rect(ex + 2, ey + 2, ew - 4, Mathf.Max(0, eh - 4), Estandarte);
            if (eh < ehMax) return;
            cv.Rect(ex + 10, ey + 10, ew - 20, ehMax - 20, HudStyle.PainelEstandarte);
            int cx = ex + ew / 2, xl = ex + 18, xr = ex + ew - 18;
            int y = ey + 18, blanks = 0; string key = null;
            for (int i = 0; i < resultsLines.Length; i++)
            {
                string l = resultsLines[i].Trim();
                if (l.Length == 0) { if (i > 0) blanks++; y += 5; continue; }
                if (i == 0) { cv.Text(l, cx, y, HudStyle.Ouro, TextAlign.Center, 2); y += 20; continue; }
                if (l.Contains(UiIcons.Espaco)) { key = l; continue; }
                int cut = l.LastIndexOf("  ", StringComparison.Ordinal);
                if (cut > 0)
                {   // "NOME  VALOR": nome a esquerda, valor a direita (os pontos e as notas dos clipes)
                    string a = l.Substring(0, cut).Trim(), b = l.Substring(cut).Trim();
                    bool grade = blanks >= 2;
                    cv.Text(a, xl, y, grade ? HudStyle.Creme : HudStyle.Creme);
                    cv.Text(b, xr, y, grade ? HudStyle.Ouro : HudStyle.Creme, TextAlign.Right);
                    y += grade ? 10 : 11; continue;
                }
                cv.Text(l, cx, y, HudStyle.Creme, TextAlign.Center); y += 11;
            }
            if (key != null) KeyLine(key, ey + ehMax + 6, cx);
        }

        // "APERTE ESPACO PARA JOGAR DE NOVO" -> [ESPACO] JOGAR DE NOVO
        void KeyLine(string l, int y, int cx = W / 2)
        {
            string rest = l.Replace("APERTE ", "").Replace(UiIcons.Espaco + " OU J ", "").Replace(UiIcons.Espaco + " ", "").Replace(UiIcons.Espaco, "").Trim();
            if (rest.StartsWith("PARA ")) rest = rest.Substring(5);
            var key = UiIcons.Keycap();
            int tw = key.w + 6 + PixelFont.TextW(rest), x = cx - tw / 2;
            cv.Blit(key, x, y - 3 - (BeatPulseTitle() ? 1 : 0));
            cv.Text(rest, x + key.w + 6, y, HudStyle.Creme);
        }

        bool BeatPulseTitle() => ((int)(now / 0.6f) & 1) == 1;
    }
}
