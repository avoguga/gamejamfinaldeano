using System.Collections.Generic;
using LevantaBoi.Core;
using LevantaBoi.Rhythm;
using UnityEngine;
using UnityEngine.UI;

namespace LevantaBoi.UI
{
    /// <summary>
    /// HUD da fatia em uGUI (fonte legada, sem TMP): pontos/multiplicador/folego, legenda, cartela de titulo,
    /// fade, flash de corte, pops no mundo, prompts do QTE (anel que fecha no tempo), seta do duelo e resultado.
    /// So escuta o GameEventsSO e le o StageContext: nao conhece o Gameplay.
    /// </summary>
    public sealed class Hud : MonoBehaviour
    {
        public GameEventsSO events;
        public Camera worldCamera;
        public Font font;

        Canvas canvas; RectTransform root;
        Text score, mult, caption, title, results, hint, stageTxt, arrow;
        Image fade, flash; readonly List<Image> folego = new();
        float fadeA, fadeTarget, fadeSpeed = 2, flashA, captionT, titleT;
        readonly List<(Text t, Vector3 pos, float t0)> pops = new();
        readonly List<(RectTransform ring, Text lbl, double b, float hold, string act)> prompts = new();
        RectTransform qteBar; Text qteTitle;
        double arrowHitSb = double.NaN; string arrowAct;
        SongConductor cond; StageContext stage;

        static readonly Color Creme = LBMath.Hex("#F2E2C4"), Ouro = LBMath.Hex("#FFC233"), Tinta = LBMath.Hex("#0E0B1F"), Rosa = LBMath.Hex("#E8879C");

        void Awake()
        {
            if (!font) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            canvas = gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 50;
            var sc = gameObject.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(960, 540); sc.matchWidthOrHeight = 1;
            root = (RectTransform)transform;
            score = MakeText("Pontos", new Vector2(0, 1), new Vector2(24, -16), 30, TextAnchor.UpperLeft, Creme);
            mult = MakeText("Mult", new Vector2(0, 1), new Vector2(24, -52), 22, TextAnchor.UpperLeft, Ouro);
            for (int i = 0; i < 3; i++) { var im = MakeImage("Folego" + i, new Vector2(1, 1), new Vector2(-30 - i * 30, -26), new Vector2(22, 22), LBMath.Hex("#D7263D")); folego.Add(im); }
            caption = MakeText("Legenda", new Vector2(0.5f, 1), new Vector2(0, -60), 34, TextAnchor.UpperCenter, Creme);
            stageTxt = MakeText("Etapa", new Vector2(0.5f, 1), new Vector2(0, -104), 20, TextAnchor.UpperCenter, Ouro);
            arrow = MakeText("Seta", new Vector2(0.5f, 0.5f), new Vector2(0, -120), 72, TextAnchor.MiddleCenter, Color.white);
            hint = MakeText("Dica", new Vector2(0.5f, 0), new Vector2(0, 14), 15, TextAnchor.LowerCenter, new Color(1, 1, 1, 0.55f));
            hint.text = "ESPACO ou J: botao contextual  ·  setas ou A/D: direcao  ·  S: pular p/ Roda  ·  F9 piloto  ·  [ ] atraso  ·  B brincante";
            qteBar = new GameObject("QTE", typeof(RectTransform)).GetComponent<RectTransform>(); qteBar.SetParent(root, false);
            qteBar.anchorMin = qteBar.anchorMax = new Vector2(0.5f, 0.32f); qteBar.sizeDelta = new Vector2(600, 120);
            qteTitle = MakeText("QTE_Titulo", new Vector2(0.5f, 0.5f), new Vector2(0, 80), 40, TextAnchor.MiddleCenter, Ouro, qteBar);
            qteBar.gameObject.SetActive(false);
            fade = MakeImage("Fade", Vector2.zero, Vector2.zero, Vector2.zero, Tinta); Stretch(fade.rectTransform);
            flash = MakeImage("Flash", Vector2.zero, Vector2.zero, Vector2.zero, Color.white); Stretch(flash.rectTransform);
            title = MakeText("Titulo", new Vector2(0.5f, 0.5f), new Vector2(0, 40), 64, TextAnchor.MiddleCenter, Creme);
            results = MakeText("Resultado", new Vector2(0.5f, 0.5f), Vector2.zero, 34, TextAnchor.MiddleCenter, Creme);
            fade.color = new Color(Tinta.r, Tinta.g, Tinta.b, 0); flash.color = new Color(1, 1, 1, 0);
        }

