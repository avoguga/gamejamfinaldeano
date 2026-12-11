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

        // ---- SPEC_UI_GAME §4: uma cor, um significado
        static readonly Color32 cExc = HudStyle.Q("#FFD23F"), cExcS = HudStyle.Q("#FF3FA4"), cOti = HudStyle.Q("#5CD8FF"), cOtiS = HudStyle.Q("#1B4FBF"),
            cBom = HudStyle.Q("#7DFF5A"), cBomS = HudStyle.Q("#138A4A"), cErr = HudStyle.Q("#8A84A0"), cFever = HudStyle.Q("#FF3FA4"), cCue = HudStyle.Q("#4BF0C8"),
            cSel = HudStyle.Q("#D7263D"), cSelS = HudStyle.Q("#8E1B2C"), cNoite = HudStyle.Q("#1C1830"), cRoxo = HudStyle.Q("#2A1745"), cCreme = HudStyle.Creme, cTinta = HudStyle.Tinta, cBranco = HudStyle.Branco;

        /// <summary>Feedback em jogo com cara de JOGO (pedido do usuario): palavras curtas no lugar das regionais.</summary>
        static readonly Dictionary<string, string> GameWords = new()
        {
            ["ESPELHO!"] = "EXCELENTE!", ["BOM"] = "ÓTIMO!", ["RASPOU"] = "BOM", ["NO TEMPO!"] = "PERFEITO!", ["LINHA!"] = "COMBO!",
            ["BAQUE VIRADO!"] = "DANCE DANCE!", ["FLOREIO!"] = "ESTILO!", ["BALANÇO!"] = "BOA!", ["O POVO CARREGOU"] = "O POVO AJUDOU!",
        };
        static string GW(string t) => t != null && GameWords.TryGetValue(t, out var g) ? g : t != null && t.StartsWith("XI") ? "ERROU" : t;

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
        int scoreFrom, scoreShown = -1, lastChain, scoreBlockW, chain; float comboPopAt = -9, comboUpAt = -9, comboLostAt = -9; int comboLost; float scoreAt = -9;   // placar rolando e pops (pedido do JUICE)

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
        sealed class RunCue { public string kind, verb; public double hitSb, hitAt = double.NaN; public int side; public bool showVerb, tension; public Vector3 pos; public bool hasPos; public double lead = 2, okAt = double.NaN; public string missTag; }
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
                e.CpFail -= OnCpFail; e.CpRewind -= OnRewind; e.CpRewind -= OnRewindScore; e.CpResume -= OnResume; e.RunObstacleWarn -= OnWarn; e.LateHint -= OnLateHint; e.ScoreGain -= OnScoreGain; e.RunHit -= OnRunHit; e.RunJump -= OnRunOk; e.RunGolpe -= OnRunOk;
                e.Fever -= OnFever; e.ClipGrade -= OnGrade; e.CpSkip -= OnSkip;
            }
            subscribed = ev; e = ev;
            if (e)
            {
                e.ScoreChanged += OnScore; e.Caption += OnCaption; e.TitleCard += OnTitle; e.Fade += OnFade; e.CutFlash += OnFlash;
                e.Pop += OnPop; e.Reward += OnReward; e.Results += OnResults; e.FocusAnticipa += OnFocusAnticipa; e.FocusEnter += OnFocusEnter; e.FocusPrompt += OnPrompt;
                e.FocusJudge += OnFocusJudge; e.FocusExit += OnFocusExit; e.Fight += OnFight; e.FightJudge += OnFightJudge;
                e.CpFail += OnCpFail; e.CpRewind += OnRewind; e.CpRewind += OnRewindScore; e.CpResume += OnResume; e.RunObstacleWarn += OnWarn; e.LateHint += OnLateHint; e.ScoreGain += OnScoreGain; e.RunHit += OnRunHit; e.RunJump += OnRunOk; e.RunGolpe += OnRunOk;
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
        string gradeTitle, gradeName; int gradeLvl; float gradeAt = -99;

        void OnFever(FeverEvent e)
        {
            if (e.kind == "on") { feverOn = true; feverOnAt = now; Callout("baque", new[] { "BAQUE VIRADO!", "PONTOS EM DOBRO · 1 ERRO QUEBRA" }, new Vector2Int(W - 60, 46)); }
            else if (e.kind == "warn") feverWarnAt = now;
            else feverOn = false;
        }

        void OnGrade(GradeEvent e)
        {   // fim de secao: o rank por PONTOS (BRONZE / PRATA / OURO / MESTRE) carimbado embaixo do placar
            gradeTitle = HudStyle.Pt(string.IsNullOrEmpty(e.title) ? e.clipId.ToUpperInvariant() : e.title);
            gradeLvl = UiKit.RankIndex(e.rank); gradeName = gradeLvl >= 0 ? UiKit.Ranks[gradeLvl] : "SEM MEDALHA";
            gradePts = e.score; gradeAt = now;
        }
        int gradePts;

        void OnSkip(CheckpointEvent e) { offerSkip = false; if (e.carried) OnCaption("O POVO CARREGOU"); }

        static bool IsMilestone(int n) => n == 10 || n == 25 || n == 50 || n == 100 || (n > 100 && n % 50 == 0);

        // B (330..472, 8..58): placar T3 que soca e conta quando o +N chega; xN colado a esquerda (so se > 1);
        // barra de rank 120x6 com as 4 medalhas e "PROXIMO: OURO" (T6); medalha nova estoura e "PRATA!" (T2) sai de baixo
        int pendingPts; float landAt = -9; int countFrom, countTo; float barShown;
        void DrawZoneB()
        {
            int target = score - pendingPts;
            if (scoreStr == null || scoreShown < 0) { scoreShown = target; countTo = target; scoreStr = Fmt(target); }
            if (target != countTo) { countFrom = scoreShown; countTo = target; scoreAt = now; }
            float kc = UiKit.ReduceMotion ? 1 : Mathf.Clamp01((now - scoreAt) / (12 * UiKit.Q));
            int shown = Mathf.RoundToInt(Mathf.Lerp(countFrom, countTo, UiKit.SaiRapido(kc)));
            if (shown != scoreShown) { scoreShown = shown; scoreStr = Fmt(shown); }
            if (score <= 0 && pendingPts <= 0) return;
            float la = now - landAt, punch = UiKit.ReduceMotion || la > 6 * UiKit.Q ? 1f : la < 3 * UiKit.Q ? Mathf.Lerp(1f, 1.15f, la / (3 * UiKit.Q)) : Mathf.Lerp(1.15f, 1f, (la - 3 * UiKit.Q) / (3 * UiKit.Q));
            var gs = UiKit.G(BitmapFont.Jogo18, scoreStr, kc < 1 ? cExc : cBranco, 1, cTinta, 1, 2);
            UiKit.GDraw(cv, gs, 472, 9, TextAlign.Right, punch);
            scoreBlockW = gs.w;
            if (mult > 1) { var gm = UiKit.G(BitmapFont.Jogo13, "×" + mult, feverOn ? cFever : cCue, 1, cTinta, 1, 1); UiKit.GDraw(cv, gm, 472 - gs.w - 5, 12, TextAlign.Right); scoreBlockW += gm.w + 5; }
            DrawRankMeter();
        }

        static string Fmt(int v) => v >= 1000 ? v.ToString("N0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', '.') : v.ToString();

        // borda do DANCE DANCE!: 4 px rosa + 6 px de dither que alterna 50% <-> 25% no tempo 1 (sem flash; REDUZIR FLASHES = 25% parado)
        void DrawFeverEdge()
        {
            if (!feverOn) return;
            cv.Rect(0, 0, W, 4, cFever); cv.Rect(0, H - 4, W, 4, cFever); cv.Rect(0, 0, 4, H, cFever); cv.Rect(W - 4, 0, 4, H, cFever);
            float k = GameOptions.ReduceFlash ? 0.25f : BeatPulse() ? 0.5f : 0.25f;
            cv.Dither(4, 4, W - 8, 6, cFever, k); cv.Dither(4, H - 10, W - 8, 6, cFever, k);
            cv.Dither(4, 10, 6, H - 20, cFever, k); cv.Dither(W - 10, 10, 6, H - 20, cFever, k);
        }

        // C (faixa de evento, uma por vez): DANCE DANCE! x2 na entrada do fever; COMBO 50! nos marcos
        float zcAt = -99; string zcText, zcSub; bool zcFull;
        void DrawZoneC()
        {
            if (feverOn && now - feverOnAt < 1.65f && (zcText != "DANCE DANCE!" || zcAt < feverOnAt)) { zcText = "DANCE DANCE!"; zcSub = "×2"; zcAt = feverOnAt; zcFull = true; }
            else if (now - comboPopAt < 0.05f && zcAt < comboPopAt && !(zcFull && now - zcAt < 1.65f)) { zcText = "COMBO " + chain + "!"; zcSub = null; zcAt = comboPopAt; zcFull = false; }
            if (zcText == null) return;
            float a = now - zcAt, hold = zcFull ? 1.5f : 40 * UiKit.Q, inT = zcFull ? 6 * UiKit.Q : 7 * UiKit.Q, outT = 9 * UiKit.Q;
            if (a > hold + outT) { zcText = null; return; }
            bool rm = UiKit.ReduceMotion;
            int x0 = zcFull ? 0 : 100, bw = zcFull ? W : 280, y0 = 54, bh = 30;
            int dx = 0, dy = 0;
            if (!rm)
            {
                if (zcFull) { if (a < inT) dy = Mathf.RoundToInt(-30 * (1 - UiKit.Expo(a / inT))); else if (a > hold) dy = Mathf.RoundToInt(-40 * UiKit.Entra((a - hold) / outT)); }
                else { if (a < inT) dx = Mathf.RoundToInt(-(bw + 100) * (1 - UiKit.Expo(a / inT))); else if (a > hold) dx = Mathf.RoundToInt((W - x0) * UiKit.Entra((a - hold) / outT)); }
            }
            // a faixa: tinta + listras que rolam presas ao tempo (deslocamento = fase da batida x 16 px)
            int yy = y0 + dy, xx = x0 + dx;
            cv.Rect(xx, yy - 2, bw, bh + 4, cTinta);
            var c1 = zcFull ? cFever : cSel; var c2 = zcFull ? HudStyle.Q("#E8409A") : cSelS;
            int ph = rm ? 0 : Mathf.RoundToInt((float)(sb - Math.Floor(sb)) * 16);
            for (int j = 0; j < bh; j++) for (int i = 0; i < bw; i++) { int px = xx + i; if ((uint)px >= W) continue; cv.Px(px, yy + j, ((i + j + ph) / 8 & 1) == 0 ? c1 : c2); }
            float ts = a < 2 * UiKit.Q ? 0 : UiKit.PopScale(a - 2 * UiKit.Q, 1.5f);
            if (ts <= 0.01f) return;
            var g = UiKit.G(BitmapFont.Jogo20, zcText, cExc, 1, cTinta, 2, 2);
            int tx = xx + bw / 2 - (zcSub != null ? 24 : 0);
            UiKit.GDraw(cv, g, tx, yy + 8, TextAlign.Center, ts);
            if (zcSub != null)
            {
                float pul = !rm && BeatPulse() ? 1.1f : 1f;
                UiKit.GDraw(cv, UiKit.G(BitmapFont.Jogo20, zcSub, cBranco, 1, cTinta, 2, 2), tx + g.w / 2 + 26, yy + 8, TextAlign.Center, ts * pul);
            }
        }

        // fim de secao: placa escura embaixo do placar com o nome da secao, a medalha grande e o rank que estoura
        // ------------------------------------------------------------ eventos
        void OnScore(ScoreEvent e)
        {
            feverOn = e.fever;
            folego = e.folego; folegoMax = Mathf.Max(folegoMax, e.folego);
            if (e.score > score && scoreStr != null && !gainEvents) Gain(e.score - score, Hero(out var gh, out var gf) ? new Vector2Int(gh.x, (gh.y + gf.y) / 2) : new Vector2Int(W / 2, H / 2));
            if (e.score < score) { scoreShown = e.score; scoreStr = null; }   // perdeu pontos (DE NOVO): mostra na hora
            score = e.score;
            if (e.chain > lastChain) { comboUpAt = now; if (IsMilestone(e.chain)) { comboPopAt = now; Cue("combo_marco"); } }
            else if (e.chain < lastChain && lastChain >= 5) { comboLost = lastChain; comboLostAt = now; }
            chain = e.chain;
            lastChain = e.chain;
            if (e.mult != mult) { mult = e.mult; multStr = mult > 1 ? "×" + mult : ""; }
        }

        void OnCaption(string s)
        {
            string t = HudStyle.Pt(s);
            if (t.Length == 0) return;
            if (t.StartsWith("PAROU POR") || t == "VOLTA A RODA!") return;          // a causa da falha ja diz (fix 6)
            if (t == lastWord && now - lastWordAt < 2f) return;                      // "ABRE ALAS!" duplicado (fix 8)
            t = GW(t);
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
            if (t == "BAQUE VIRADO!") return;   // a faixa DANCE DANCE! ja anuncia
            if (rewardQ.Count < 3) rewardQ.Add((GW(t), now));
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
                int hw = HalfWidth(head, feet), ty = head.y + (feet.y - head.y) * 2 / 5 - 3, tw = UiKit.TextW(BitmapFont.Jogo14, rewardQ[0].t);
                int xr = head.x + hw + 4, xl = head.x - hw - 4;
                if (!Blocked(xr, ty - 14, xr + tw, ty + 12)) { rewardX = xr; rewardAl = TextAlign.Left; }
                else if (!Blocked(xl - tw, ty - 14, xl, ty + 12)) { rewardX = xl; rewardAl = TextAlign.Right; }
                else return;   // espera o prompt sair
                rewardY = ty; rewardTxt = rewardQ[0].t; rewardT0 = now; rewardQ.RemoveAt(0);
            }
            if (rewardTxt == null) return;
            float k = Mathf.Clamp01((now - rewardT0) / 0.9f);
            int rise = Mathf.RoundToInt(10 * (1 - (1 - k) * (1 - k)));
            UiKit.GText(cv, BitmapFont.Jogo13, rewardTxt, rewardX, rewardY - rise, cExc, rewardAl, 1, cTinta, 1, 1);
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
            Post(new Msg { kind = MsgKind.Judge, l1 = t, col = c, dur = 0.5f }, 0);   // 30q: entra 5, segura 19, sai 6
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
            runCues.Add(new RunCue { kind = e.kind, verb = verb, hitSb = e.hitSb, side = e.side, showVerb = n < 2, pos = e.pos, hasPos = hp, lead = Math.Max(1.0, Math.Min(4.0, e.hitSb - e.sb)), tension = e.tension });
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
            UiKit.GDraw(cv, UiKit.G(BitmapFont.Jogo20, "PERFEITO!", cExc, 1, cExcS, 2, 2), p.x, p.y - rise, TextAlign.Center, UiKit.PopScale(a, 1.3f));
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
            UiKit.GText(cv, BitmapFont.Jogo11, errTag, errPos.x, errPos.y + CueR + 10, cErr, TextAlign.Center);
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
                    if (!string.IsNullOrEmpty(e.from)) { if (e.from != roundSec) roundAt = now; roundSec = e.from; roundK = e.index; roundN = Mathf.Max(1, (int)e.hitSb); string rl = RoundLine(); if (rl != null) ZoneATag(rl); }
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
                         : e.reason != null && e.reason.StartsWith("bateu") ? "BATEU!"
                         : e.reason != null && e.reason.StartsWith("briga") ? "O BOI PEGOU!"
                         : "PERDEU O TEMPO";
            double back = e.sb - e.targetSb;
            string l2 = back >= 1 ? "VOLTA " + Mathf.RoundToInt((float)back) + " TEMPOS" : null;
            failPromptValid = foc && havePromptPos; failPos = promptPos;
            int n = (cpFails.TryGetValue(e.id ?? "", out var k) ? k : 0) + 1; cpFails[e.id ?? ""] = n;
            bool br = cond != null && cond.Latency.brincante;
            offerBrincante = !br && (n == 2 || n == 4) && brOffers < 2;   // oferta de 1 vez, explicada (fix 9)
            if (offerBrincante) brOffers++;
            if (cur != null && (cur.kind == MsgKind.Judge || cur.kind == MsgKind.Grito)) cur = null;   // o "XI..." do erro da lugar a causa
            failCause = cause;
            Post(new Msg { kind = MsgKind.Fail, l1 = cause, l2 = l2, col = HudStyle.Falha, dur = 6f }, 0);
        }

        void OnRewind(CheckpointEvent e)
        {
            rwDsp0 = cond ? cond.DspNow : 0; rwDsp1 = e.dsp; rwAt = now; rwBack = e.sb - e.targetSb; Cue("rebobina"); offerSkip = e.offerSkip; resumeSb = double.NaN;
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
            else if (mode != StageContext.Mode.Results && !(menu != null && menu.Paused)) DrawGame();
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
        {   // SPEC §5: A tag do trecho/AUTO, B placar+barra, C faixa de evento, D frase do Boi, E alvo e +N, F julgamento+combo
            bool rewinding = mode == StageContext.Mode.Rewind || mode == StageContext.Mode.CountIn;
            DrawLetterbox();
            DrawFeverEdge();
            DrawZoneA();
            if (showScore && GameOptions.ShowScore) DrawZoneB();
            if (!rewinding)
            {
                if (InFight) DrawFight();
                if (stage != null && stage.finaleCue != null && !focusOn) DrawFinaleCue();
                if (focusOn || fprompts.Count > 0) DrawFocus();
                DrawRunCues();
                DrawIntroArrows();
                DrawReward();
                DrawNoTempo();
                DrawErrTag();
                DrawGains();
                DrawCombo();
            }
            else { rewardTxt = null; rewardQ.Clear(); gains.Clear(); pendingPts = 0; }
            DrawZoneC();
            DrawRewind(rewinding);
            if (!rewinding) DrawCallout();
            DrawTensionText();
        }

        // ---------------- Rodada 5: momento de tensao. Tarjas pretas (letterbox) em cima e embaixo, 26 px, entrando em degraus
        // (o Feel ja quantiza o envelope; REDUZIR MOVIMENTO: inteiras); a legenda curta (PULA! / GOLPE! / REBATE! / -250) na tarja de baixo.
        public const int LetterboxH = 26;
        static readonly Color32 cBarra = new(6, 5, 10, 255);
        bool TensionFocus => stage != null && stage.tensionK > 0.01f && !InFight;
        int LetterboxPx => stage == null ? 0 : Mathf.RoundToInt(LetterboxH * Mathf.Clamp01(stage.tensionK) / 2f) * 2;
        void DrawLetterbox()
        {
            int h = LetterboxPx; if (h <= 0) return;
            cv.Rect(0, 0, W, h, cBarra); cv.Rect(0, H - h, W, h, cBarra);
        }
        void DrawTensionText()
        {
            if (stage == null || string.IsNullOrEmpty(stage.tensionText) || LetterboxPx < LetterboxH) return;
            bool pen = stage.tensionText.StartsWith("-");
            UiKit.GText(cv, BitmapFont.Jogo16, stage.tensionText, W / 2, H - LetterboxH + 5, pen ? HudStyle.Falha : cCreme, TextAlign.Center);
        }

        // espelhos do chapeu: 8x9 opacos no canto; ao tomar dano sobem na cabeca do Tonho por 2 batidas
        float roundAt = -99;

        string zaText; float zaAt = -99;
        void ZoneATag(string t) { if (string.IsNullOrEmpty(t) || t == zaText && now - zaAt < 2f) return; zaText = t; zaAt = now; }

        // A (8,8): a plaquinha chanfrada do trecho entra deslizando, fica 2 s e sai; "AUTO" pequeno e cinza quando o piloto joga
        void DrawZoneA()
        {
            int x = 8;
            float a = now - zaAt;
            if (zaText != null && a < 2.2f)
            {
                var g = UiKit.G(BitmapFont.Jogo11, zaText, cCreme, 1, null);
                int w = g.w + 22, h = 16;
                float k = a < 6 * UiKit.Q ? UiKit.SaiRapido(a / (6 * UiKit.Q)) : a > 2f ? 1 - UiKit.Entra((a - 2f) / 0.2f) : 1f;
                int px = UiKit.ReduceMotion ? 8 : Mathf.RoundToInt(Mathf.Lerp(-w - 4, 8, k));
                UiKit.ChevPlate(cv, px, 8, w, h, cSel, cSelS);
                UiKit.GDraw(cv, g, px + 12, 12, TextAlign.Left);
                x = px + w + 6;
            }
            if (stage != null && stage.autoPlay) UiKit.GText(cv, BitmapFont.Jogo11, "AUTO", Mathf.Max(8, x), 12, cErr, TextAlign.Left);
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
            var a = FocusAnchor(CueR); promptPos = a; havePromptPos = true; cueOnTonho = true;
            if (TensionFocus)
            {   // Rodada 5: no foco de tensao a tecla e 3D (Feel/KeyCap3D); aqui so a barra de segurar embaixo dela
                var kv = stage.tensionKeyVp; var kp = new Vector2Int(Mathf.RoundToInt(kv.x * W), Mathf.RoundToInt((1 - kv.y) * H));
                promptPos = kp;
                if (stage.tensionHold >= 0) UiIcons.HoldBar(cv, kp.x, kp.y + 30, stage.tensionHold);
                return;
            }
            if (hold != null)
            {   // segurando: o aro rosa fica no alvo e a barra enche embaixo
                float k = Mathf.Clamp01((float)((sb - hold.b) / Math.Max(0.05, hold.hold)));
                UiKit.InkRing(cv, a.x, a.y, CueR, 5, HudStyle.Segurar);
                { var kp = ChipPos(a, true); CueKey("golpe", kp.x, kp.y, true); }
                { var kp = ChipPos(a, true); UiIcons.HoldBar(cv, kp.x, kp.y + 10, k); }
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
                DrawCue(a, act.b, act.act, act.hold > 0, 0, 0, act.hold > 0 && holdOk < 1 ? "SEGURA!" : null, true, act.lead);
                if (act.hold > 0 && sb > act.b - act.lead) { { var kp = ChipPos(a, true); UiIcons.HoldBar(cv, kp.x, kp.y + 10, 0); } if (FirstPhrase("segurar")) Callout("segurar", new[] { "ROSA = SEGURAR", "APERTE E SEGURE ATÉ ENCHER" }, a); }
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
        {   // Playtest 12/2026: a marca da corrida e o espelho de chao 3D (Feel/PressPads). Aqui so a etiqueta da tecla (1as vezes),
            // logo acima das bandeirolas do espelho, na posicao REAL projetada (o ClampCue antigo prendia o aro em y <= 150, no ceu).
            var fb = new Vector2Int(head.x + c.side * (HalfWidth(head, feet) + 36), head.y - 22);
            if (c.hasPos && worldCamera)
            {
                var vp = worldCamera.WorldToViewportPoint(c.pos + Vector3.up * 2.3f);
                if (vp.z > 2.5f) fb = new Vector2Int(Mathf.RoundToInt(vp.x * W), Mathf.RoundToInt((1 - vp.y) * H));
            }
            fb.x = Mathf.Clamp(fb.x, 28, W - 28); fb.y = Mathf.Clamp(fb.y, CueTop(fb.x) + 10, H - 70);
            return fb;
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
                var p = RunCuePos(c, head, feet); cueOnTonho = false;
                // sem aro 2D: o AGORA, o acerto e o erro sao do espelho de chao 3D. O HUD so escreve CEDO/TARDE no erro e,
                // nas 2 primeiras vezes de cada verbo, a tecla + verbo em cima do espelho durante a aproximacao.
                if (!double.IsNaN(c.okAt)) continue;
                if (!double.IsNaN(c.hitAt))
                {
                    if (c.missTag != null && (sb - c.hitAt) * spb < 0.8) UiKit.GText(cv, BitmapFont.Jogo11, c.missTag, p.x, p.y + 4, cErr, TextAlign.Center);
                    continue;
                }
                double t = sb - c.hitSb;
                if (c.tension) continue;   // Rodada 5: a tecla 3D + a legenda na tarja fazem esse papel
                if (!c.showVerb || t > -WinBeats(false)) continue;
                CueKey("golpe", p.x, p.y - 6, false);
                UiKit.GText(cv, BitmapFont.Jogo11, c.verb, p.x, p.y + 6, cCreme, TextAlign.Center);
                // Playtest 12/2026: o balao opaco cobria o obstaculo e o espelho. Dica curta, sem caixa, na faixa de cima (fora da linha do alvo).
                T("APERTE QUANDO O ESPELHO FECHAR", W / 2, 54, UiKit.ArcAmarelo, TextAlign.Center);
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
            Callout("inicio", new[] { "← → CORRE PROS LADOS", "ESPAÇO: NO TEMPO DA TECLA" }, new Vector2Int(head.x, head.y - 4));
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
                var a = FocusAnchorHead(tHead); cueOnTonho = true;
                DrawCue(a, Math.Ceiling(sb), "golpe", false, 0, 0, FirstPhrase("floreia") ? "ESTILO!" : null, false, 1.0);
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
                if (roundSec == "bossA" || FirstPhrase("preview")) T("MEMORIZA!", a.x, a.y + 12, HudStyle.Creme, TextAlign.Center);
            }

            // CHAMA: mostra o ataque que vem (no Boi), nao a resposta
            if (hasB && !double.IsNaN(callSb) && sb >= callSb - 0.05 && sb <= callSb + 0.6)
                DrawAttack(callMove, callFrom, callDir, bHead, tHead);

            if (fcue == null) return;
            var c = FocusAnchorHead(tHead); cueOnTonho = true;
            bool hold = fcue.move == "rodada";
            if (fcue.judged)
            {
                if (!fcue.miss && hold && sb < fcue.judgedSb + 1)
                {   // segurar da rodada depois do acerto: o aro rosa fica e a barra enche por 1 batida
                    UiKit.InkRing(cv, c.x, c.y, CueR, 5, HudStyle.Segurar);
                    { var kp = ChipPos(c, true); CueKey("golpe", kp.x, kp.y, true); }
                    { var kp = ChipPos(c, true); UiIcons.HoldBar(cv, kp.x, kp.y + 10, (float)(sb - fcue.judgedSb)); }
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
                if (FirstPhrase("toada")) hint = "REPETE!";
            }
            else if (roundSec == "bossB" && (fcue.act == "dir" || fcue.act == "dirAny")) { act = "dirAny"; if (FirstPhrase("ciranda")) hint = "TROCA!"; }
            else if (fcue.act == "dir") act = fcue.dir == "L" ? "L" : "R";   // a seta e para onde o Tonho vai
            else if (fcue.act == "dirAny") { if (FirstPhrase("investida")) hint = "QUALQUER SETA"; }
            DrawCue(c, fcue.hitSb, act, hold, 0, 0, hint, false, lead);
        }

        /// <summary>Linha de cima livre para o cue: abaixo da plaquinha, do varal da FRASE DO BOI e da coluna do placar/BAQUE.</summary>
        int CueTop(int x)
        {
            int top = 30;
            if (x - CueR - 12 < 170) top = Mathf.Max(top, 30);   // zona A
            if (InFight && flags.Count > 0 && x + CueR + 12 > 186 && x - CueR - 12 < 294) top = Mathf.Max(top, 118);   // zona D
            if (x + CueR + 12 > 330) top = Mathf.Max(top, 58);
            return top;
        }

        Vector2Int ClampCue(Vector2Int p)
        {
            p.x = Mathf.Clamp(p.x, CueR + 12, W - CueR - 12);
            p.y = Mathf.Clamp(p.y, CueTop(p.x) + CueR + 8, 150);   // a zona E nao desce ate o julgamento (F comeca em 182)
            return p;
        }

        // acima da cabeca do Tonho; se nao couber (Tonho alto no quadro, P2 da roda), ao lado dele, do lado com mais espaco
        Vector2Int FocusAnchorHead(Vector2Int tHead)
        {
            return ClampCue(new Vector2Int(tHead.x, tHead.y + 16));   // SPEC §7: o aro em volta do Tonho (tronco), a tecla embaixo
        }

        // letreiro da roda (canto esquerdo, sob os espelhos): nome + uma conta por frase (feita / agora / falta)
        string RoundName() => roundSec switch { "boi" => "O BOI CHAMA", "bossA" => "RODA A: EMBAIXADA", "bossB" => "RODA B: CIRANDA", "bossC" => "RODA C: CANTA", _ => null };

        string RoundLine()
        {
            string n = roundSec switch { "boi" => "O BOI CHAMA", "bossA" => "RODA A", "bossB" => "RODA B", "bossC" => "RODA C", _ => null };
            if (n == null) return null;
            return roundN > 1 ? n + " · " + Mathf.Clamp(roundK + 1, 1, roundN) + "/" + roundN : n;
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
                    UiKit.GText(cv, BitmapFont.Jogo11, "SEGUE A LUZ!", fp.x, fp.y + 15, cCreme, TextAlign.Center);
                    break;
                case "palmas":
                    {
                        // o mesmo CUE UNICO, uma palma por batida (1 batida de antecedencia), no Tonho
                        if (!Hero(out var head, out _)) return;
                        cueOnTonho = true;
                        DrawCue(FocusAnchorHead(head), Math.Ceiling(sb), "golpe", false, 0, 0, full ? "PALMA!" : null, false, 1.0);
                        break;
                    }
                case "garupa":
                    {
                        if (!full || !Hero(out var head, out var feet)) return;
                        int y = Mathf.Clamp((head.y + feet.y) / 2, 30, H - 40), hw = HalfWidth(head, feet);
                        int xl = Mathf.Max(28, head.x - hw - 28), xr = Mathf.Min(W - 28, head.x + hw + 28);
                        cv.BlitC(UiIcons.ArrowKey('L'), xl, y - pulse); UiKit.GText(cv, BitmapFont.Jogo11, "DENTRO", xl, y + 15, cCreme, TextAlign.Center);
                        cv.BlitC(UiIcons.ArrowKey('R'), xr, y - pulse); UiKit.GText(cv, BitmapFont.Jogo11, "FORA", xr, y + 15, cCreme, TextAlign.Center);
                        UiKit.GText(cv, BitmapFont.Jogo13, "PEGA AS FITAS!", W / 2, 92, cCreme, TextAlign.Center, 1, cTinta, 1, 1);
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

        // D (186..294, 90..116): a frase do Boi em 4 pips de escudo. Cinza = ja chamado/esperando, ouro = a vez, ciano com ✓ = acertou,
        // cinza com "-" = errou. A tecla pequena dentro diz o golpe. "FRASE DO BOI" (T6) so na primeira frase.
        void DrawVaral()
        {
            if (flags.Count == 0) return;
            const int y = 96; int n = Mathf.Max(4, flags.Count), x0 = 240 - (n * 22 - 6) / 2;
            if (roundK == 0 && FirstPhrase("fraseLabel")) UiKit.GText(cv, BitmapFont.Jogo11, "FRASE DO BOI", 240, 82, cCreme, TextAlign.Center);
            Callout("frase", new[] { "FRASE DO BOI", "VEJA A ORDEM E RESPONDA IGUAL" }, new Vector2Int(240, y + 26));
            for (int i = 0; i < n; i++)
            {
                var f = i < flags.Count ? flags[i] : null;
                int st = f == null ? 0 : f.state, x = x0 + i * 22;
                Color32 c = st == 2 ? cExc : st == 3 ? cCue : st == 4 ? cErr : st == 1 ? HudStyle.Q("#4A4468") : cNoite;
                Shield(x, y, 16, 20, c);
                if (st == 3) UiKit.Check(cv, x + 3, y + 6, cTinta);
                else if (st == 4) cv.Rect(x + 4, y + 9, 8, 2, cTinta);
                else if (f != null && (st == 1 || st == 2)) { char ic = FlagIcon(f); if (ic != '\0') { var mk = UiIcons.MiniKey(ic); cv.Blit(mk, x + 8 - mk.w / 2, y + 5); } }
            }
        }

        void Shield(int x, int y, int w, int h, Color32 c)
        {   // escudo: retangulo com a ponta em V embaixo; contorno de tinta e sombra dura de 2 px
            for (int pass = 0; pass < 3; pass++)
                for (int j = 0; j < h; j++)
                {
                    int inset = j < h - 6 ? 0 : (j - (h - 6)) * w / 12;
                    int ox = pass == 0 ? 2 : 0, oy = pass == 0 ? 2 : 0, sh = pass == 2 ? 1 : 0;
                    if (pass == 2 && (j == 0 || j >= h - 1)) continue;
                    int l = x + inset + sh + ox, r = x + w - inset - sh + ox;
                    if (r > l) cv.Rect(l, y + j + oy, r - l, 1, pass == 0 ? cTinta : pass == 1 ? cTinta : c);
                }
        }

        static char FlagIcon(FFlag f) => f.move switch
        {
            "chifrada" => f.dir == "L" ? 'L' : 'R',
            "toada" => f.dir == "L" ? 'L' : f.dir == "R" ? 'R' : 'S',
            "oferta" => 'S',
            "rodada" => 'H',
            _ => '\0',
        };

        // ---------------- falha: causa, prompt que falhou em vermelho, rebobinar no centro, contagem UM / VAI! (fix 6)
        string failCause; float rwAt = -9, vaiAt = -9;
        void DrawRewind(bool rewinding)
        {   // q1-q4: meio-tom 50% + 4 linhas de varredura; "◀◀" entra da direita em 7q (Volta); "DE NOVO!" T1 em 3q; 4 pips (um apaga
            // a cada meio tempo) e "VOLTA N TEMPOS"; no recomeco o meio-tom some em 6q e "VAI!" (T2) faz 0 -> 1,3 -> 1 no tempo 1
            bool rm = UiKit.ReduceMotion;
            bool vai = !double.IsNaN(resumeSb) && sb >= resumeSb - 0.05 && sb < resumeSb + 1;
            if (rewinding)
            {
                float a = now - rwAt;
                cv.Dither(0, 0, W, H, cRoxo, 0.5f);
                for (int i = 0; i < 4; i++) cv.Rect(0, (int)((now * 240 + i * 67) % H), W, 1, HudStyle.Q("#C8C4DC"));
                var gr = UiKit.G(BitmapFont.Jogo26, "◀◀", cCue, 2, cTinta, 2, 3);
                int rx = rm || a > 7 * UiKit.Q ? 0 : Mathf.RoundToInt(200 * (1 - UiKit.Volta(a / (7 * UiKit.Q))));
                var gd = UiKit.G(BitmapFont.Jogo26, "DE NOVO!", cBranco, 2, cCue, 2, 3);
                int tot = gr.w + 8 + gd.w, x0 = W / 2 - tot / 2;
                UiKit.GDraw(cv, gr, x0 + rx, 108, TextAlign.Left);
                UiKit.GDraw(cv, gd, x0 + gr.w + 8, 108, TextAlign.Left, a < 3 * UiKit.Q && !rm ? Mathf.Lerp(0.2f, 1f, a / (3 * UiKit.Q)) : 1f);
                double back = Math.Max(1, double.IsNaN(rwBack) ? 4 : rwBack);
                double t = cond ? cond.DspNow : rwDsp1, k = (t - rwDsp0) / Math.Max(0.05, rwDsp1 - rwDsp0);
                int lit = 4 - Mathf.Clamp((int)Math.Floor(k * 4), 0, 4);
                for (int i = 0; i < 4; i++) { int px = W / 2 - 24 + i * 16; cv.Rect(px - 1, 136, 10, 10, cTinta); cv.Rect(px, 137, 8, 8, i < lit ? cCue : cNoite); }
                UiKit.GText(cv, BitmapFont.Jogo11, "VOLTA " + Mathf.RoundToInt((float)back) + " TEMPOS", W / 2, 152, cCreme, TextAlign.Center);
                if (failCause != null) UiKit.GText(cv, BitmapFont.Jogo11, failCause, W / 2, 166, cFever, TextAlign.Center);
                if (failPromptValid) UiKit.InkRing(cv, failPos.x, failPos.y, CueR, 2, HudStyle.Ameaca);
            }
            else if (vai)
            {
                if (vaiAt < rwAt) vaiAt = now;
                float a = now - vaiAt;
                if (a < 6 * UiKit.Q) cv.Dither(0, 0, W, H, cRoxo, 0.5f * (1 - a / (6 * UiKit.Q)));
                UiKit.GDraw(cv, UiKit.G(BitmapFont.Jogo20, "VAI!", cExc, 1, cExcS, 2, 2), W / 2, 112, TextAlign.Center, UiKit.PopScale(a, 1.3f));
            }
        }
        double rwBack = double.NaN;

        // ------------------------------------------------------------ textos (uma camada por vez)
        void DrawMsg(Msg m)
        {
            float age = now - m.t0, te = age / Mathf.Max(0.05f, 0.25f * spb);
            int dy = te < 1 ? Mathf.RoundToInt(3 * (1 - OutBack(te))) : 0;   // entrada outBack curta, saida seca
            if (UiKit.ReduceMotion) dy = 0;
            switch (m.kind)
            {
                case MsgKind.Judge:
                {   // F (x 240, base ~200): EXCELENTE!/OTIMO!/BOM em T1 (Bungee 26, contorno 2, sombra dura 2,3 na cor da sombra):
                    // q0 branco, 0 -> 1,35 em 2q, -> 1,0 em 3q (Volta), segura 19q, sobe 6 px e some em dither em 6q.
                    // ERROU: cinza, sem escala, aparece 4 px acima e cai 4 px em 6q, treme +-1 px 4q, some em 8q.
                    bool fail = m.l1.StartsWith("XI"), top = m.l1 == "ESPELHO!";
                    string word = GW(m.l1);
                    float q = age / UiKit.Q; bool rm = UiKit.ReduceMotion, rf = GameOptions.ReduceFlash;
                    if (fail)
                    {
                        var ge = UiKit.G(BitmapFont.Jogo18, word, cErr, 1, cTinta, 1, 2);
                        int fy = 186 - 4 + (rm ? 4 : Mathf.RoundToInt(4 * UiKit.Entra(q / 6f)));
                        int sx = !rm && q >= 6 && q < 10 ? ((int)q % 2 == 0 ? 1 : -1) : 0;
                        float k = q < 18 ? 1 : 1 - (q - 18) / 8f;
                        UiKit.GDraw(cv, ge, 240 + sx, fy, TextAlign.Center, 1, k);
                        break;
                    }
                    Color32 col = top ? cExc : m.l1 == "BOM" ? cOti : cBom, shd = top ? cExcS : m.l1 == "BOM" ? cOtiS : cBomS;
                    var g = UiKit.G(BitmapFont.Jogo26, word, col, 2, shd, 2, 3);
                    float sc = UiKit.PopScale(age, 1.35f), kOut = 1; int rise = 0;
                    if (q > 24) { float o = Mathf.Clamp01((q - 24) / 6f); rise = rm ? 0 : Mathf.RoundToInt(6 * UiKit.SaiRapido(o)); kOut = 1 - Mathf.Floor(o * 4) / 4f; }
                    if (top && !rf && q < 8)
                    {   // faiscas (North Star hit-spark-32) atras da palavra, so nos primeiros quadros
                        var sp = UiKit.Fx("hit-spark-32-a", Mathf.FloorToInt(age * UiKit.FxFps("hit-spark-32-a")));
                        if (sp != null) { cv.BlitFx(sp, 240 - g.w / 2 - 6, 190); cv.BlitFx(sp, 240 + g.w / 2 + 6, 190); }
                    }
                    UiKit.GDraw(cv, g, 240, 181 - rise, TextAlign.Center, sc, kOut, q < 1 && !rf && !rm);
                    break;
                }
                case MsgKind.Grito:
                {   // marcos curtos (PERFEITO!, ESTILO!, QUASE!): T2 no lugar do julgamento, mesmo pop
                    var g = UiKit.G(BitmapFont.Jogo20, GW(m.l1), cExc, 1, cTinta, 2, 2);
                    UiKit.GDraw(cv, g, 240, 184, TextAlign.Center, UiKit.PopScale(age, 1.3f));
                    break;
                }
                case MsgKind.Fail: break;   // a causa vai no DE NOVO (DrawRewind)
                case MsgKind.Caption:
                    for (int i = 0; i < m.lines.Length; i++) UiKit.GText(cv, BitmapFont.Jogo13, m.lines[i], W / 2, 92 + i * 15 + dy, cCreme, TextAlign.Center, 1, cTinta, 1, 1);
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
            ZoneATag(lines[0]);   // SPEC §5: o nome do trecho vai para a plaquinha chanfrada da zona A (2 s)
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
        struct ResLine { public string a, b; public int lvl, falta; }
        readonly List<ResLine> resStats = new(), resClips = new();
        string resTitle, resKey, resChase; bool resAuto, resFacil; int resOverall = -1; string[] resParsed;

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

        static int RankLevel(string g) => UiKit.RankIndex(g);

        void ParseResults()
        {
            if (resParsed == resultsLines) return;
            resParsed = resultsLines; resCueAge = -1; tickLine = tickStep = -1; resStats.Clear(); resClips.Clear(); resChase = null; resTitle = null; resKey = null; resAuto = false; resFacil = false; resOverall = -1;
            int blanks = 0; int sum = 0, n = 0; int notaLine = -2;
            foreach (var raw in resultsLines)
            {
                string l = raw.Trim();
                if (l.Length == 0) { if (resTitle != null) blanks++; continue; }
                if (resTitle == null && l == "AUTOMÁTICO") { resAuto = true; continue; }
                if (l == "MODO FÁCIL") { resFacil = true; continue; }
                if (resTitle == null) { resTitle = l; continue; }
                if (l.Contains(UiIcons.Espaco)) { resKey = l; continue; }
                var parts = l.Split(new[] { "  " }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2) { resStats.Add(new ResLine { a = l, b = "", lvl = -1 }); continue; }
                string a = parts[0].Trim(), b = parts[parts.Length - 1].Trim();
                if (a == "NOTA") { notaLine = RankLevel(b); continue; }   // nota geral do gameplay (soma dos pontos contra a soma dos maximos)
                if (blanks >= 2)
                {   // secao: TITULO  RANK  PTS  FALTA
                    int lv = parts.Length >= 3 ? RankLevel(parts[1].Trim()) : -1;
                    string pts = parts.Length >= 3 ? parts[2].Trim() : "";
                    if (int.TryParse(pts, out var pn) && pn >= 1000) pts = pn.ToString("N0").Replace(',', '.');
                    int falta = parts.Length >= 4 && int.TryParse(parts[3].Trim(), out var fv) ? fv : 0;
                    resClips.Add(new ResLine { a = a, b = pts, lvl = lv, falta = falta });
                    sum += lv; n++;
                }
                else
                {
                    if (int.TryParse(b, out var num) && num >= 1000) b = num.ToString("N0").Replace(',', '.');
                    resStats.Add(new ResLine { a = a == "MAIOR CORRENTE" ? "COMBO MÁX." : a == "REBOBINADAS" ? "DE NOVO" : a, b = b, lvl = -1 });
                }
            }
            if (notaLine > -2) resOverall = notaLine;
            else if (n > 0) { int o = Mathf.RoundToInt(sum / (float)n); resOverall = o >= 0 ? Mathf.Min(o, 3) : -1; }
            // o que correr atras: a secao abaixo de MESTRE que esta mais perto da proxima medalha
            ResLine best = default; bool has = false;
            foreach (var c in resClips) if (c.lvl < 3 && c.falta > 0 && (!has || c.falta < best.falta)) { best = c; has = true; }
            if (has)
            {
                string nm = best.a.Length > 16 ? best.a.Substring(0, 15).TrimEnd() + "." : best.a;
                resChase = "PERTO DO " + UiKit.Ranks[best.lvl + 1] + ": " + nm + " (+" + (best.falta >= 1000 ? best.falta.ToString("N0").Replace(',', '.') : best.falta.ToString()) + ")";
            }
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
            {   // PONTOS grande; as outras contas em linhas curtas, so a metade esquerda (o carimbo fica a direita)
                if (!Show(line)) break;
                var r = resStats[i]; int yy = i == 0 ? ys : ys + 4 + i * 13;
                string v = CountUp(r.b, age - (T0 + line * dt), line);
                TI(r.a, px + 14, yy, HudStyle.Tinta);
                if (i == 0) UiKit.Text(cv, BitmapFont.Num, v, px + 128, yy, HudStyle.Vinho, TextAlign.Right, false);
                else TI(v, px + 128, yy, HudStyle.Tinta, TextAlign.Right);
            }
            int yl = ys + 4 + Mathf.Max(2, resStats.Count - 1) * 13 + 15;
            cv.Rect(px + 12, yl, pw - 24, 1, HudStyle.Tinta);
            // clipes: nome, pontilhado e a escada de 5 estrelas (cheia ouro / vazia so contorno)
            int avail = py + ph - 10 - (yl + 5), step = resClips.Count > 0 ? Mathf.Clamp(avail / resClips.Count, 11, 14) : 14;
            for (int i = 0; i < resClips.Count; i++, line++)
            {
                if (!Show(line)) break;
                var r = resClips[i]; int yy = yl + 5 + i * step;
                int nw = TI(r.a, px + 14, yy, HudStyle.Tinta);
                int mxp = px + pw - 64;   // medalha; pontos a direita
                for (int d = px + 18 + nw; d < mxp - 10; d += 3) cv.Px(d, yy + 10, UiKit.PapelE);
                float ta = T0 + line * dt + 0.05f;
                bool on = r.lvl >= 0 && age >= ta;
                if (on && resCueAge < ta) Cue("estrela");
                if (r.lvl >= 0) UiKit.Medal(cv, mxp, yy + 5, 5, r.lvl, on);
                else cv.Text("-", mxp, yy + 2, UiKit.PapelE, TextAlign.Center, 1, false);
                if (r.b.Length > 0) UiKit.Text(cv, BitmapFont.Num, r.b == "0" ? "-" : r.b, px + pw - 12, yy, HudStyle.Vinho, TextAlign.Right, false);
            }
            // carimbo da nota da brincadeira (media das notas dos clipes): bate por ultimo, escala 2 -> 1 e treme 1 px
            float tStamp = T0 + line * dt + 0.35f;
            if (resOverall >= 0 && age >= tStamp)
            {
                float k = rm ? 1 : Mathf.Clamp01((age - tStamp) / 0.05f);   // 1,6x -> 1x em 3 quadros
                float sc = Mathf.Lerp(1.6f, 1f, k);
                if (resCueAge < tStamp + 0.05f && age >= tStamp + 0.05f) Cue("carimbo");
                int shake = !rm && age - tStamp > 0.05f && age - tStamp < 0.2f ? (((int)(now * 60)) & 1) : 0;
                // rank da roda em JOGO: medalha grande + o nome (fonte de jogo), estoura 1,6x -> 1x
                string gn = UiKit.Ranks[resOverall];
                int mx = px + 178 + shake, my = py + 64;
                UiKit.Medal(cv, mx, my, Mathf.RoundToInt(13 * sc), resOverall, true);
                UiKit.Text(cv, sc > 1.2f ? BitmapFont.Jogo28 : BitmapFont.Jogo22, gn, mx + 20, my - 9, UiKit.RankCol[resOverall], TextAlign.Left, true, HudStyle.Tinta, 2);
                TI("RANK DA RODA", mx + 20, my + 12, HudStyle.Vinho);
            }
            if (resAuto || resFacil) cv.Text(resAuto && resFacil ? "AUTOMÁTICO · FÁCIL" : resAuto ? "AUTOMÁTICO" : "MODO FÁCIL", px + pw - 12, py + 44, HudStyle.Vinho, TextAlign.Right, 1, false);
            resCueAge = age;
            if (resKey != null && age >= tStamp)
            {   // [ESPACO] JOGAR DE NOVO
                string rest = resKey.Replace("APERTE ", "").Replace(UiIcons.Espaco + " OU J ", "").Replace(UiIcons.Espaco + " ", "").Replace(UiIcons.Espaco, "").Trim();
                if (rest.StartsWith("PARA ")) rest = rest.Substring(5);
                UiKit.Plate(cv, 0, 246, W, 24);
                var key = UiIcons.Keycap(UiIcons.Espaco, BeatPulseTitle() && !rm);
                cv.Blit(key, 12, 247);
                T(rest, 12 + key.w + 6, 252, HudStyle.Creme);
                if (resChase != null) cv.Text(resChase, W - 6, 255, HudStyle.Ouro, TextAlign.Right);
            }
        }

        bool BeatPulseTitle() => ((int)(now / 0.6f) & 1) == 1;

        // ------------------------------------------------------------ regua de rank da secao (ao vivo)
        string secId; int secPts; readonly List<(double sb, int pts)> secGains = new();
        int secRankShown = -1;
        [Serializable] sealed class MaxTable { public List<string> ids = new(); public List<int> max = new(); }
        static Dictionary<string, int> maxById;
        static int MaxOf(string id)
        {
            if (maxById == null)
            {
                maxById = new();
                var ta = Resources.Load<TextAsset>("score_max");
                if (ta != null) { var t = JsonUtility.FromJson<MaxTable>(ta.text); for (int i = 0; i < t.ids.Count && i < t.max.Count; i++) maxById[t.ids[i]] = t.max[i]; }
            }
            return id != null && maxById.TryGetValue(id, out var m) ? m : 0;
        }
        static readonly float[] RankAt = { 0.40f, 0.60f, 0.80f, 0.95f };   // limiares do gameplay (ClipGrades.RankOf)

        void OnScoreGain(ScoreGainEvent e)
        {
            gainEvents = true;
            if (e.clipId != secId) { secId = e.clipId; secPts = 0; secGains.Clear(); secRankShown = -1; medalNew = -1; barShown = 0; }
            secPts += e.pts; secGains.Add((e.sb, e.pts));
            Vector2Int at = new(W / 2, H / 2);
            if (worldCamera)
            {
                var vp = worldCamera.WorldToViewportPoint(e.pos);
                if (vp.z > 0.3f) at = new Vector2Int(Mathf.RoundToInt(vp.x * W), Mathf.RoundToInt((1 - vp.y) * H));
                else if (Hero(out var hh, out var hf)) at = new Vector2Int(hh.x, (hh.y + hf.y) / 2);
            }
            Gain(e.pts, Clamp(at, 20, 50, W - 20, H - 40));
        }

        void OnRewindScore(CheckpointEvent e)
        {   // a tentativa refeita nao soma duas vezes (igual ao ClipGrades)
            for (int i = secGains.Count - 1; i >= 0; i--) if (secGains[i].sb >= e.targetSb - 1e-6) { secPts -= secGains[i].pts; secGains.RemoveAt(i); }
        }

        // a fita de chita enche com os pontos da secao; as 4 medalhas (forma + cor) nos limiares acendem; "PROXIMO" so 2 s depois de cada medalha
        float medalNewAt = -9; int medalNew = -1;
        void DrawRankMeter()
        {
            int[] th = stage != null ? stage.clipRanks : null;
            int pts = stage != null && th != null ? stage.clipScore : secPts;
            float mx = th != null && th.Length == 4 && th[3] > 0 ? th[3] / ScoreRanks.Pct[3] : MaxOf(secId);
            if (mx <= 0) return;
            const int bw = 120; int bx = 352, by = 33;
            float pct = Mathf.Clamp01(pts / mx);
            barShown = UiKit.ReduceMotion ? pct : Mathf.MoveTowards(barShown, pct, Mathf.Max(Mathf.Abs(pct - barShown), 0.002f) * Mathf.Min(1, dt / (10 * UiKit.Q)) * 3f);
            if (pct < barShown - 0.2f) barShown = pct;
            cv.Rect(bx - 2, by - 2, bw + 4, 10, cTinta); cv.Rect(bx - 1, by - 1, bw + 2, 8, cBranco); cv.Rect(bx, by, bw, 6, cNoite);
            int fw = Mathf.RoundToInt(bw * barShown);
            if (fw > 0) { cv.Rect(bx, by, fw, 6, feverOn ? cFever : cExc); cv.Rect(bx, by, fw, 1, cBranco); }
            int rank = -1;
            for (int i = 0; i < 4; i++)
            {
                float at = th != null && th.Length == 4 ? th[i] / mx : RankAt[i];
                bool lit = pct >= at - 1e-4f; if (lit) rank = i;
                int mxp = bx + Mathf.RoundToInt(bw * at);
                float ma = now - medalNewAt; int r = 4;
                if (i == medalNew && ma < 10 * UiKit.Q && !UiKit.ReduceMotion)
                {   // medalha nova: 4 -> 10 px em 4q e volta em 6q; 8 raios por 6q
                    r = ma < 4 * UiKit.Q ? Mathf.RoundToInt(Mathf.Lerp(4, 10, UiKit.SaiRapido(ma / (4 * UiKit.Q)))) : Mathf.RoundToInt(Mathf.LerpUnclamped(10, 4, UiKit.Volta((ma - 4 * UiKit.Q) / (6 * UiKit.Q))));
                    if (ma < 6 * UiKit.Q) for (int k = 0; k < 8; k++) { float an = k / 8f * Mathf.PI * 2; cv.Line(mxp + Mathf.RoundToInt((r + 3) * Mathf.Cos(an)), by + 3 + Mathf.RoundToInt((r + 3) * Mathf.Sin(an)), mxp + Mathf.RoundToInt((r + 8) * Mathf.Cos(an)), by + 3 + Mathf.RoundToInt((r + 8) * Mathf.Sin(an)), cExc, 1); }
                }
                UiKit.Medal(cv, mxp, by + 3, lit ? r : 3, i, lit);
            }
            if (rank > secRankShown) { if (rank >= 0) { medalNew = rank; medalNewAt = now; Cue("medalha"); } secRankShown = rank; }
            else if (rank < secRankShown) secRankShown = rank;
            float na = now - medalNewAt;
            if (medalNew >= 0 && na < 90 * UiKit.Q + 10 * UiKit.Q)
            {   // "PRATA!" (T2) sai de baixo da barra deslizando 12 px em 8q, segura 90q, sai em 10q
                int sy = UiKit.ReduceMotion ? 0 : na < 8 * UiKit.Q ? Mathf.RoundToInt(-12 * (1 - UiKit.SaiRapido(na / (8 * UiKit.Q)))) : 0;
                float k = na > 90 * UiKit.Q ? 1 - (na - 90 * UiKit.Q) / (10 * UiKit.Q) : 1;
                UiKit.GDraw(cv, UiKit.G(BitmapFont.Jogo20, UiKit.Ranks[medalNew] + "!", UiKit.RankCol[medalNew], 1, cTinta, 2, 2), 472, 44 + sy, TextAlign.Right, 1, k);
            }
            else if (rank < 3) UiKit.GText(cv, BitmapFont.Jogo11, "PRÓXIMO: " + UiKit.Ranks[rank + 1], 472, 47, cCreme, TextAlign.Right);
        }

        // ------------------------------------------------------------ COMBO (embaixo do julgamento): "37 COMBO"; a cada 10, "COMBO 20!" grande
        void DrawCombo()
        {   // F: numero T3 + rotulo COMBO (T6 ciano), a partir de 5; +1 entra 1,25 -> 1 em 4q; ao zerar o numero cai 8 px e some em 10q
            const int y = 236;
            var fn = BitmapFont.Jogo18;
            if (chain >= 5)
            {
                float ua = now - comboUpAt, sc = UiKit.ReduceMotion || ua > 4 * UiKit.Q ? 1 : Mathf.Lerp(1.25f, 1f, UiKit.SaiRapido(ua / (4 * UiKit.Q)));
                bool flash = now - comboPopAt < UiKit.Q * 1.5f && !GameOptions.ReduceFlash;
                var gn = UiKit.G(fn, chain.ToString(), cBranco, 1, cTinta, 1, 2); var gl = UiKit.G(BitmapFont.Jogo11, "COMBO", cCue, 1, null);
                int x0 = W / 2 - (gn.w + 5 + gl.w) / 2;
                UiKit.GDraw(cv, gn, x0, y, TextAlign.Left, sc, 1, flash);
                UiKit.GDraw(cv, gl, x0 + gn.w + 5, y + 4, TextAlign.Left);
            }
            else if (comboLost > 0 && now - comboLostAt < 10 * UiKit.Q)
            {
                float k = (now - comboLostAt) / (10 * UiKit.Q);
                var gn = UiKit.G(fn, comboLost.ToString(), cErr, 1, cTinta, 1, 2);
                UiKit.GDraw(cv, gn, W / 2, y + (UiKit.ReduceMotion ? 0 : Mathf.RoundToInt(8 * UiKit.Entra(k))), TextAlign.Center, 1, 1 - k);
            }
        }

        // ------------------------------------------------------------ "+N" voando para o placar (pedido: placar visivel "como Sayonara")
        // nasce no lugar da acao, sobe um pouco, e voa num arco ate o placar em ~0,45 s; quando chega o placar da o soco.
        // Na corrida fica pequeno e poucos: ganhos em sequencia (fitas) se juntam num so.
        sealed class GainPop { public int pts; public Vector2 p0; public float t0; }
        readonly List<GainPop> gains = new();
        bool gainEvents;   // quando o gameplay manda o evento com a posicao, o caminho pelo delta do placar desliga

        void Gain(int pts, Vector2Int at)
        {
            if (pts <= 0 || mode == StageContext.Mode.Rewind || mode == StageContext.Mode.CountIn) return;
            pendingPts += pts;
            foreach (var g in gains)
                if (now - g.t0 < (pts < 60 ? 0.5f : 0.15f) && (g.p0 - (Vector2)at).sqrMagnitude < 50 * 50) { g.pts += pts; return; }
            if (gains.Count >= 4) { pendingPts -= gains[0].pts; gains.RemoveAt(0); }
            gains.Add(new GainPop { pts = pts, p0 = at, t0 = now });
        }

        // +N (T5): nasce no alvo 0 -> 1,25 (2q) -> 1 (3q), segura 8q e VOA em curva (alto no meio) ate o placar em 17q com 3 espelhinhos
        // de rastro; ao chegar, o placar soca e conta. MOVIMENTO REDUZIDO: aparece e some no lugar, o placar so soma.
        void DrawGains()
        {
            float hold = 13 * UiKit.Q, fly = 17 * UiKit.Q;
            var dst = new Vector2(440, 14);
            for (int i = gains.Count - 1; i >= 0; i--)
            {
                var g = gains[i]; float a = now - g.t0;
                if (a >= hold + fly) { pendingPts -= g.pts; gains.RemoveAt(i); landAt = now; Cue("placar_tique"); continue; }
                Vector2 p; float sc = 1;
                var s0 = g.p0 + Vector2.down * 8;
                if (a < hold || UiKit.ReduceMotion) { p = s0; sc = UiKit.PopScale(a, 1.25f); if (UiKit.ReduceMotion && a > hold) continue; }
                else
                {
                    float k = UiKit.Entra((a - hold) / fly);
                    var mid = (s0 + dst) * 0.5f + Vector2.down * 40;
                    Vector2 Bz(float t) => (1 - t) * (1 - t) * s0 + 2 * (1 - t) * t * mid + t * t * dst;
                    p = Bz(k);
                    for (int t = 1; t <= 3; t++) { var q = Bz(Mathf.Max(0, k - t * 0.08f)); UiKit.Gem(cv, Mathf.RoundToInt(q.x), Mathf.RoundToInt(q.y), 2, true); }
                }
                var gt = UiKit.G(BitmapFont.Jogo13, "+" + g.pts, cBranco, 1, cTinta, 1, 1);
                UiKit.GDraw(cv, gt, Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y) - gt.capH / 2, TextAlign.Center, sc);
            }
        }

        // ------------------------------------------------------------ CUE UNICO (playtest 1, P3-P6; REF_CUES.md)
        // Alvo parado (aro creme r 30) + aro de aproximacao que fecha em 1-2 batidas pelo RELOGIO DA MUSICA, centrado no alvo
        // (obstaculo na corrida, Tonho no foco/roda). AGORA = janela RASPOU: aro grosso trocando de cor a 12 qps (as 8 fitas sem o
        // creme: matizes de brilho parecido, area pequena, XAG 118), raios de bandeirinha, "JA!". Cauda ate o fim da janela
        // tardia. Acerto estoura em espelhos; erro fica cinza e cai. REDUZIR FLASHES: ouro fixo, sem raios.
        const int CueR = 27;
        static readonly Color32[] Fitas = { HudStyle.Q("#C21E3A"), HudStyle.Q("#F2B822"), HudStyle.Q("#138A4A"), HudStyle.Q("#2457D6"), HudStyle.Q("#E8409A"), HudStyle.Q("#FF7A1A"), HudStyle.Q("#6FA8FF") };
        readonly HashSet<long> cueSeen = new(), cueNow = new();

        double WinBeats(bool focus)
        {
            double w = (focus ? JudgeWindows.Focus : JudgeWindows.Default).raspou;
            if (GameOptions.Facil || (cond != null && cond.Latency.brincante)) w *= 2;   // FACIL = espelho do BRINCANTE: janelas x2
            return w / Math.Max(0.2, spb);
        }

        // a contagem presa na borda de cima do aro: plaquinha de tinta em cima da linha do alvo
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

        // a tecla do cue: chip ESPACO (Pixelify 13) ou as setas do Kenney (16 px); centro em (x, y)
        void CueKey(string act, int x, int y, bool pressed, bool lit = false)
        {
            if (act == "L" || act == "R") { var k = UiKit.KKey(act == "L" ? "left" : "right", pressed); if (k != null) cv.BlitC(k, x, y); else cv.BlitC(UiIcons.ArrowKey(act[0], pressed), x, y); }
            else if (act == "dir" || act == "dirAny")
            {
                var l = UiKit.KKey("left", pressed); var r = UiKit.KKey("right", pressed);
                if (l != null && r != null) { cv.BlitC(l, x - 9, y); cv.BlitC(r, x + 9, y); }
                else { cv.BlitC(UiIcons.ArrowKey('L', pressed), x - 11, y); cv.BlitC(UiIcons.ArrowKey('R', pressed), x + 11, y); }
            }
            else cv.BlitC(UiKit.Chip(UiIcons.Espaco, pressed), x, y);
        }

        // posicao da tecla: no centro do aro, ou embaixo dele quando o alvo e o Tonho (nao tampa o personagem); se nao couber, em cima
        Vector2Int ChipPos(Vector2Int c, bool onTonho)
        {
            if (!onTonho) return c;
            int below = c.y + CueR + 13;
            return below + 10 < 180 ? new Vector2Int(c.x, below) : new Vector2Int(c.x, c.y - CueR - 13);
        }
        bool cueOnTonho;

        /// <summary>
        /// Desenha o cue. res: 0 = vivo, 1 = acerto, 2 = erro (resAge = segundos desde o resultado). lead em batidas (1..2).
        /// </summary>
        void DrawCue(Vector2Int c, double hitSb, string act, bool hold, int res, float resAge, string verb, bool focusWin, double lead = 2.0)
        {   // SPEC §7: alvo creme 2 px (r 27) NO objeto + aro de aproximacao ciano 3 px que fecha de r 57 em tempo de musica;
            // AGORA: aro branco 3 px + 12 raios ouro, a tecla afunda; acerto: estoura em 4 espelhos; erro: cinza encolhe ate 0 em 6q
            bool rm = UiKit.ReduceMotion, rf = GameOptions.ReduceFlash;
            var kp = ChipPos(c, cueOnTonho);
            if (res == 1)
            {
                if (resAge > 0.35f) return;
                if (resAge < 4 * UiKit.Q)
                {
                    UiKit.InkRing(cv, c.x, c.y, CueR + 2, 3, rf ? HudStyle.Brilho : cBranco);
                    for (int k = 0; k < 12; k++) { float an = k / 12f * Mathf.PI * 2; cv.Line(c.x + Mathf.RoundToInt((CueR + 5) * Mathf.Cos(an)), c.y + Mathf.RoundToInt((CueR + 5) * Mathf.Sin(an)), c.x + Mathf.RoundToInt((CueR + 11) * Mathf.Cos(an)), c.y + Mathf.RoundToInt((CueR + 11) * Mathf.Sin(an)), cExc, 2); }
                }
                var sp = UiKit.Fx("hit-spark-16", Mathf.FloorToInt(resAge * UiKit.FxFps("hit-spark-16")));
                float rr = CueR + (rm ? 0 : resAge * 60);
                for (int k = 0; k < 4; k++)
                {
                    float an = (k + 0.5f) / 4f * Mathf.PI * 2; int gx = c.x + Mathf.RoundToInt(rr * Mathf.Cos(an)), gy = c.y + Mathf.RoundToInt(rr * Mathf.Sin(an));
                    UiKit.Gem(cv, gx, gy, 3, true);
                    if (sp != null && !rf) cv.BlitFx(sp, gx, gy);
                }
                CueKey(act, kp.x, kp.y, true);
                return;
            }
            if (res == 2)
            {
                if (resAge > 6 * UiKit.Q + 0.3f) return;
                float r0 = rm ? CueR : CueR * (1 - Mathf.Clamp01(resAge / (6 * UiKit.Q)));
                if (r0 > 1) UiKit.InkRing(cv, c.x, c.y, r0, 2, cErr);
                CueKey(act, kp.x, kp.y + (rm ? 0 : 2), false);
                if (verb != null) UiKit.GText(cv, BitmapFont.Jogo11, verb, c.x, c.y + CueR + 8, cErr, TextAlign.Center);   // CEDO / TARDE
                return;
            }
            double t = sb - hitSb, win = WinBeats(focusWin);
            if (t < -lead || t > win) return;
            long key = CueKeyOf(hitSb);
            if (cueSeen.Add(key) && cueSeen.Count > 400) cueSeen.Clear();
            var col = hold ? HudStyle.Segurar : cCue;
            if (t < -win)
            {   // aproximacao: linear em tempo de musica, sem fade
                float k = (float)(-t / lead);
                int r = CueR + Mathf.RoundToInt(30 * k);
                UiKit.InkRing(cv, c.x, c.y, CueR, 2, cCreme);
                UiKit.InkRing(cv, c.x, c.y, r, 3, col);
                CueKey(act, kp.x, kp.y, false);
            }
            else
            {   // AGORA (e a cauda ate o fim da janela tardia)
                if (t >= 0 && cueNow.Add(key)) { Cue("agora"); if (cueNow.Count > 400) cueNow.Clear(); }
                float nowAge = (float)((t + win) * spb);
                UiKit.InkRing(cv, c.x, c.y, CueR + 2, 3, rf ? HudStyle.Brilho : cBranco);
                UiKit.Annulus(cv, c.x, c.y, CueR - 2, 2, col);
                if (!rm || nowAge < 4 * UiKit.Q)
                    for (int k = 0; k < 12; k++) { float an = k / 12f * Mathf.PI * 2; cv.Line(c.x + Mathf.RoundToInt((CueR + 5) * Mathf.Cos(an)), c.y + Mathf.RoundToInt((CueR + 5) * Mathf.Sin(an)), c.x + Mathf.RoundToInt((CueR + 11) * Mathf.Cos(an)), c.y + Mathf.RoundToInt((CueR + 11) * Mathf.Sin(an)), cExc, 2); }
                CueKey(act, kp.x, kp.y, t >= 0 && t * spb < 4 * UiKit.Q, true);
            }
            if (verb != null) UiKit.GText(cv, BitmapFont.Jogo11, verb, kp.x, kp.y + (cueOnTonho ? 11 : CueR + 8), cCreme, TextAlign.Center);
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
            UiKit.Tri(cv, px - 5, by, px + 5, by, Mathf.Clamp(callAnchor.x, 4, W - 4), tipY, UiKit.ArcCiano, true);
            cv.Rect(x - 1, y - 1, w + 2, h + 2, HudStyle.Tinta); cv.Rect(x, y, w, h, UiKit.ArcCiano); cv.Rect(x + 2, y + 2, w - 4, h - 4, UiKit.ArcNoite);
            for (int i = 0; i < callLines.Length; i++) T(callLines[i], x + 9, y + 6 + i * 15, i == 0 ? UiKit.ArcAmarelo : HudStyle.Branco);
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
