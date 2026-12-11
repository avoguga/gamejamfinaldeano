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

        /// <summary>Deixas de UI para o feel/audio ouvirem: "tique" (numero contando no resultado), "estrela" (estrela acende), "carimbo" (a nota bate).</summary>
        public static event Action<string> UiCue;
        static void Cue(string id) => UiCue?.Invoke(id);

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
        int scoreFrom, scoreShown = -1, lastChain; float scoreAt = -9, punchAt = -9, multPopAt = -9;   // placar rolando e pops (pedido do JUICE)
        float heroMirrorsUntil = -1;

        // fade e flash
        float fadeA, fadeTarget, fadeSpeed = 2, flashUntil = -1;

        // titulo e resultado
        string[] resultsLines; float resultsT0;

        // foco
        sealed class FPrompt { public int index; public double b, lead = 2; public float hold; public string act; public int state; public float tEnd; }
        readonly List<FPrompt> fprompts = new();
        bool focusOn, lastMissWasHold, havePromptPos; Vector2Int promptPos; int holdOk;
        string lastWord; float lastWordAt = -9;

        // corrida
        sealed class RunCue { public string kind, verb; public double hitSb, hitAt = double.NaN; public int side; public bool showVerb; public Vector3 pos; public bool hasPos; public double lead = 2, okAt = double.NaN; public string missTag; }
        readonly List<RunCue> runCues = new();
        readonly Dictionary<string, int> verbShown = new();
        bool introDone; float introSteer;

        // briga
        sealed class FFlag { public double o; public string move, dir; public int state; }
        sealed class FCue { public int index; public double hitSb, judgedSb, telSb; public string act, dir, from, move; public bool judged, miss; }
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
                e.CpFail -= OnCpFail; e.CpRewind -= OnRewind; e.CpResume -= OnResume; e.RunObstacleWarn -= OnWarn; e.LateHint -= OnLateHint; e.RunHit -= OnRunHit; e.RunJump -= OnRunOk; e.RunGolpe -= OnRunOk;
                e.Fever -= OnFever; e.ClipGrade -= OnGrade; e.CpSkip -= OnSkip;
            }
            subscribed = ev; e = ev;
            if (e)
            {
                e.ScoreChanged += OnScore; e.Caption += OnCaption; e.TitleCard += OnTitle; e.Fade += OnFade; e.CutFlash += OnFlash;
                e.Pop += OnPop; e.Reward += OnReward; e.Results += OnResults; e.FocusAnticipa += OnFocusAnticipa; e.FocusEnter += OnFocusEnter; e.FocusPrompt += OnPrompt;
                e.FocusJudge += OnFocusJudge; e.FocusExit += OnFocusExit; e.Fight += OnFight; e.FightJudge += OnFightJudge;
                e.CpFail += OnCpFail; e.CpRewind += OnRewind; e.CpResume += OnResume; e.RunObstacleWarn += OnWarn; e.LateHint += OnLateHint; e.RunHit += OnRunHit; e.RunJump += OnRunOk; e.RunGolpe += OnRunOk;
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
        string gradeTitle, gradeName; Color32 gradeCol; int gradeLvl; float gradeAt = -99;

        void OnFever(FeverEvent e)
        {
            if (e.kind == "on") { feverOn = true; feverOnAt = now; Callout("baque", new[] { "BAQUE VIRADO!", "PONTOS EM DOBRO · 1 ERRO QUEBRA" }, new Vector2Int(W - 60, 46)); }
            else if (e.kind == "warn") feverWarnAt = now;
            else feverOn = false;
        }

        void OnGrade(GradeEvent e)
        {
            if (e.grade < 0) return;
            gradeTitle = HudStyle.Pt(string.IsNullOrEmpty(e.title) ? e.clipId.ToUpperInvariant() : e.title);
            var gr = FolguedoGrades.All[e.grade];
            gradeName = gr.name; gradeCol = HudStyle.Q(gr.hex); gradeLvl = e.grade; gradeAt = now;
        }

        void OnSkip(CheckpointEvent e) { offerSkip = false; if (e.carried) OnCaption("O POVO CARREGOU"); }

        void DrawFever()
        {
            if (!feverOn && now - feverWarnAt > 1.5f) return;
            bool warn = now - feverWarnAt < 1.5f && Mathf.FloorToInt((now - feverWarnAt) * 8) % 2 == 0;
            bool beat = feverOn && (sb % 1) < 0.15;
            if (warn)
            {
                const string a = "MAIS 1 ERRO QUEBRA"; int aw = TW(a);
                UiKit.Plate(cv, W - HudStyle.Margem - aw - 4, 38, aw + 8, 17);
                T(a, W - HudStyle.Margem, 41, HudStyle.Ameaca, TextAlign.Right); return;
            }
            if (feverOn)
            {   // faixa de chita com o miolo de tinta: BAQUE VIRADO (o padrao rola no tempo; parado no movimento reduzido)
                const string f = "BAQUE VIRADO ×2"; int fw = TW(f) + 14, fx = W - HudStyle.Margem - fw, fy = 36 - (beat && !UiKit.ReduceMotion ? 1 : 0);
                UiKit.Chita(cv, fx, fy, fw, 20, UiKit.ReduceMotion ? 0 : (int)(sb * 4));
                cv.Rect(fx + 3, fy + 3, fw - 6, 14, HudStyle.Tinta);
                if (beat)
                {   // moldura talhada pulsando no tempo durante o BAQUE VIRADO
                    cv.Rect(fx - 2, fy - 2, fw + 4, 1, HudStyle.Ouro); cv.Rect(fx - 2, fy + 21, fw + 4, 1, HudStyle.Ouro);
                    cv.Rect(fx - 2, fy - 2, 1, 24, HudStyle.Ouro); cv.Rect(fx + fw + 1, fy - 2, 1, 24, HudStyle.Ouro);
                }
                T(f, fx + fw / 2, fy + 4, beat ? HudStyle.Brilho : HudStyle.Ouro, TextAlign.Center);
            }
        }

        // aviso no canto inferior direito no inicio do clipe seguinte (a carta nao tem mais selo)
        void DrawGradeNotice()
        {
            float t = now - gradeAt; if (t < 0 || t > 3.2f || gradeName == null) return;
            // plaquinha de papel no canto: o clipe que passou e a escada de 5 estrelas (forma, nao so cor)
            int nw = TW(gradeName), w = Mathf.Max(TW(gradeTitle), 5 * 14 + 6 + nw) + 18, h = 42;
            int slide = UiKit.ReduceMotion ? 0 : Mathf.RoundToInt(Mathf.Max(0, 1 - t / 0.15f) * 20);
            int x = W - HudStyle.Margem - w, y = H - HudStyle.Margem - h + slide;
            UiKit.Paper(cv, x, y, w, h, 31, false);
            TI(gradeTitle, x + 9, y + 7, HudStyle.Tinta);
            int lit = gradeLvl + 1;
            for (int k = 0; k < 5; k++)
            {
                bool on = k < lit && t > 0.2f + k * 0.08f;   // acendem uma a uma
                UiKit.Star(cv, x + 15 + k * 14, y + 29, 6, on ? UiKit.Ouro : UiKit.Papel, on ? HudStyle.Tinta : UiKit.PapelE, on);
            }
            TI(gradeName, x + 15 + 5 * 14, y + 24, HudStyle.Vinho);
        }

        // ------------------------------------------------------------ eventos
        void OnScore(ScoreEvent e)
        {
            feverOn = e.fever;
            if (e.folego < folego) { heroMirrorsUntil = now + 2 * spb; Callout("folego", new[] { "ESPELHOS = FÔLEGO", "ERROU 3, VOLTA UM POUCO" }, new Vector2Int(tagX + 20, tagY + 12)); }   // dano: os espelhos sobem na cabeca do Tonho por 2 batidas
            folego = e.folego; folegoMax = Mathf.Max(folegoMax, e.folego);
            if (e.score != score || scoreStr == null)
            {   // o placar rola ate o alvo em 0,25 s; pedaco grande (>= 250) da um soco de 1 px
                scoreFrom = scoreShown < 0 ? e.score : scoreShown; if (e.score - score >= 250) punchAt = now;
                score = e.score; scoreAt = now;
            }
            if (e.chain > 0 && e.chain % 8 == 0 && e.chain != lastChain) multPopAt = now;
            lastChain = e.chain;
            if (e.mult != mult) { mult = e.mult; multStr = mult > 1 ? "×" + mult : ""; }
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
            if (t.StartsWith("NO TEMPO") && now - notempoAt < 0.5f) return;   // ja aparece em cima do obstaculo
            if (IsJudge(t, out _)) return;   // julgamento: so o grande, embaixo (team-lead)
            if (rewardQ.Count < 3) rewardQ.Add((t, now));
        }

        bool Blocked(int x0, int y0, int x1, int y1)
        {
            bool Hit(int cx, int cy, int r) => x1 >= cx - r && x0 <= cx + r && y1 >= cy - r && y0 <= cy + r;
            if ((focusOn || fprompts.Count > 0) && havePromptPos && Hit(promptPos.x, promptPos.y, CueR + 14)) return true;
            if (runCues.Count > 0 && Hero(out var head, out var feet))
                foreach (var c in runCues)
                {
                    if (sb < c.hitSb - 2.02 || sb > c.hitSb + 1.0) continue;
                    var p = RunCuePos(c, head, feet);
                    if (Hit(p.x, p.y, CueR + 12)) return true;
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
                int hw = HalfWidth(head, feet), ty = head.y + (feet.y - head.y) * 2 / 5 - 3, tw = TW(rewardQ[0].t);
                int xr = head.x + hw + 4, xl = head.x - hw - 4;
                if (!Blocked(xr, ty - 14, xr + tw, ty + 12)) { rewardX = xr; rewardAl = TextAlign.Left; }
                else if (!Blocked(xl - tw, ty - 14, xl, ty + 12)) { rewardX = xl; rewardAl = TextAlign.Right; }
                else return;   // espera o prompt sair
                rewardY = ty; rewardTxt = rewardQ[0].t; rewardT0 = now; rewardQ.RemoveAt(0);
            }
            if (rewardTxt == null) return;
            float k = Mathf.Clamp01((now - rewardT0) / 0.9f);
            int rise = Mathf.RoundToInt(10 * (1 - (1 - k) * (1 - k)));
            T(rewardTxt, rewardX, rewardY - rise, HudStyle.Ouro, rewardAl);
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
            Post(new Msg { kind = MsgKind.Judge, l1 = t, col = c, dur = Mathf.Min(0.4f, spb) }, 0);
        }

        void OnWarn(ObstacleWarnEvent e)
        {
            if (!e.press) return;   // varal alto etc.: desvia pela direcao, sem tecla
            if (e.kind == null || !RunVerbs.TryGetValue(e.kind, out var verb)) return;
            bool hp = e.pos.sqrMagnitude > 1e-4f;
            foreach (var c in runCues)
                if (c.kind == e.kind && Math.Abs(c.hitSb - e.hitSb) < 0.01) { if (hp) { c.pos = e.pos; c.hasPos = true; } return; }   // 2o aviso do cesto: a posicao final do chute
            int n = verbShown.TryGetValue(e.kind, out var v) ? v : 0;
            verbShown[e.kind] = n + 1;
            runCues.Add(new RunCue { kind = e.kind, verb = verb, hitSb = e.hitSb, side = e.side, showVerb = n < 2, pos = e.pos, hasPos = hp, lead = Math.Max(1.0, Math.Min(4.0, e.hitSb - e.sb)) });
        }

        void OnRunHit(HitEvent e)
        {
            foreach (var c in runCues) if (c.kind == e.kind && Math.Abs(c.hitSb - e.sb) < 1.5 && double.IsNaN(c.hitAt) && double.IsNaN(c.okAt)) { c.hitAt = sb; Cue("agora:erro"); }   // RunHit = o obstaculo pegou o Tonho
        }

        // pulo/golpe que passou o obstaculo: o aro estoura; NO TEMPO (janela BOM) ganha o "+" em cima do objeto (P3)
        void OnRunOk(ActionEvent e)
        {
            if (!e.ok)
            {   // obstaculo que fechou sem pulo e pegou o Tonho: cinza + CEDO / TARDE (o "tarde" chega num 2o evento)
                foreach (var c in runCues)
                    if (Math.Abs(c.hitSb - e.sb) < 0.01)
                    {
                        if (double.IsNaN(c.hitAt)) { c.hitAt = sb; Cue("agora:erro"); }
                        c.missTag = e.target == "cedo" ? "CEDO" : e.target == "tarde" ? "TARDE" : c.missTag;
                    }
                return;
            }
            if (e.target == "vazio") return;
            RunCue best = null; double bd = 1.0;
            foreach (var c in runCues) { double d = Math.Abs(c.hitSb - e.sb); if (d < bd && double.IsNaN(c.okAt) && double.IsNaN(c.hitAt)) { bd = d; best = c; } }
            if (best != null) { best.okAt = sb; Cue("agora:ok"); }
            if (e.target == "notempo") { notempoPos = e.pos; notempoAt = now; }
        }
        Vector3 notempoPos; float notempoAt = -9;

        void DrawNoTempo()
        {
            float a = now - notempoAt; if (a > 0.9f || !worldCamera) return;
            var vp = worldCamera.WorldToViewportPoint(notempoPos + Vector3.up * 1.6f); if (vp.z <= 0.5f) return;
            var p = Clamp(new Vector2Int(Mathf.RoundToInt(vp.x * W), Mathf.RoundToInt((1 - vp.y) * H)), 60, 56, W - 60, H - 60);
            int rise = UiKit.ReduceMotion ? 0 : Mathf.RoundToInt(12 * (1 - (1 - a / 0.9f) * (1 - a / 0.9f)));
            UiKit.Text(cv, BitmapFont.Cartaz18, "NO TEMPO!", p.x, p.y - rise, HudStyle.Ouro, TextAlign.Center, true, HudStyle.Vinho, 1);
            T("+150", p.x, p.y + 18 - rise, HudStyle.Creme, TextAlign.Center);
        }

        // CEDO (erro com err < 0) / TARDE (LateHint): etiqueta embaixo do aro do foco ou da roda, 0,8 s
        string errTag; float errAt = -9; Vector2Int errPos;
        void ErrTag(JudgeEvent e, bool late)
        {
            if (!late && !(e.j == Judgement.Miss && !double.IsNaN(e.err) && e.err < 0)) return;
            errTag = late ? "TARDE" : "CEDO"; errAt = now;
            errPos = e.source == "focus" && havePromptPos ? promptPos : Hero(out var h, out _) ? FocusAnchorHead(h) : new Vector2Int(W / 2, 140);
        }
        void OnLateHint(JudgeEvent e) => ErrTag(e, true);
        void DrawErrTag()
        {
            if (errTag == null || now - errAt > 0.8f) return;
            T(errTag, errPos.x, errPos.y + CueR + 10, HudStyle.Falha, TextAlign.Center);
        }

        void OnFocusAnticipa(FocusEvent e) { fprompts.Clear(); havePromptPos = false; }
        void OnFocusEnter(FocusEvent e) { focusOn = true; }

        void OnPrompt(PromptEvent e)
        {
            double lead = Math.Max(1.0, Math.Min(4.0, e.promptSb - e.sb));   // CueLead do gameplay (2 NORMAL, 3 FACIL)
            foreach (var p in fprompts) if (p.index == e.index) { p.b = e.promptSb; p.hold = e.hold; p.act = e.act; p.lead = lead; return; }
            fprompts.Add(new FPrompt { index = e.index, b = e.promptSb, hold = e.hold, act = e.act, lead = lead });
            fprompts.Sort((a, b) => a.b.CompareTo(b.b));
        }

        void OnFocusJudge(JudgeEvent e)
        {
            ErrTag(e, false);
            foreach (var p in fprompts)
            {
                if (p.index != e.index) continue;
                if (e.j == Judgement.Miss) { lastMissWasHold = p.state == 1; p.state = 3; Cue("agora:erro"); }
                else { p.state = p.hold > 0 ? 1 : 2; Cue("agora:ok"); }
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
                    fcue = new FCue { index = e.index, hitSb = e.hitSb, act = e.act, dir = e.dir, from = e.from, move = e.move, telSb = e.sb };
                    if (e.index < flags.Count && flags[e.index] != null) flags[e.index].state = 2;
                    break;
            }
        }

        void OnFightJudge(JudgeEvent e)
        {
            ErrTag(e, false);
            if (e.index >= 0 && e.index < flags.Count && flags[e.index] != null) flags[e.index].state = e.j == Judgement.Miss ? 4 : 3;
            if (fcue != null && fcue.index == e.index) { fcue.judged = true; fcue.miss = e.j == Judgement.Miss; fcue.judgedSb = sb; Cue(fcue.miss ? "agora:erro" : "agora:ok"); }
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
            return stage != null && Project(stage.boiPos + Vector3.up * (3.0f * Sizes.Boi), out head);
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
                float ks = UiKit.ReduceMotion ? 1 : Mathf.Clamp01((now - scoreAt) / 0.25f);
                int shown = Mathf.RoundToInt(Mathf.Lerp(scoreFrom, score, 1 - (1 - ks) * (1 - ks)));
                if (shown != scoreShown || scoreStr == null) { scoreShown = shown; scoreStr = shown.ToString("N0").Replace(',', '.'); }
                bool punch = now - punchAt < 0.05f && !UiKit.ReduceMotion;
                UiKit.Text(cv, BitmapFont.Num, scoreStr, W - HudStyle.Margem + (punch ? 1 : 0), 5 - (punch ? 1 : 0), punch || ks < 1 ? HudStyle.Brilho : HudStyle.Creme, TextAlign.Right);
                if (multStr.Length > 0)
                {   // marco da corrente (a cada 8): pop em 2 degraus a 12 qps
                    bool pop = now - multPopAt < 0.083f && !UiKit.ReduceMotion;
                    if (pop) UiKit.Text(cv, BitmapFont.Cartaz18, multStr, W - HudStyle.Margem, 19, HudStyle.Ouro, TextAlign.Right, true, HudStyle.Vinho, 1);
                    else T(multStr, W - HudStyle.Margem, 20, now - multPopAt < 0.15f ? HudStyle.Brilho : HudStyle.Ouro, TextAlign.Right);
                }
            }
            DrawFever();
            if (stage != null && stage.autoPlay) T("AUTOMÁTICO", W - HudStyle.Margem, feverOn ? 60 : 36, HudStyle.Ouro, TextAlign.Right);   // ASSISTIR (pedido do usuario)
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
                DrawNoTempo();
                DrawErrTag();
            }
            else { rewardTxt = null; rewardQ.Clear(); }
            DrawRewind(rewinding);
            if (!rewinding) DrawCallout();
        }

        // espelhos do chapeu: 8x9 opacos no canto; ao tomar dano sobem na cabeca do Tonho por 2 batidas
        int tagX = 5, tagY = 4, tagW, tagH;

        void DrawFolego()
        {   // plaquinha com legenda (playtest P2): espelhos + "FOLEGO"; na roda, "RODA B · FRASE 2/4"
            int max = Mathf.Max(3, folegoMax);
            string rn = InFight ? RoundLine() : null;
            int lx = 7 + max * 13 + 4;
            tagW = lx + TW("FÔLEGO") + 10; tagH = 24;
            if (rn != null) { tagW = Mathf.Max(tagW, TW(rn) + 18); tagH = 42; }
            UiKit.Paper(cv, tagX, tagY, tagW, tagH, 11, false);
            for (int i = 0; i < max; i++) cv.Blit(UiIcons.Mirror(i < folego), tagX + 7 + i * 13, tagY + 6);
            TI("FÔLEGO", tagX + lx, tagY + 6, folego == 1 ? HudStyle.Ameaca : HudStyle.Tinta);
            if (folego == 1 && (BeatPulse() || UiKit.ReduceMotion))
            {   // ultimo espelho: moldura vermelha no tempo
                int x = tagX + 5, y = tagY + 4;
                cv.Rect(x, y, 15, 1, HudStyle.Ameaca); cv.Rect(x, y + 14, 15, 1, HudStyle.Ameaca);
                cv.Rect(x, y, 1, 15, HudStyle.Ameaca); cv.Rect(x + 14, y, 1, 15, HudStyle.Ameaca);
            }
            if (now < heroMirrorsUntil && Hero(out var head, out _))
            {
                int x0 = head.x - max * 13 / 2;
                for (int i = 0; i < max; i++) cv.Blit(UiIcons.Mirror(i < folego), x0 + i * 13, Mathf.Max(48, head.y - 18));
            }
        }

        // icone da acao: ESPACO (toque/segurar) ou setas
        void DrawActIcon(string act, int x, int y, bool pressed = false)
        {
            if (act == "L" || act == "R") cv.BlitC(UiIcons.ArrowKey(act[0], pressed), x, y);
            else if (act == "dir" || act == "dirAny") { cv.BlitC(UiIcons.ArrowKey('L', pressed), x - 11, y); cv.BlitC(UiIcons.ArrowKey('R', pressed), x + 11, y); }
            else cv.BlitC(UiIcons.Keycap(UiIcons.Espaco, pressed), x, y);
        }

        static Color32 ActColor(string act, bool hold) =>
            hold ? HudStyle.Segurar : act == "L" || act == "R" || act == "dir" || act == "dirAny" ? HudStyle.Direcao : HudStyle.Toque;

        // ---------------- foco: octogono r 81 -> 32 acima da cabeca do Tonho, contas, julgamento fora do icone (fix 5)
        Vector2Int FocusAnchor(int r) => Hero(out var head, out _) ? FocusAnchorHead(head) : new Vector2Int(W / 2, 120);

        void DrawFocus()
        {   // CUE UNICO no Tonho: so o prompt da vez tem aro; os seguintes viram contas pequenas ao lado
            FPrompt act = null, hold = null, prev = null, res = null;
            foreach (var p in fprompts)
            {
                if (p.state == 1 && sb < p.b + p.hold + 0.05) hold ??= p;
                if (p.state == 0 && act == null) act = p;
                if (act == null) prev = p;
                if ((p.state == 2 || p.state == 3) && now - p.tEnd < 0.45f) res = p;
            }
            var a = FocusAnchor(CueR); promptPos = a; havePromptPos = true;
            if (hold != null)
            {   // segurando: o aro rosa fica no alvo e a barra enche embaixo
                float k = Mathf.Clamp01((float)((sb - hold.b) / Math.Max(0.05, hold.hold)));
                UiKit.InkRing(cv, a.x, a.y, CueR, 5, HudStyle.Segurar);
                CueKey("golpe", a.x, a.y, true);
                UiIcons.HoldBar(cv, a.x, a.y + CueR + 6, k);
                if (k >= 0.98f && hold.tEnd >= 0) { holdOk++; hold.tEnd = -1; }
                return;
            }
            if (res != null && (act == null || act.b - sb > 1.0)) DrawCue(a, res.b, res.act, res.hold > 0, res.state == 2 ? 1 : 2, now - res.tEnd, null, true);
            if (act != null)
            {
                // aro do prompt da vez com o lead cheio; nas frases densas os proximos ja vem fechando junto (aneis concentricos)
                int shown = 0;
                foreach (var p in fprompts)
                {
                    if (p == act || p.state != 0 || shown >= 2) continue;
                    double tn = sb - p.b; if (tn < -p.lead) break;
                    float k = (float)(-tn / p.lead);
                    UiKit.InkRing(cv, a.x, a.y, CueR + Mathf.RoundToInt(CueR * 1.6f * k), 2, ActColor(p.act, p.hold > 0), 0.5f);
                    shown++;
                }
                DrawCue(a, act.b, act.act, act.hold > 0, 0, 0, act.hold > 0 && holdOk < 1 ? "SEGURA" : null, true, act.lead);
                if (act.hold > 0 && sb > act.b - act.lead) { UiIcons.HoldBar(cv, a.x, a.y + CueR + 6, 0); if (FirstPhrase("segurar")) Callout("segurar", new[] { "ROSA = SEGURAR", "APERTE E SEGURE ATÉ ENCHER" }, a); }
                int n = 0;
                foreach (var p in fprompts)
                {   // os proximos: contas pequenas na cor da acao, a direita do aro
                    if (p == act || p.state != 0) continue;
                    UiKit.InkRing(cv, a.x + CueR + 16 + n * 15, a.y, 4, 2, ActColor(p.act, p.hold > 0));
                    if (++n >= 4) break;
                }
            }
        }

        // ---------------- corrida: a tecla ESPACO 2 batidas antes, aro fechando no tempo, verbo nas 2 primeiras vezes (fix 2)
        Vector2Int RunCuePos(RunCue c, Vector2Int head, Vector2Int feet)
        {   // P3: o aro fica NO obstaculo (posicao do aviso); sem posicao, ao lado do Tonho como antes
            var fb = ClampCue(new Vector2Int(head.x + c.side * (HalfWidth(head, feet) + 36), head.y - 22));
            return c.hasPos ? CueAt(c.pos + Vector3.up * 1.2f, fb) : fb;
        }

        void DrawRunCues()
        {
            if (runCues.Count == 0) return;
            bool hasHero = Hero(out var head, out var feet);
            for (int i = runCues.Count - 1; i >= 0; i--)
            {
                var c = runCues[i];
                if (sb > c.hitSb + 1.5 || sb < c.hitSb - 8) { runCues.RemoveAt(i); continue; }
                if (sb < c.hitSb - c.lead - 0.02 || !hasHero) continue;
                var p = RunCuePos(c, head, feet);
                if (!double.IsNaN(c.okAt)) { DrawCue(p, c.hitSb, "golpe", false, 1, (float)((sb - c.okAt) * spb), null, false); continue; }
                if (!double.IsNaN(c.hitAt)) { DrawCue(p, c.hitSb, "golpe", false, 2, (float)((sb - c.hitAt) * spb), c.missTag, false); continue; }
                double win = WinBeats(false);
                if (sb > c.hitSb + win) continue;   // passou sem pulo: o RunHit (se pegou) desenha o erro
                DrawCue(p, c.hitSb, "golpe", false, 0, 0, c.showVerb ? c.verb : null, false, c.lead);
                Callout("cue", new[] { "PRIMEIRA VEZ", "APERTE QUANDO O ARO", "FECHAR NA TECLA" }, p);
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
            Callout("inicio", new[] { "← → CORRE PROS LADOS", "ESPAÇO: QUANDO O ARO FECHAR" }, new Vector2Int(head.x, head.y - 4));
            cv.BlitC(UiIcons.ArrowKey('L'), head.x - hw - 18, y - pulse);
            cv.BlitC(UiIcons.ArrowKey('R'), head.x + hw + 18, y - pulse);
        }

        // ---------------- briga: varal da frase (chama/resposta), ataque no Boi, resposta no Tonho (fix 3 e 4)
        void DrawFight()
        {
            DrawVaral();
            bool hasT = Hero(out var tHead, out var tFeet);
            bool hasB = Boi(out var bHead);
            if (!hasT) return;
            int hw = HalfWidth(tHead, tFeet), pulse = BeatPulse() ? 1 : 0;

            // floreio: um cue por batida no Tonho (1 batida de antecedencia); a ENTRADA nao tem mais as 4 contas sem legenda (P2)
            if (fstage == "floreia")
            {
                var a = FocusAnchorHead(tHead);
                DrawCue(a, Math.Ceiling(sb), "golpe", false, 0, 0, FirstPhrase("floreia") ? "FLOREIA NO TEMPO" : null, false, 1.0);
            }

            // frase-foco: na CHAMA o Boi mostra o ritmo do foco (espelhos acendendo sobre ele)
            if (fstage == "chama" && preview.Count > 0 && hasB)
            {
                var a = Clamp(new Vector2Int(bHead.x, bHead.y - 22), 40, 62, W - 40, 200);
                for (int i = 0; i < preview.Count; i++)
                {
                    double d = sb - preview[i]; bool lit = d > -0.05;
                    UiKit.Gem(cv, a.x + Mathf.RoundToInt((i - (preview.Count - 1) / 2f) * 16), a.y, lit && d < 0.5 ? 6 : 4, lit);
                }
                if (roundSec == "bossA" || FirstPhrase("preview")) T("GUARDA ESSE RITMO", a.x, a.y + 12, HudStyle.Creme, TextAlign.Center);
            }

            // CHAMA: mostra o ataque que vem (no Boi), nao a resposta
            if (hasB && !double.IsNaN(callSb) && sb >= callSb - 0.05 && sb <= callSb + 0.6)
                DrawAttack(callMove, callFrom, callDir, bHead, tHead);

            if (fcue == null) return;
            var c = FocusAnchorHead(tHead);
            bool hold = fcue.move == "rodada";
            if (fcue.judged)
            {
                if (!fcue.miss && hold && sb < fcue.judgedSb + 1)
                {   // segurar da rodada depois do acerto: o aro rosa fica e a barra enche por 1 batida
                    UiKit.InkRing(cv, c.x, c.y, CueR, 5, HudStyle.Segurar);
                    CueKey("golpe", c.x, c.y, true);
                    UiIcons.HoldBar(cv, c.x, c.y + CueR + 6, (float)(sb - fcue.judgedSb));
                }
                else DrawCue(c, fcue.hitSb, fcue.act, hold, fcue.miss ? 2 : 1, (float)((sb - fcue.judgedSb) * spb), null, false);
                return;
            }
            double lead = Math.Max(1.0, Math.Min(2.0, fcue.hitSb - fcue.telSb));
            if (sb < fcue.hitSb - lead - 0.02 || sb > fcue.hitSb + WinBeats(false) + 0.02) return;
            if (hasB && (fcue.move == "chifrada" || fcue.move == "investida")) DrawAttack(fcue.move, fcue.from, fcue.dir, bHead, tHead);

            string hint = null, act = fcue.act;
            if (fcue.move == "toada")
            {   // pauta sobre o aro; dentro, a tecla da altura (alta = ->, media = ESPACO, baixa = <-)
                char lv = fcue.dir == "R" ? 'h' : fcue.dir == "L" ? 'l' : 'm';
                cv.BlitC(UiIcons.Staff(lv, false), c.x, c.y - CueR - 16);
                act = lv == 'h' ? "R" : lv == 'l' ? "L" : "golpe";
                if (FirstPhrase("toada")) hint = "REPITA A MELODIA";
            }
            else if (roundSec == "bossB" && (fcue.act == "dir" || fcue.act == "dirAny")) { act = "dirAny"; if (FirstPhrase("ciranda")) hint = "TROCA DE CORDÃO"; }
            else if (fcue.act == "dir") act = fcue.dir == "L" ? "L" : "R";   // a seta e para onde o Tonho vai
            else if (fcue.act == "dirAny") { if (FirstPhrase("investida")) hint = "QUALQUER SETA"; }
            DrawCue(c, fcue.hitSb, act, hold, 0, 0, hint, false, lead);
        }

        /// <summary>Linha de cima livre para o cue: abaixo da plaquinha, do varal da FRASE DO BOI e da coluna do placar/BAQUE.</summary>
        int CueTop(int x)
        {
            int top = 44;
            if (x - CueR - 12 < tagX + tagW) top = Mathf.Max(top, tagY + tagH + 6);
            if (InFight && flags.Count > 0 && x + CueR + 12 > 140 && x - CueR - 12 < 340) top = Mathf.Max(top, 66);
            if (x + CueR + 12 > 330) top = Mathf.Max(top, feverOn || (stage != null && stage.autoPlay) ? (feverOn && stage != null && stage.autoPlay ? 78 : 62) : 38);
            return top;
        }

        Vector2Int ClampCue(Vector2Int p)
        {
            p.x = Mathf.Clamp(p.x, CueR + 12, W - CueR - 12);
            p.y = Mathf.Clamp(p.y, CueTop(p.x) + CueR + 8, H - CueR - 36);   // embaixo: a faixa do julgamento
            return p;
        }

        // acima da cabeca do Tonho; se nao couber (Tonho alto no quadro, P2 da roda), ao lado dele, do lado com mais espaco
        Vector2Int FocusAnchorHead(Vector2Int tHead)
        {
            var p = new Vector2Int(tHead.x, tHead.y - CueR - 12);
            if (p.y < CueTop(p.x) + CueR + 8)
            {
                int side = tHead.x < W / 2 ? 1 : -1;
                p = new Vector2Int(tHead.x + side * (CueR + 26), tHead.y + 14);
            }
            return ClampCue(p);
        }

        // letreiro da roda (canto esquerdo, sob os espelhos): nome + uma conta por frase (feita / agora / falta)
        string RoundName() => roundSec switch { "boi" => "O BOI CHAMA", "bossA" => "RODA A: EMBAIXADA", "bossB" => "RODA B: CIRANDA", "bossC" => "RODA C: CANTA", _ => null };

        string RoundLine()
        {
            string n = roundSec switch { "boi" => "O BOI CHAMA", "bossA" => "RODA A", "bossB" => "RODA B", "bossC" => "RODA C", _ => null };
            if (n == null) return null;
            return roundN > 1 ? n + " · FRASE " + Mathf.Clamp(roundK + 1, 1, roundN) + "/" + roundN : n;
        }

        void DrawRound()
        {   // a linha da roda fica na plaquinha (DrawFolego mede); texto no lugar dos quadradinhos sem legenda (P2)
            string line = roundSec == null ? null : RoundLine();
            if (line == null || tagH < 40) return;
            TI(line, tagX + 8, tagY + 24, HudStyle.Vinho);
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
                    cv.BlitC(UiIcons.ArrowKey('L'), fp.x - 26, fp.y - pulse); cv.BlitC(UiIcons.ArrowKey('R'), fp.x + 26, fp.y - pulse);
                    T("LEVA O VAGALUME NA NOTA", fp.x, fp.y + 15, HudStyle.Creme, TextAlign.Center);
                    break;
                case "palmas":
                    {
                        // o mesmo CUE UNICO, uma palma por batida (1 batida de antecedencia), no Tonho
                        if (!Hero(out var head, out _)) return;
                        DrawCue(FocusAnchorHead(head), Math.Ceiling(sb), "golpe", false, 0, 0, full ? "PALMA NO TEMPO!" : null, false, 1.0);
                        break;
                    }
                case "garupa":
                    {
                        if (!full || !Hero(out var head, out var feet)) return;
                        int y = Mathf.Clamp((head.y + feet.y) / 2, 30, H - 40), hw = HalfWidth(head, feet);
                        int xl = Mathf.Max(28, head.x - hw - 28), xr = Mathf.Min(W - 28, head.x + hw + 28);
                        cv.BlitC(UiIcons.ArrowKey('L'), xl, y - pulse); T("DENTRO", xl, y + 15, HudStyle.Creme, TextAlign.Center);
                        cv.BlitC(UiIcons.ArrowKey('R'), xr, y - pulse); T("FORA", xr, y + 15, HudStyle.Creme, TextAlign.Center);
                        T("PEGA AS FITAS QUE FALTARAM", W / 2, 44, HudStyle.Creme, TextAlign.Center);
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
            const int gap = 44, cx = W / 2, y = 22;
            T("FRASE DO BOI", cx, 3, HudStyle.Creme, TextAlign.Center);   // legenda (P2)
            if (flags.Count > 0) Callout("frase", new[] { "FRASE DO BOI", "VEJA A ORDEM E RESPONDA IGUAL" }, new Vector2Int(cx, 44));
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
                if (k >= 0.5f) UiKit.Text(cv, BitmapFont.Cartaz30, "UM", W / 2, 114, HudStyle.Ouro, TextAlign.Center, true, HudStyle.Vinho);
            }
            else if (vai) UiKit.Text(cv, BitmapFont.Cartaz30, "VAI!", W / 2, 114, HudStyle.Ouro, TextAlign.Center, true, HudStyle.Vinho);

            bool br = cond != null && cond.Latency.brincante;
            if (offerBrincante && rewinding)
            {
                if (br) Panel("MODO BRINCANTE LIGADO", null, HudStyle.Ligado);
                else Panel("TÁ DIFÍCIL? APERTE B", "MODO BRINCANTE: JANELAS MAIORES", HudStyle.Ouro);
            }
            else if (offerSkip && !failInFight && (rewinding || (!double.IsNaN(resumeSb) && sb < resumeSb + 4)))
                SkipPanel();
        }

        // folheto de aviso no terco de baixo: titulo em vinho (ou verde se LIGADO), linha 2 em tinta
        void Panel(string l1, string l2, Color32 c1, int extraH = 0)
        {
            int w = Mathf.Max(TW(l1), l2 != null ? TW(l2) : 0) + 36, h = (l2 == null ? 28 : 44) + extraH, x = W / 2 - w / 2, y = 170;
            UiKit.Paper(cv, x, y, w, h, 23, false);
            var tc = c1.r == HudStyle.Ligado.r && c1.g == HudStyle.Ligado.g ? VerdeTinta : HudStyle.Vinho;
            TI(l1, W / 2, y + 8, tc, TextAlign.Center);
            if (l2 != null) TI(l2, W / 2, y + 24, HudStyle.Tinta, TextAlign.Center);
        }

        void SkipPanel()
        {
            Panel("O MESTRE DEIXA PASSAR?", null, HudStyle.Creme, 26);
            var key = UiIcons.Keycap(UiIcons.Espaco, false);
            const string rest = "PULA ESTE TRECHO";
            int tw = key.w + 6 + TW(rest), x = W / 2 - tw / 2, y = 170 + 26;
            cv.Blit(key, x, y);
            TI(rest, x + key.w + 6, y + 4, HudStyle.Tinta);
        }

        // ------------------------------------------------------------ textos (uma camada por vez)
        void DrawMsg(Msg m)
        {
            float age = now - m.t0, te = age / Mathf.Max(0.05f, 0.25f * spb);
            int dy = te < 1 ? Mathf.RoundToInt(3 * (1 - OutBack(te))) : 0;   // entrada outBack curta, saida seca
            if (UiKit.ReduceMotion) dy = 0;
            switch (m.kind)
            {
                case MsgKind.Judge:
                {   // palavra de cartaz no centro-baixo fixo: estoura 1 tamanho acima nos primeiros 70 ms, some em ate 0,4 s
                    // ESPELHO entra grande e assenta em 2 quadros; BOM/RASPOU pequenos; XI cai 3 px e acinzenta
                    bool fail = m.l1.StartsWith("XI"), top = m.l1 == "ESPELHO!";
                    bool pop = top && age < 0.034f && !UiKit.ReduceMotion;
                    var f = pop ? BitmapFont.Cartaz30 : top ? BitmapFont.Cartaz24 : BitmapFont.Cartaz18;
                    int y = HudStyle.JulgY - 2 - f.CapH / 2 + (fail && !UiKit.ReduceMotion ? Mathf.Min(3, Mathf.FloorToInt(age * 30)) : 0);
                    var col = fail && age > 0.1f ? HudStyle.Cinza : m.col;
                    int w = UiKit.Text(cv, f, m.l1, HudStyle.JulgX, y, col, TextAlign.Center, true, fail ? (Color32?)null : HudStyle.Vinho);
                    if (m.l1 == "ESPELHO!" && age < 0.25f)
                    {   // faiscas de espelho saindo da palavra
                        int sp = UiKit.ReduceMotion ? 0 : Mathf.RoundToInt(age * 40);
                        UiKit.Gem(cv, HudStyle.JulgX - w / 2 - 8 - sp, y + 4, 3, true); UiKit.Gem(cv, HudStyle.JulgX + w / 2 + 8 + sp, y + 2, 3, true);
                        UiKit.Gem(cv, HudStyle.JulgX - w / 2 + 6 - sp / 2, y + f.CapH + 8, 2, true); UiKit.Gem(cv, HudStyle.JulgX + w / 2 - 6 + sp / 2, y + f.CapH + 9, 2, true);
                    }
                    break;
                }
                case MsgKind.Grito:
                    UiKit.Text(cv, BitmapFont.Cartaz18, m.l1, HudStyle.JulgX, HudStyle.JulgY - 9 + dy, m.col, TextAlign.Center, true, HudStyle.Vinho);
                    break;
                case MsgKind.Fail:
                {
                    bool br = cond != null && cond.Latency.brincante && offerBrincante;
                    string l1 = br ? "MODO BRINCANTE LIGADO" : m.l1;
                    UiKit.Text(cv, BitmapFont.Cartaz24, l1, W / 2, HudStyle.LetreiroY - 2 + dy, br ? HudStyle.Ligado : m.col, TextAlign.Center, true, HudStyle.Vinho);
                    if (m.l2 != null) T(m.l2, W / 2, HudStyle.LetreiroY + 24, HudStyle.Creme, TextAlign.Center);
                    break;
                }
                case MsgKind.Caption:
                    for (int i = 0; i < m.lines.Length; i++) T(m.lines[i], W / 2, HudStyle.LetreiroY + 2 + i * 15 + dy, m.col, TextAlign.Center);
                    break;
                case MsgKind.Card: DrawCard(m, dy); break;
                case MsgKind.Word: DrawWord(m); break;
            }
        }

        static float OutBack(float t) { const float c1 = 1.70158f, c3 = c1 + 1; t -= 1; return 1 + c3 * t * t * t + c1 * t * t; }

        // carta de Reisado (creme sobre vinho, fita embaixo); na tela escura vira titulo x2 no centro
        // carta de Reisado: folheto de papel com faixa de chita embaixo; na tela escura vira titulo de cartaz no centro
        void DrawCard(Msg m, int dy)
        {
            var lines = m.lines;
            if (fadeA > 0.5f)
            {
                var ft = BitmapFont.Cartaz24;
                int y0 = H / 2 - (ft.CapH + 14 + (lines.Length - 1) * 18) / 2;
                for (int i = 0; i < lines.Length; i++)
                {
                    if (i == 0) UiKit.Text(cv, ft, lines[0], W / 2, y0, HudStyle.Ouro, TextAlign.Center, true, HudStyle.Vinho);
                    else T(lines[i], W / 2, y0 + ft.CapH + 14 + (i - 1) * 18, HudStyle.Creme, TextAlign.Center);
                }
                return;
            }
            int w = 0; foreach (var l in lines) w = Mathf.Max(w, TW(l));
            w += 28;
            int x = W / 2 - w / 2, y = HudStyle.LetreiroY - 6 + dy, h = 22 + (lines.Length - 1) * 15 + 6;
            UiKit.Paper(cv, x, y, w, h, 17, false);
            UiKit.Chita(cv, x + 2, y + h - 6, w - 4, 4, 0, false);
            for (int i = 0; i < lines.Length; i++) TI(lines[i], W / 2, y + 6 + i * 15, i == 0 ? HudStyle.Vinho : HudStyle.Tinta, TextAlign.Center);
        }

        // palavra gigante: so no sucesso do foco; dithering de 25% e o retangulo do Tonho recortado (fix 8)
        void DrawWord(Msg m)
        {
            var f = BitmapFont.Cartaz46; if (f.Loaded && f.TextW(m.l1) > W - 32) f = BitmapFont.Cartaz30;
            var cut = new RectInt(-1, -1, 0, 0);
            if (Hero(out var head, out var feet)) { int hw = HalfWidth(head, feet) + 3; cut = new RectInt(head.x - hw, head.y - 6, hw * 2, feet.y - head.y + 10); }
            var t = new DitherTarget(cv, cut);
            if (f.Loaded) f.Draw(t, m.l1, W / 2 - f.TextW(m.l1) / 2, 34, m.col);
            else { int tw = Mathf.Max(1, PixelFont.TextW(m.l1)), sc = Mathf.Clamp((W - 48) / tw, 5, 8); PixelFont.Draw(t, m.l1, W / 2 - tw * sc / 2, 30, m.col, sc); }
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

        // ------------------------------------------------------------ titulo e resultado (kit "folheto de cordel", UI_REF.md)
        int menuSelPrev = -1; float menuSelAt; MenuState.Page menuPagePrev;

        float MenuSelAge()
        {   // idade da escolha atual (anima a fita entrando quando o item muda)
            if (menu.sel != menuSelPrev || menu.page != menuPagePrev) { menuSelPrev = menu.sel; menuPagePrev = menu.page; menuSelAt = now; }
            return now - menuSelAt;
        }

        // escurece o lado do letreiro em degrade de xadrez (o logo le sobre o ceu claro do largo)
        void TitleShade(int solidTo, int fadeTo, float k0)
        {
            for (int x = 0; x < fadeTo; x += 4)
            {
                float k = x < solidTo ? k0 : k0 * (1 - (x - solidTo) / (float)Mathf.Max(1, fadeTo - solidTo));
                cv.Dither(x, 0, 4, H, HudStyle.Tinta, k);
            }
        }

        void Logo(int x, int y)
        {   // tipo de madeira de cartaz: creme e ouro, contorno de tinta, sombra vermelha deslocada (registro de cartaz de festa)
            UiKit.Text(cv, BitmapFont.Cartaz30, "LEVANTA,", x, y, HudStyle.Creme, TextAlign.Left, true, UiKit.Verm, 3);
            UiKit.Text(cv, BitmapFont.Cartaz46, "BOI!", x + 10, y + 32, HudStyle.Ouro, TextAlign.Left, true, UiKit.Verm, 3);
        }

        float FlagPhase => UiKit.ReduceMotion ? 0f : (float)(sb * Math.PI) + now * 2f;

        // titulo (REV_UX 10 + UI_REF): logo de cartaz a esquerda, faixa de chita, menu num folheto, rodape com as teclas
        void DrawTitle()
        {
            if (menu != null && menu.page == MenuState.Page.Calib) { DrawCalib(); return; }
            UiKit.Bandeirinhas(cv, -4, W + 4, 1, FlagPhase, 16, 8);
            if (menu != null && menu.page == MenuState.Page.Opc) { cv.Dither(0, 0, W, H, HudStyle.Tinta, 0.5f); DrawOptions(28, true); return; }
            TitleShade(150, 250, 0.6f);
            Logo(14, 22);
            UiKit.Chita(cv, 14, 100, 168, 8, UiKit.ReduceMotion ? 0 : (int)(now * 6));
            if (menu != null && menu.page == MenuState.Page.Como) { DrawComo(); return; }
            if (menu != null && menu.Open)
            {
                int w = 0; foreach (var it in menu.items) w = Mathf.Max(w, TW(it.label));
                w += 48;
                DrawMenuPaper(14, 114, w, 19);
            }
            Footer(true);
        }

        // rodape: teclas de navegacao sobre placa escura e o aviso de luzes piscantes
        void Footer(bool aviso, string voltar = null)
        {
            UiKit.Plate(cv, 0, 240, W, 30);
            int x = 8, y = 244;
            cv.Blit(UiKit.Arrow('U'), x, y); cv.Blit(UiKit.Arrow('D'), x + 22, y); x += 49;
            x += T("ESCOLHE", x, y + 5, HudStyle.Creme) + 12;
            x += UiKit.KeyHint(cv, x, y, UiIcons.Espaco, "CONFIRMA") + 12;
            if (voltar != null) UiKit.KeyHint(cv, x, y, "ESC", voltar);
            if (aviso) T("AVISO: LUZES PISCANTES", W - 8, y + 5, HudStyle.Ouro, TextAlign.Right);
        }

        // lista num folheto: a escolhida ganha a fita vermelha (entra crescendo) e o espelho; as outras em tinta
        void DrawMenuPaper(int x, int y, int w, int step)
        {
            var it = menu.items; int h = 16 + it.Length * step;
            UiKit.Paper(cv, x, y, w, h, 7);
            float age = MenuSelAge();
            bool pulse = BeatPulseTitle() && !UiKit.ReduceMotion;
            for (int i = 0; i < it.Length; i++)
            {
                int yy = y + 10 + i * step, tx = x + 24;
                if (menu.sel == i)
                {
                    float k = UiKit.ReduceMotion ? 1 : Mathf.Clamp01(age / 0.08f);
                    int rw = Mathf.RoundToInt((w - 36) * (0.55f + 0.45f * k));
                    UiKit.Ribbon(cv, x + 14, yy - 3, rw, 17, UiKit.Verm, HudStyle.Vinho);
                    UiKit.Gem(cv, x + 10, yy + 5, 4, true);
                    UiKit.Text(cv, BitmapFont.Texto, it[i].label, tx + (pulse ? 1 : 0), yy, HudStyle.Creme, TextAlign.Left, false, HudStyle.Vinho, 1);
                }
                else TI(it[i].label, tx, yy, HudStyle.Tinta);
            }
        }

        static readonly Color32 OpcLigado = HudStyle.Q("#2F7F3A"), OpcDesligado = HudStyle.Q("#8A7A60");

        // OPCOES (protoF drawOptions): folheto central, titulo de cartaz, linha escolhida na fita, valor a direita
        // (LIGADO verde, DESLIGADO cinza-tinta), setas no ajuste do tempo, dica da linha escolhida no pe do folheto
        void DrawOptions(int y, bool title)
        {
            var it = menu.items; const int step = 17;
            var cur = menu.sel >= 0 && menu.sel < it.Length ? it[menu.sel] : default;
            string hint = cur.hint ?? (cur.key == "voltar" ? "ESC TAMBÉM VOLTA" : "");
            if (cur.key == "psx" && title) hint = "MUDA O VISUAL NA HORA";
            if (cur.key == "tremida") hint = cur.hint ?? "MENOS TREMIDA NA CÂMERA E NA TELA";
            int w = 300;
            foreach (var i in it) w = Mathf.Max(w, TW(i.label) + (i.value != null ? TW("← " + i.value + " →") : 0) + 70);
            w = Mathf.Max(w, TW(hint) + 36);
            int x = W / 2 - w / 2, h = 40 + it.Length * step + 26;
            UiKit.Paper(cv, x, y, w, h, 13);
            UiKit.Text(cv, BitmapFont.Cartaz18, "OPÇÕES", W / 2, y + 10, HudStyle.Vinho, TextAlign.Center, false);
            float age = MenuSelAge();
            int y0 = y + 34;
            for (int i = 0; i < it.Length; i++)
            {
                bool sel = menu.sel == i; int yy = y0 + i * step;
                if (sel)
                {
                    float k = UiKit.ReduceMotion ? 1 : Mathf.Clamp01(age / 0.08f);
                    UiKit.Ribbon(cv, x + 16, yy - 3, Mathf.RoundToInt((w - 32) * (0.6f + 0.4f * k)), 16, UiKit.Verm, HudStyle.Vinho);
                    UiKit.Gem(cv, x + 12, yy + 5, 3, true);
                }
                var lc = sel ? HudStyle.Creme : HudStyle.Tinta;
                TI(it[i].label, x + 22, yy, lc);
                if (it[i].value == null) continue;
                string v = it[i].slider && sel ? "← " + it[i].value + " →" : it[i].value;
                var vc = sel ? (it[i].slider || it[i].on ? HudStyle.Ouro : HudStyle.CremeS) : it[i].slider ? HudStyle.Tinta : it[i].on ? OpcLigado : OpcDesligado;
                TI(v, x + w - 14, yy, vc, TextAlign.Right);
            }
            cv.Rect(x + 12, y + h - 22, w - 24, 1, UiKit.PapelE);
            TI(hint, W / 2, y + h - 17, HudStyle.Vinho, TextAlign.Center);
        }

        // CALIBRAR (protoF): tela escurecida; passo 1 os 8 espelhos dos toques; passo 2 o quadrado piscando
        void DrawCalib()
        {
            var c = menu.calib;
            cv.Dither(0, 0, W, H, HudStyle.Tinta, 0.6f);
            const int pw = 360; int px = W / 2 - pw / 2, py = 62, ph = 150;
            UiKit.Paper(cv, px, py, pw, ph, 19);
            UiKit.Text(cv, BitmapFont.Cartaz24, "CALIBRAR", W / 2, py + 12, HudStyle.Vinho, TextAlign.Center, false);
            if (c.step == 1)
            {
                TI("1. BATA O " + UiIcons.Espaco + " JUNTO COM O BUMBO", W / 2, py + 50, HudStyle.Tinta, TextAlign.Center);
                for (int i = 0; i < 8; i++) UiKit.Gem(cv, W / 2 - 49 + i * 14, py + 82, 5, i < c.taps);
            }
            else
            {
                int bx = W / 2 - 13, by = py + 42;
                cv.Rect(bx - 1, by - 1, 28, 28, HudStyle.Tinta);
                cv.Rect(bx, by, 26, 26, c.blink ? (Color32)Color.white : HudStyle.FormaOff);
                TI("2. ← → ATÉ O PISCAR CAIR NO BUMBO", W / 2, py + 76, HudStyle.Tinta, TextAlign.Center);
                TI("ENTRADA " + c.inputMs + " MS · OLHO " + c.olhoMs + " MS", W / 2, py + 94, HudStyle.Vinho, TextAlign.Center);
            }
            cv.Rect(px + 12, py + ph - 30, pw - 24, 1, UiKit.PapelE);
            int hx = W / 2 - (UiKit.Key(UiIcons.Espaco).w + 5 + TW("CONFIRMA") + 14 + UiKit.Key("ESC").w + 5 + TW("SAI SEM MUDAR")) / 2;
            hx += KeyHintInk(hx, py + ph - 26, UiIcons.Espaco, "CONFIRMA") + 14;
            KeyHintInk(hx, py + ph - 26, "ESC", "SAI SEM MUDAR");
        }

        int KeyHintInk(int x, int y, string key, string text)
        {
            var k = UiKit.Key(key); cv.Blit(k, x, y);
            return k.w + 5 + TI(text, x + k.w + 5, y + 4, HudStyle.Tinta);
        }

        // COMO JOGAR (primeira vez): um verbo por linha, a tecla ao lado, num folheto largo
        void DrawComo()
        {
            const int x = 10, y = 112, w = 460, h = 150;
            UiKit.Paper(cv, x, y, w, h, 29);
            UiKit.Text(cv, BitmapFont.Cartaz18, "COMO JOGAR", x + 14, y + 10, HudStyle.Vinho, TextAlign.Left, false);
            int tx = x + 96;
            cv.BlitC(UiIcons.Keycap(), x + 50, y + 44);
            TI("NO TEMPO DA MÚSICA: PULA, AMARRA,", tx, y + 32, HudStyle.Tinta);
            TI("REBATE E RESPONDE O BOI", tx, y + 47, HudStyle.Tinta);
            UiIcons.HoldBar(cv, x + 50, y + 68, (float)((now * 0.8) % 1));
            TI("BARRA ROSA: SEGURE ATÉ ENCHER", tx, y + 65, HudStyle.Tinta);
            cv.BlitC(UiKit.Arrow('L'), x + 38, y + 92); cv.BlitC(UiKit.Arrow('R'), x + 62, y + 92);
            TI("CORRE PROS LADOS E PEGA FITAS", tx, y + 83, HudStyle.Tinta);
            TI("NA RODA: SAI DO LADO DO CHIFRE", tx, y + 98, HudStyle.Tinta);
            cv.Rect(x + 12, y + 116, w - 24, 1, UiKit.PapelE);
            TI("ERROU? O JOGO VOLTA UM POUQUINHO. DIFÍCIL? OPÇÕES > BRINCANTE", x + 14, y + 122, HudStyle.Vinho);
            TI("SOM ATRASADO? CALIBRAR.   ESC: PAUSA", x + 14, y + 136, HudStyle.Vinho);
            int kw = UiKit.Key(UiIcons.Espaco).w;
            cv.Blit(UiKit.Key(UiIcons.Espaco), x + w - kw - 66, y + h - 12 - 22 + 6);
            T("VOLTA", x + w - 14, y + h - 12 - 22 + 10, HudStyle.Creme, TextAlign.Right);
        }

        // PAUSA (protoF drawPause): tela escurecida em xadrez, folheto com PAUSA de cartaz; OPCOES = o mesmo folheto do titulo
        void DrawPause()
        {
            cv.Dither(0, 0, W, H, HudStyle.Tinta, 0.5f);
            if (menu.page == MenuState.Page.Opc) { DrawOptions(30, false); return; }
            int w = 0; foreach (var it in menu.items) w = Mathf.Max(w, TW(it.label));
            w = Mathf.Max(220, w + 60);
            int x = W / 2 - w / 2, y = 52;
            UiKit.Text(cv, BitmapFont.Cartaz30, "PAUSA", W / 2, y - 2, HudStyle.Ouro, TextAlign.Center, true, UiKit.Verm, 3);
            DrawMenuPaper(x, y + 38, w, 19);
            Footer(false, "VOLTA");
        }

        // ---------------- resultado: capa de folheto (vinho + chita), pontos, escada de estrelas por clipe e o carimbo da nota
        struct ResLine { public string a, b; public int lvl; }
        readonly List<ResLine> resStats = new(), resClips = new();
        string resTitle, resKey; bool resAuto, resFacil; int resOverall = -1; string[] resParsed;

        float resCueAge = -1;

        // os numeros do resultado contam de 0 ate o valor em 0,3 s (um tique por degrau)
        string CountUp(string b, float t, int line)
        {
            string digits = b.Replace(".", "");
            if (UiKit.ReduceMotion || !int.TryParse(digits, out var n) || n <= 0) return b;
            float k = Mathf.Clamp01(t / 0.3f);
            if (k >= 1) return b;
            int step = Mathf.FloorToInt(k * 6);
            if (tickLine != line || tickStep != step) { tickLine = line; tickStep = step; Cue("tique"); }
            int v = Mathf.RoundToInt(n * (1 - (1 - k) * (1 - k)));
            return v >= 1000 ? v.ToString("N0").Replace(',', '.') : v.ToString();
        }
        int tickLine = -1, tickStep = -1;

        static int GradeLevel(string g) { for (int i = 0; i < FolguedoGrades.All.Length; i++) if (FolguedoGrades.All[i].name == g) return i; return -1; }

        void ParseResults()
        {
            if (resParsed == resultsLines) return;
            resParsed = resultsLines; resCueAge = -1; tickLine = tickStep = -1; resStats.Clear(); resClips.Clear(); resTitle = null; resKey = null; resAuto = false; resFacil = false; resOverall = -1;
            int blanks = 0; int sum = 0, n = 0;
            foreach (var raw in resultsLines)
            {
                string l = raw.Trim();
                if (l.Length == 0) { if (resTitle != null) blanks++; continue; }
                if (resTitle == null && l == "AUTOMÁTICO") { resAuto = true; continue; }
                if (l == "MODO FÁCIL") { resFacil = true; continue; }
                if (resTitle == null) { resTitle = l; continue; }
                if (l.Contains(UiIcons.Espaco)) { resKey = l; continue; }
                int cut = l.LastIndexOf("  ", StringComparison.Ordinal);
                if (cut <= 0) { resStats.Add(new ResLine { a = l, b = "", lvl = -1 }); continue; }
                string a = l.Substring(0, cut).Trim(), b = l.Substring(cut).Trim();
                int lv = GradeLevel(b);
                if (blanks >= 2 || lv >= 0) { resClips.Add(new ResLine { a = a, b = b, lvl = lv }); if (lv >= 0) { sum += lv; n++; } }
                else
                {
                    if (int.TryParse(b, out var num) && num >= 1000) b = num.ToString("N0").Replace(',', '.');
                    resStats.Add(new ResLine { a = a == "MAIOR CORRENTE" ? "CORRENTE" : a == "REBOBINADAS" ? "REBOBINOU" : a, b = b, lvl = -1 });
                }
            }
            if (n > 0) resOverall = Mathf.Clamp(Mathf.RoundToInt(sum / (float)n), 0, FolguedoGrades.All.Length - 1);
        }

        void DrawResults()
        {
            if (resultsLines == null) return;
            ParseResults();
            float age = now - resultsT0; bool rm = UiKit.ReduceMotion;
            // a rua escurecida atras do folheto; a direita fica a roda com o Tonho e o Estandarte
            for (int x = 0; x < 330; x += 4) cv.Dither(x, 0, 4, H, HudStyle.Tinta, x < 280 ? 0.55f : 0.55f * (1 - (x - 280) / 50f));
            const int px = 6, pw = 274, ph = 236;
            int drop = rm ? 0 : Mathf.RoundToInt(Mathf.Pow(Mathf.Max(0, 1 - age / 0.2f), 2) * -260);
            int py = 6 + drop;
            UiKit.Paper(cv, px, py, pw, ph, 21);
            // capa: faixa de chita, miolo vinho com o titulo de cartaz, chita de novo
            UiKit.Chita(cv, px + 5, py + 5, pw - 10, 6, 0, false);
            cv.Rect(px + 5, py + 11, pw - 10, 24, HudStyle.Vinho);
            UiKit.Chita(cv, px + 5, py + 35, pw - 10, 4, 8, false);
            UiKit.Text(cv, BitmapFont.Cartaz18, resTitle ?? "", px + pw / 2, py + 16, HudStyle.Creme, TextAlign.Center, false, HudStyle.Tinta, 1);
            if (age < 0.2f && !rm) return;
            float T0 = rm ? 0 : 0.25f, dt = rm ? 0 : 0.07f;
            int line = 0;
            bool Show(int i) => age >= T0 + i * dt;
            // pontos e contas (a esquerda); o carimbo da nota fica a direita delas
            int ys = py + 46;
            for (int i = 0; i < resStats.Count; i++, line++)
            {
                if (!Show(line)) break;
                var r = resStats[i]; int yy = ys + i * 15;
                TI(r.a, px + 14, yy, HudStyle.Tinta);
                string v = CountUp(r.b, age - (T0 + line * dt), line);
                if (i == 0) UiKit.Text(cv, BitmapFont.Num, v, px + 132, yy, HudStyle.Vinho, TextAlign.Right, false);
                else TI(v, px + 132, yy, HudStyle.Tinta, TextAlign.Right);
            }
            int yl = ys + Mathf.Max(3, resStats.Count) * 15 + 4;
            cv.Rect(px + 12, yl, pw - 24, 1, HudStyle.Tinta);
            // clipes: nome, pontilhado e a escada de 5 estrelas (cheia ouro / vazia so contorno)
            int avail = py + ph - 10 - (yl + 5), step = resClips.Count > 0 ? Mathf.Clamp(avail / resClips.Count, 11, 14) : 14;
            for (int i = 0; i < resClips.Count; i++, line++)
            {
                if (!Show(line)) break;
                var r = resClips[i]; int yy = yl + 5 + i * step;
                int nw = TI(r.a, px + 14, yy, HudStyle.Tinta);
                int sx = px + pw - 14 - 5 * 12 + 6;
                for (int d = px + 18 + nw; d < sx - 9; d += 3) cv.Px(d, yy + 10, UiKit.PapelE);
                for (int k = 0; k < 5; k++)
                {
                    float ta = T0 + line * dt + 0.04f * (k + 1);
                    bool on = k <= r.lvl && age >= ta;
                    if (k <= r.lvl && age >= ta && resCueAge < ta) Cue("estrela");
                    UiKit.Star(cv, sx + k * 12, yy + 5, 5, on ? UiKit.Ouro : UiKit.Papel, on ? HudStyle.Tinta : UiKit.PapelE, on);
                }
            }
            // carimbo da nota da brincadeira (media das notas dos clipes): bate por ultimo, escala 2 -> 1 e treme 1 px
            float tStamp = T0 + line * dt + 0.35f;
            if (resOverall >= 0 && age >= tStamp)
            {
                float k = rm ? 1 : Mathf.Clamp01((age - tStamp) / 0.05f);   // 1,6x -> 1x em 3 quadros
                float sc = Mathf.Lerp(1.6f, 1f, k);
                if (resCueAge < tStamp + 0.05f && age >= tStamp + 0.05f) Cue("carimbo");
                int shake = !rm && age - tStamp > 0.05f && age - tStamp < 0.2f ? (((int)(now * 60)) & 1) : 0;
                UiKit.Stamp(cv, FolguedoGrades.All[resOverall].name, "NOTA DA RODA", px + 206 + shake, py + 70, UiKit.Verm, -8f, sc);
            }
            if (resAuto || resFacil) TI(resAuto && resFacil ? "AUTOMÁTICO · FÁCIL" : resAuto ? "AUTOMÁTICO" : "MODO FÁCIL", px + 206, py + 102, HudStyle.Vinho, TextAlign.Center);
            resCueAge = age;
            if (resKey != null && age >= tStamp)
            {   // [ESPACO] JOGAR DE NOVO
                string rest = resKey.Replace("APERTE ", "").Replace(UiIcons.Espaco + " OU J ", "").Replace(UiIcons.Espaco + " ", "").Replace(UiIcons.Espaco, "").Trim();
                if (rest.StartsWith("PARA ")) rest = rest.Substring(5);
                UiKit.Plate(cv, 0, 246, 300, 24);
                var key = UiIcons.Keycap(UiIcons.Espaco, BeatPulseTitle() && !rm);
                cv.Blit(key, 12, 247);
                T(rest, 12 + key.w + 6, 252, HudStyle.Creme);
            }
        }

        bool BeatPulseTitle() => ((int)(now / 0.6f) & 1) == 1;

        // ------------------------------------------------------------ CUE UNICO (playtest 1, P3-P6; REF_CUES.md)
        // Alvo parado (aro creme r 30) + aro de aproximacao que fecha em 1-2 batidas pelo RELOGIO DA MUSICA, centrado no alvo
        // (obstaculo na corrida, Tonho no foco/roda). AGORA = janela RASPOU: aro grosso trocando de cor a 12 qps (as 8 fitas sem o
        // creme: matizes de brilho parecido, area pequena, XAG 118), raios de bandeirinha, "JA!". Cauda ate o fim da janela
        // tardia. Acerto estoura em espelhos; erro fica cinza e cai. REDUZIR FLASHES: ouro fixo, sem raios.
        const int CueR = 30;
        static readonly Color32[] Fitas = { HudStyle.Q("#C21E3A"), HudStyle.Q("#F2B822"), HudStyle.Q("#138A4A"), HudStyle.Q("#2457D6"), HudStyle.Q("#E8409A"), HudStyle.Q("#FF7A1A"), HudStyle.Q("#6FA8FF") };
        readonly HashSet<long> cueSeen = new(), cueNow = new();

        double WinBeats(bool focus)
        {
            double w = (focus ? JudgeWindows.Focus : JudgeWindows.Default).raspou;
            if (GameOptions.Facil || (cond != null && cond.Latency.brincante)) w *= 2;   // FACIL = espelho do BRINCANTE: janelas x2
            return w / Math.Max(0.2, spb);
        }

        // a contagem presa na borda de cima do aro: plaquinha de tinta em cima da linha do alvo
        void CountBadge(Vector2Int c, string s, Color32 col)
        {
            var f = BitmapFont.Cartaz18; int w = UiKit.TextW(f, s) + 10, h = f.CapH + 6, y = c.y - CueR - h / 2 - 1;
            cv.Rect(c.x - w / 2 - 1, y - 1, w + 2, h + 2, HudStyle.Tinta);
            cv.Rect(c.x - w / 2, y, w, h, HudStyle.Vinho);
            UiKit.Text(cv, f, s, c.x, y + 3, col, TextAlign.Center, false);
        }

        static long CueKeyOf(double hitSb) => (long)Math.Round(hitSb * 1000);

        /// <summary>Projeta o alvo; atras da camera ou colado nela = ponto fixo (centro, terco de cima). Sempre dentro da tela.</summary>
        Vector2Int CueAt(Vector3 world, Vector2Int fallback)
        {
            Vector2Int p = fallback;
            if (worldCamera)
            {
                var vp = worldCamera.WorldToViewportPoint(world);
                if (vp.z > 2.5f) p = new Vector2Int(Mathf.RoundToInt(vp.x * W), Mathf.RoundToInt((1 - vp.y) * H));
            }
            return ClampCue(p);
        }

        void CueKey(string act, int x, int y, bool pressed, bool lit = false)
        {
            if (act == "L" || act == "R") cv.BlitC(UiIcons.ArrowKey(act[0], pressed), x, y);
            else if (act == "dir" || act == "dirAny") { cv.BlitC(UiIcons.ArrowKey('L', pressed), x - 11, y); cv.BlitC(UiIcons.ArrowKey('R', pressed), x + 11, y); }
            else cv.BlitC(UiKit.SmallKey(UiIcons.Espaco, pressed, lit), x, y);
        }

        /// <summary>
        /// Desenha o cue. res: 0 = vivo, 1 = acerto, 2 = erro (resAge = segundos desde o resultado). lead em batidas (1..2).
        /// </summary>
        void DrawCue(Vector2Int c, double hitSb, string act, bool hold, int res, float resAge, string verb, bool focusWin, double lead = 2.0)
        {
            bool rm = UiKit.ReduceMotion, rf = GameOptions.ReduceFlash;
            if (res == 1)
            {   // acerto: o aro estoura em espelhos, a tecla afunda
                if (resAge > 0.35f) return;
                float rr = CueR + (rm ? 0 : resAge * 70);
                for (int k = 0; k < 8; k++) { float an = (k + 0.5f) / 8f * Mathf.PI * 2; UiKit.Gem(cv, c.x + Mathf.RoundToInt(rr * Mathf.Cos(an)), c.y + Mathf.RoundToInt(rr * Mathf.Sin(an)), 3, true); }
                CueKey(act, c.x, c.y, true);
                return;
            }
            if (res == 2)
            {   // erro: cinza, cai 4 px, some em 1 batida
                if (resAge > spb) return;
                int dy = rm ? 0 : Mathf.Min(4, Mathf.RoundToInt(resAge * 40));
                UiKit.InkRing(cv, c.x, c.y + dy, CueR, 3, HudStyle.Apagado);
                CueKey(act, c.x, c.y + dy, false);
                if (verb != null) T(verb, c.x, c.y + dy + CueR + 8, HudStyle.Falha, TextAlign.Center);   // CEDO / TARDE
                return;
            }
            double t = sb - hitSb, win = WinBeats(focusWin);
            if (t < -lead || t > win) return;
            long key = CueKeyOf(hitSb);
            if (cueSeen.Add(key) && cueSeen.Count > 400) cueSeen.Clear();
            bool showCount = cueSeen.Count <= 8 || GameOptions.Facil;   // contagem so nas 2 primeiras frases, no FACIL e no BRINCANTE
            var col = ActColor(act, hold);
            if (t < -win)
            {   // aproximacao: fade-in no 1o terco, fecha linear em batidas, tique branco em cada batida que passa
                float k = (float)(-t / lead);
                int rMax = Mathf.Max(CueR + 14, Mathf.Min(Mathf.RoundToInt(CueR * 2.6f), c.y - CueTop(c.x) + 4));   // nao invade a plaquinha/varal/placar
                int r = CueR + Mathf.RoundToInt((rMax - CueR) * k);
                UiKit.InkRing(cv, c.x, c.y, CueR, 2, HudStyle.Creme);   // 2 px: sem "engatinhar" na escala nao inteira (ARTE)
                bool tick = sb - Math.Floor(sb) < 0.06;
                UiKit.InkRing(cv, c.x, c.y, r, 4, tick ? HudStyle.Brilho : col);
                CueKey(act, c.x, c.y, false);
                if (showCount) CountBadge(c, Math.Ceiling(-t).ToString("0"), HudStyle.Creme);
            }
            else
            {   // AGORA (e a cauda depois da batida): aro grosso no alvo trocando de cor a 12 qps, preso ao relogio da musica
                if (t >= 0 && cueNow.Add(key)) { Cue("agora"); if (cueNow.Count > 400) cueNow.Clear(); }
                float fade = t <= 0 ? 1f : 1f - (float)(t / win);
                int idx = (int)Math.Floor((t + win) * spb * 12);
                var cc = rf ? HudStyle.Ouro : Fitas[((idx % Fitas.Length) + Fitas.Length) % Fitas.Length];
                UiKit.InkRing(cv, c.x, c.y, CueR, 5, cc, Mathf.Max(0.35f, fade));
                if (!rf) UiKit.InkRing(cv, c.x, c.y, CueR + 8, 2, Fitas[((idx + 3) % Fitas.Length + Fitas.Length) % Fitas.Length], fade);
                if (!rf && !rm && fade > 0.3f)
                    for (int k = 0; k < 8; k++)
                    {   // raios de bandeirinha
                        float an = (k + 0.5f) / 8f * Mathf.PI * 2, r1 = CueR + 12, r2 = r1 + 10 * fade, w = 0.16f;
                        UiKit.Tri(cv, c.x + Mathf.RoundToInt(r1 * Mathf.Cos(an - w)), c.y + Mathf.RoundToInt(r1 * Mathf.Sin(an - w)),
                                      c.x + Mathf.RoundToInt(r1 * Mathf.Cos(an + w)), c.y + Mathf.RoundToInt(r1 * Mathf.Sin(an + w)),
                                      c.x + Mathf.RoundToInt(r2 * Mathf.Cos(an)), c.y + Mathf.RoundToInt(r2 * Mathf.Sin(an)), Fitas[(k + idx) % Fitas.Length], true);
                    }
                CueKey(act, c.x, c.y, false, true);
                if (showCount) CountBadge(c, "JÁ!", HudStyle.Ouro);
            }
            if (verb != null) T(verb, c.x, c.y + CueR + 8, HudStyle.Creme, TextAlign.Center);
        }

        // ------------------------------------------------------------ chamadas da primeira vez (P2): balao de papel com ponteira
        string callId; string[] callLines; Vector2Int callAnchor; float callAt = -99;
        readonly HashSet<string> callDone = new();
        const float CallDur = 3.2f;

        void Callout(string id, string[] lines, Vector2Int anchor)
        {
            if (callDone.Contains(id)) { if (callId == id) callAnchor = anchor; return; }
            if (callId != null && now - callAt < CallDur) return;   // uma por vez
            string k = "lb.ui.dica." + id;
            if (PlayerPrefs.GetInt(k, 0) == 1) { callDone.Add(id); return; }
            PlayerPrefs.SetInt(k, 1);
            callDone.Add(id); callId = id; callLines = lines; callAnchor = anchor; callAt = now;
        }

        void DrawCallout()
        {
            if (callId == null || now - callAt > CallDur || callLines == null) return;
            int w = 0; foreach (var l in callLines) w = Mathf.Max(w, TW(l));
            w += 18; int h = 10 + 15 * callLines.Length;
            // fica acima do alvo se couber, senao abaixo; nunca sobre a faixa do topo (plaquinha/placar) nem a do julgamento
            int x = Mathf.Clamp(callAnchor.x - w / 2, 6, W - w - 6);
            bool above = callAnchor.y - CueR - 30 - h > 48;
            int y = above ? callAnchor.y - CueR - 30 - h : Mathf.Min(H - 52 - h, callAnchor.y + CueR + 26);
            if (callAnchor.y < 40) y = 50;   // ancora no topo (plaquinha, varal): balao logo abaixo
            int px = Mathf.Clamp(callAnchor.x, x + 8, x + w - 8), tipY = callAnchor.y < 40 ? callAnchor.y + 10 : above ? y + h + 8 : y - 8;
            int by = tipY > y ? y + h - 1 : y;
            UiKit.Tri(cv, px - 5, by, px + 5, by, Mathf.Clamp(callAnchor.x, 4, W - 4), tipY, HudStyle.Creme, true);
            UiKit.Paper(cv, x, y, w, h, 5, false);
            for (int i = 0; i < callLines.Length; i++) TI(callLines[i], x + 9, y + 6 + i * 15, i == 0 ? HudStyle.Vinho : HudStyle.Tinta);
        }

        // ------------------------------------------------------------ kit de cordel (UI_REF.md)
        /// <summary>Texto creme/cor com contorno de tinta (sobre a cena).</summary>
        int T(string s, int x, int y, Color32 c, TextAlign al = TextAlign.Left) => UiKit.Text(cv, BitmapFont.Texto, s, x, y, c, al);
        /// <summary>Texto de tinta sobre o papel (sem contorno).</summary>
        int TI(string s, int x, int y, Color32 c, TextAlign al = TextAlign.Left) => UiKit.Text(cv, BitmapFont.Texto, s, x, y, c, al, false);
        static int TW(string s) => UiKit.TextW(BitmapFont.Texto, s);
        static readonly Color32 VerdeTinta = HudStyle.Q("#2F7F3A");
    }
}