        void OnEnable()
        {
            if (!events) return;
            events.ScoreChanged += OnScore; events.Caption += OnCaption; events.TitleCard += OnTitle; events.Fade += OnFade; events.CutFlash += OnFlash;
            events.Pop += OnPop; events.Results += OnResults; events.FocusEnter += OnFocusEnter; events.FocusPrompt += OnPrompt; events.FocusJudge += OnFocusJudge;
            events.FocusExit += OnFocusExit; events.Fight += OnFight; events.FightJudge += OnFightJudge; events.CpRewind += OnRewind; events.RunObstacleWarn += OnWarn;
        }

        void OnDisable()
        {
            if (!events) return;
            events.ScoreChanged -= OnScore; events.Caption -= OnCaption; events.TitleCard -= OnTitle; events.Fade -= OnFade; events.CutFlash -= OnFlash;
            events.Pop -= OnPop; events.Results -= OnResults; events.FocusEnter -= OnFocusEnter; events.FocusPrompt -= OnPrompt; events.FocusJudge -= OnFocusJudge;
            events.FocusExit -= OnFocusExit; events.Fight -= OnFight; events.FightJudge -= OnFightJudge; events.CpRewind -= OnRewind; events.RunObstacleWarn -= OnWarn;
        }

        // ------------------------------------------------------------ construcao
        Text MakeText(string name, Vector2 anchor, Vector2 pos, int size, TextAnchor align, Color col, RectTransform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform)); var rt = go.GetComponent<RectTransform>(); rt.SetParent(parent ? parent : root, false);
            rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(anchor.x, anchor.y); rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(900, size * 4);
            if (align == TextAnchor.MiddleCenter) rt.pivot = new Vector2(0.5f, 0.5f);
            var t = go.AddComponent<Text>(); t.font = font; t.fontSize = size; t.alignment = align; t.color = col; t.raycastTarget = false; t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            var sh = go.AddComponent<Outline>(); sh.effectColor = new Color(Tinta.r, Tinta.g, Tinta.b, 0.9f); sh.effectDistance = new Vector2(2, -2);
            return t;
        }

        Image MakeImage(string name, Vector2 anchor, Vector2 pos, Vector2 size, Color col, RectTransform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform)); var rt = go.GetComponent<RectTransform>(); rt.SetParent(parent ? parent : root, false);
            rt.anchorMin = rt.anchorMax = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
            var im = go.AddComponent<Image>(); im.color = col; im.raycastTarget = false; return im;
        }

        static void Stretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }

        // ------------------------------------------------------------ eventos
        void OnScore(ScoreEvent e)
        {
            score.text = e.score.ToString("N0").Replace(',', '.');
            mult.text = e.mult > 1 ? $"x{e.mult}  corrente {e.chain}" : e.chain > 0 ? $"corrente {e.chain}" : "";
            for (int i = 0; i < folego.Count; i++) folego[i].color = i < e.folego ? LBMath.Hex("#D7263D") : new Color(0.2f, 0.18f, 0.3f, 0.6f);
        }

        void OnCaption(string s) { caption.text = s; captionT = 1.8f; }
        void OnTitle(string s, float sec) { title.text = s; titleT = sec; }
        void OnFade(float target, float sec) { fadeTarget = target; fadeSpeed = sec <= 0 ? 999 : Mathf.Abs(target - fadeA) / sec; }
        void OnFlash(float sec) { flashA = 0.55f; }
        void OnResults(string s) { results.text = s; title.text = ""; }

        void OnPop(string text, Vector3 pos, Color col)
        {
            var t = MakeText("Pop", new Vector2(0.5f, 0.5f), Vector2.zero, 26, TextAnchor.MiddleCenter, col);
            t.text = text; pops.Add((t, pos, Time.unscaledTime));
        }

        void OnWarn(ObstacleWarnEvent e)
        {
            string s = e.kind switch { "varal" or "platibanda" or "banco" => "PULA!", "masc" => "GOLPE!", _ => null };
            if (s != null) { arrow.text = s; arrow.fontSize = 44; arrowHitSb = e.hitSb; arrowAct = "warn"; }
        }

        void OnFocusEnter(FocusEvent e)
        {
            qteBar.gameObject.SetActive(true); qteTitle.text = string.IsNullOrEmpty(e.title) ? "" : e.title;
            foreach (var p in prompts) { Destroy(p.ring.gameObject); Destroy(p.lbl.gameObject); }
            prompts.Clear();
        }

        void OnPrompt(PromptEvent e)
        {
            int n = prompts.Count;
            var ring = MakeImage("Anel", new Vector2(0.5f, 0.5f), new Vector2(-150 + n * 100, 0), new Vector2(150, 150), new Color(1, 1, 1, 0.3f), qteBar).rectTransform;
            var lbl = MakeText("Botao", new Vector2(0.5f, 0.5f), new Vector2(-150 + n * 100, 0), 40, TextAnchor.MiddleCenter, Creme, qteBar);
            lbl.text = e.act switch { "L" => "<", "R" => ">", "dir" => "<>", _ => e.hold > 0 ? "J~" : "J" };
            prompts.Add((ring, lbl, e.promptSb, e.hold, e.act));
        }

        void OnFocusJudge(JudgeEvent e)
        {
            if (e.index < 0 || e.index >= prompts.Count) return;
            var p = prompts[e.index];
            p.lbl.color = e.j == Judgement.Miss ? Rosa : e.j == Judgement.Espelho ? Color.white : Ouro;
            p.lbl.text = JudgementText.Name(e.j);
            p.lbl.fontSize = 20;
            p.ring.gameObject.SetActive(false);
        }

        void OnFocusExit(FocusEvent e) => qteBar.gameObject.SetActive(false);

        void OnRewind(CheckpointEvent e) { arrow.text = ""; qteBar.gameObject.SetActive(false); }

        void OnFight(FightEvent e)
        {
            if (e.kind == "stage") { stageTxt.text = e.stage == "chama" ? "O BOI CHAMA..." : e.stage == "responde" ? "RESPONDE!" : e.stage == "floreia" ? "FLOREIA!" : e.stage == "pose" ? "POSE!" : e.name; }
            else if (e.kind == "telegraph")
            {
                arrow.fontSize = 72;
                arrow.text = e.act == "dir" ? (e.dir == "L" ? "<<" : ">>") : e.act == "dirAny" ? "< >" : e.move == "rodada" ? "SEGURA J" : "J";
                arrowHitSb = e.hitSb; arrowAct = e.act;
            }
        }

        void OnFightJudge(JudgeEvent e) { arrow.text = ""; arrowHitSb = double.NaN; }

        // ------------------------------------------------------------ quadro a quadro
        void Update()
        {
            cond ??= Services.Get<SongConductor>(); stage ??= Services.Get<StageContext>();
            if (!worldCamera) worldCamera = Camera.main;
            float dt = Time.unscaledDeltaTime;
            fadeA = Mathf.MoveTowards(fadeA, fadeTarget, fadeSpeed * dt);
            fade.color = new Color(Tinta.r, Tinta.g, Tinta.b, fadeA);
            flashA = Mathf.MoveTowards(flashA, 0, dt / 0.15f * 0.55f); flash.color = new Color(1, 1, 1, flashA);
            captionT -= dt; caption.color = new Color(Creme.r, Creme.g, Creme.b, Mathf.Clamp01(captionT * 2));
            titleT -= dt; title.color = new Color(Creme.r, Creme.g, Creme.b, Mathf.Clamp01(titleT * 2));
            double sb = cond && cond.Playing ? cond.Sb : 0;
            if (!double.IsNaN(arrowHitSb))
            {
                float k = (float)(arrowHitSb - sb);
                arrow.transform.localScale = Vector3.one * (1 + Mathf.Clamp01(k) * 0.5f);
                if (k < -0.6f) { arrow.text = ""; arrowHitSb = double.NaN; }
            }
            foreach (var p in prompts)
            {
                if (!p.ring.gameObject.activeSelf) continue;
                float k = Mathf.Clamp01((float)(p.b - sb) / 1.0f);
                p.ring.sizeDelta = Vector2.one * Mathf.Lerp(60, 170, k);
                p.ring.GetComponent<Image>().color = new Color(1, 1, 1, k < 0.08f ? 0.9f : 0.3f);
            }
            if (stage != null && !stage.inFight) stageTxt.text = "";
            for (int i = pops.Count - 1; i >= 0; i--)
            {
                var (t, pos, t0) = pops[i]; float age = Time.unscaledTime - t0;
                if (age > 0.9f || !worldCamera) { Destroy(t.gameObject); pops.RemoveAt(i); continue; }
                var vp = worldCamera.WorldToViewportPoint(pos + Vector3.up * age * 0.8f);
                if (vp.z < 0) { t.enabled = false; continue; }
                t.enabled = true;
                var size = root.rect.size; float aspect = 16f / 9f, w = Mathf.Min(size.x, size.y * aspect), h = w / aspect;
                t.rectTransform.anchoredPosition = new Vector2((vp.x - 0.5f) * w, (vp.y - 0.5f) * h);
                var c = t.color; c.a = 1 - Mathf.Clamp01((age - 0.6f) / 0.3f); t.color = c;
                t.transform.localScale = Vector3.one * (age < 0.08f ? 1.3f : 1f);
            }
        }
    }
}
