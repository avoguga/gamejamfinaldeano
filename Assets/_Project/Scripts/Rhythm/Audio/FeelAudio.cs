using System;
using System.Collections.Generic;
using LevantaBoi.Core;
using UnityEngine;
using UnityEngine.Audio;

namespace LevantaBoi.Rhythm
{
    /// <summary>
    /// Envelope do filtro passa-baixa da musica (puro, testavel): cada forma pede um corte (Hz) no tempo dsp; vale o menor.
    /// Interpolacao em escala log de frequencia. 22000 = aberto.
    /// </summary>
    public sealed class FeelFilterEnvelope
    {
        public const float Open = 22000f;
        struct Shape { public double t0, t1, t2, t3; public float f0, f1, f2; }   // t0..t1: f0->f1; t1..t2: segura f1; t2..t3: f1->f2 (depois: aberto)
        readonly List<Shape> shapes = new();

        static float LogLerp(float a, float b, double u) { u = u < 0 ? 0 : u > 1 ? 1 : u; return (float)Math.Exp(Math.Log(a) + (Math.Log(b) - Math.Log(a)) * u); }

        /// <summary>Baque do erro: fecha ate 'cut' em 'att' s, solta em 'rel' s.</summary>
        public void Thud(double dsp, float cut, double att, double rel) => shapes.Add(new Shape { t0 = dsp, t1 = dsp + att, t2 = dsp + att, t3 = dsp + att + rel, f0 = Open, f1 = cut, f2 = Open });
        /// <summary>Abertura (FEVER on): comeca em 'from' e abre ate o tempo 'drop'.</summary>
        public void OpenTo(double dsp, double drop, float from) => shapes.Add(new Shape { t0 = dsp, t1 = dsp, t2 = dsp, t3 = Math.Max(drop, dsp + 0.05), f0 = from, f1 = from, f2 = Open });
        /// <summary>Queda (FEVER off): de aberto ate 'to' em 'fall' s, depois reabre em 'reopen' s.</summary>
        public void Fall(double dsp, float to, double fall, double reopen) => shapes.Add(new Shape { t0 = dsp, t1 = dsp + fall, t2 = dsp + fall, t3 = dsp + fall + reopen, f0 = Open, f1 = to, f2 = Open });

        public float Cutoff(double now)
        {
            float c = Open;
            for (int i = shapes.Count - 1; i >= 0; i--)
            {
                var s = shapes[i];
                if (now >= s.t3) { shapes.RemoveAt(i); continue; }
                if (now < s.t0) continue;
                float f = now < s.t1 ? LogLerp(s.f0, s.f1, (now - s.t0) / Math.Max(1e-6, s.t1 - s.t0)) : now < s.t2 ? s.f1 : LogLerp(s.f1, s.f2, (now - s.t2) / Math.Max(1e-6, s.t3 - s.t2));
                if (f < c) c = f;
            }
            return c;
        }
        public bool Active => shapes.Count > 0;
        public void Clear() => shapes.Clear();

        /// <summary>WebGL (sem filtros de audio): o corte vira ganho. 22 kHz = 1; 800 Hz ~ 0,5 (-6 dB); nunca abaixo de 0,4.</summary>
        public static float WebMul(float cutoff)
        {
            if (cutoff >= Open) return 1f;
            float u = Mathf.Clamp01((Mathf.Log(cutoff) - Mathf.Log(300f)) / (Mathf.Log(Open) - Mathf.Log(300f)));
            return Mathf.Lerp(0.4f, 1f, u);
        }
    }

    /// <summary>
    /// Sons de "juice" (pedido do JUICE, dono AUDIO). Nada aqui mexe no relogio da musica nem nas janelas de acerto:
    /// tudo toca no dsp do evento (ou ja, se passou). 1) baque do erro (passa-baixa na musica + "tum" grave);
    /// 2) varredura do FEVER (abre ate o drop / mergulho no aviso / queda no fim); 3) o povo vibra (pequeno/medio/grande);
    /// 4) brilho do ESPELHO (triangulo -18 dB); 5) ResultsTick/ResultsStamp (chamados pela UI de resultados).
    /// Desktop: AudioLowPassFilter em cada stem (desligado quando aberto). WebGL: queda de volume via HitDuck.MusicMul.
    /// </summary>
    public sealed class FeelAudio : MonoBehaviour
    {
        public SongConductor conductor;
        public GameEventsSO events;
        public SfxBankSO bank;
        public HitDuck duck;
        public AudioMixerGroup sfxGroup, povoGroup, uiGroup;
        [Range(0, 2)] public float volume = 1f;

        public enum Swell { Small, Medium, Big }
        public struct Layer { public string id; public double offset; public float vol, pitch; }

        public readonly FeelFilterEnvelope filter = new();
        static FeelAudio inst;

        // ------------------------------------------------------------ planos (puros, testados)
        /// <summary>O povo vibra. has(id) = o banco tem o WAV; sem aplauso/ee/ee_forte cai em palmas + ee_fraco.</summary>
        public static List<Layer> CheerPlan(Swell s, Func<string, bool> has)
        {
            var L = new List<Layer>();
            bool ap = has("aplauso"), ee = has("ee"), eeF = has("ee_forte");
            switch (s)
            {
                case Swell.Small:
                    L.Add(new Layer { id = "ee_fraco", vol = 0.45f, pitch = 1 });
                    L.Add(new Layer { id = "palma", offset = 0.011, vol = 0.25f, pitch = 0.97f });
                    L.Add(new Layer { id = "palma", offset = 0.029, vol = 0.2f, pitch = 1.04f });
                    break;
                case Swell.Medium:
                    L.Add(new Layer { id = ee ? "ee" : "ee_fraco", vol = ee ? 0.6f : 0.75f, pitch = 1 });
                    if (ap) L.Add(new Layer { id = "aplauso", offset = 0.02, vol = 0.3f, pitch = 1 });
                    else for (int i = 0; i < 4; i++) L.Add(new Layer { id = "palma", offset = 0.01 + i * 0.023, vol = 0.22f, pitch = 0.94f + i * 0.04f });
                    break;
                default:
                    L.Add(new Layer { id = eeF ? "ee_forte" : ee ? "ee" : "ee_fraco", vol = eeF ? 0.8f : 0.9f, pitch = 1 });
                    if (ap) L.Add(new Layer { id = "aplauso", offset = 0.02, vol = 0.55f, pitch = 1 });
                    else for (int i = 0; i < 6; i++) L.Add(new Layer { id = "palma", offset = 0.01 + i * 0.019, vol = 0.28f, pitch = 0.92f + i * 0.035f });
                    L.Add(new Layer { id = "ee_fraco", offset = 0.32, vol = 0.4f, pitch = 1.06f });
                    break;
            }
            return L;
        }

        /// <summary>Baque do erro: forte = dano (RunHit).</summary>
        public static List<Layer> ThudPlan(bool strong)
        {
            var L = new List<Layer> { new Layer { id = "tum", vol = strong ? 0.5f : 0.35f, pitch = strong ? 0.7f : 0.8f } };
            if (strong) L.Add(new Layer { id = "zab", offset = 0.004, vol = 0.3f, pitch = 0.6f });
            return L;
        }

        /// <summary>PLAYTEST_1 P6: aviso sonoro "2, 1, JA". beats = posicao relativa ao toque (-2, -1, 0).
        /// pair = o par subindo (gongue grave/agudo, +3 semitons) nas batidas -2 e -1; now = o "ja" (triangulo suave) no toque.</summary>
        public struct Cue { public double beat; public string id; public float vol, pitch; }
        public static List<Cue> CuePlan(bool pair, bool now)
        {
            var L = new List<Cue>();
            if (pair) { L.Add(new Cue { beat = -2, id = "gongue", vol = 0.22f, pitch = 1f }); L.Add(new Cue { beat = -1, id = "gongue", vol = 0.28f, pitch = 1.1892f }); }
            if (now) L.Add(new Cue { beat = 0, id = "triangulo", vol = 0.2f, pitch = 1.26f });
            return L;
        }
        /// <summary>O "ja" so nas primeiras N vezes de cada verbo (fase de tutorial); depois some para nao brigar com o som do toque.</summary>
        public const int NowTicksPerVerb = 3;
        readonly Dictionary<string, int> verbSeen = new();
        public bool TakeNowTick(string verb) { verbSeen.TryGetValue(verb, out int n); verbSeen[verb] = n + 1; return n < NowTicksPerVerb; }

        /// <summary>Alvo da abertura do FEVER: o MESMO tempo 1 do apito + alfaiaUnissono do GameDirector (Quantizer.NextBar(sb + 0,05)).</summary>
        public static double DropSb(double sbNow) => Quantizer.NextBar(sbNow + 0.05);

        // ------------------------------------------------------------ API para a UI de resultados (JUICE)
        double lastTick = -1;
        /// <summary>Um passo do contador rolando (pitch sobe devagar, no maximo 1 a cada 40 ms).</summary>
        public static void ResultsTick(int step)
        {
            if (!inst) return; double now = AudioSettings.dspTime; if (now - inst.lastTick < 0.04) return; inst.lastTick = now;
            inst.Play("cal_toque", now + 0.005, 0.5f, 1f + Mathf.Min(step, 24) * 0.02f, inst.uiGroup);
        }
        /// <summary>Uma estrela acesa (sino, subindo uma terca por estrela).</summary>
        public static void ResultsStar(int index)
        {
            if (!inst) return; double now = AudioSettings.dspTime + 0.005;
            float p = Mathf.Pow(2f, Mathf.Min(index, 4) * 4f / 12f);
            inst.Play("sino", now, 0.45f, p, inst.uiGroup); inst.Play("triangulo", now + 0.002, 0.15f, 1.5f * p, inst.uiGroup);
        }
        /// <summary>O carimbo da nota final.</summary>
        public static void ResultsStamp()
        {
            if (!inst) return; double now = AudioSettings.dspTime + 0.005;
            inst.Play("cal_zab_forte", now, 0.9f, 0.85f, inst.uiGroup); inst.Play("prato", now + 0.003, 0.25f, 1f, inst.uiGroup);
        }

        /// <summary>Um som do HUD (SPEC_UI_GAME §11, Hud.UiCue): o plano por id (puro, testado). Id desconhecido = nada.
        /// "medalha:N" / "medalha_mini:N" = nivel 0..3 (B, P, O, Pl). Julgamentos comuns NAO tem som de UI (regra do spec).</summary>
        public static List<Layer> UiPlan(string id, int count = 0)
        {
            var L = new List<Layer>(); if (string.IsNullOrEmpty(id)) return L;
            string key = id; int lv = 0; int c = id.IndexOf(':');
            if (c > 0) { key = id.Substring(0, c); int.TryParse(id.Substring(c + 1), out lv); }
            float up = Mathf.Pow(2f, Mathf.Clamp(lv, 0, 3) * 4f / 12f);   // B->P->O->Pl sobe uma terca maior por nivel
            switch (key)
            {
                case "placar_tique": L.Add(new Layer { id = "cal_toque", vol = 0.28f, pitch = Mathf.Pow(2f, Mathf.Min(count / 8, 12) / 12f) }); break;
                case "combo_marco": L.Add(new Layer { id = "apito", vol = 0.35f, pitch = 1f }); break;
                case "medalha": L.Add(new Layer { id = "sino", vol = 0.5f, pitch = up }); L.Add(new Layer { id = "gongue", offset = 0.002, vol = 0.25f, pitch = 1.5f * up }); break;
                case "medalha_mini": L.Add(new Layer { id = "sino", vol = 0.3f, pitch = 1.5f * up }); break;
                case "ui_mover": L.Add(new Layer { id = "ganza", vol = 0.25f, pitch = 1.3f }); break;
                case "ui_confirmar": L.Add(new Layer { id = "zab", vol = 0.55f, pitch = 1.1f }); L.Add(new Layer { id = "triangulo", offset = 0.003, vol = 0.18f, pitch = 1.26f }); break;
                case "ui_voltar": L.Add(new Layer { id = "zab", vol = 0.45f, pitch = 0.8f }); break;
                case "ui_wipe": L.Add(new Layer { id = "chocalho", vol = 0.3f, pitch = 0.7f }); break;
                case "vai": L.Add(new Layer { id = "apito", vol = 0.45f, pitch = 1f }); L.Add(new Layer { id = "apito", offset = 0.12, vol = 0.45f, pitch = 1.06f }); break;
                case "carimbo_leve": L.Add(new Layer { id = "cal_zab", vol = 0.5f, pitch = 0.9f }); break;
                case "recorde_fanfarra":   // provisorio (o pifano de verdade vem com o remix): arpejo de sino I-III-V-VIII + triangulo
                    for (int i = 0; i < 4; i++) L.Add(new Layer { id = "sino", offset = i * 0.16, vol = 0.45f, pitch = Mathf.Pow(2f, new[] { 0, 4, 7, 12 }[i] / 12f) });
                    L.Add(new Layer { id = "triangulo", offset = 0.48, vol = 0.2f, pitch = 1.5f }); break;
            }
            return L;
        }

        int scoreTicks; double lastScoreTick = -9, lastRewind = -9; int resTicks;
        /// <summary>Entrada unica do Hud.UiCue (o FeelDirector do JUICE repassa TODOS os ids: Rhythm nao enxerga a UI).
        /// tique/estrela/carimbo, rebobina e fever_* tem caminho proprio; agora* e do JUICE (ignorado aqui).</summary>
        public static void UiCue(string id)
        {
            if (!inst || string.IsNullOrEmpty(id)) return;
            double now = AudioSettings.dspTime;
            int c = id.IndexOf(':'); string key = c > 0 ? id.Substring(0, c) : id;
            switch (key)
            {
                case "tique": ResultsTick(inst.resTicks++); return;
                case "estrela": { int lv = 0; if (c > 0) int.TryParse(id.Substring(c + 1), out lv); ResultsStar(lv); return; }
                case "carimbo": inst.resTicks = 0; ResultsStamp(); return;
                case "rebobina": if (now - inst.lastRewind > 0.5) inst.Rewind(); return;   // o CpRewind pode ter tocado agora
                case "fever_entra": case "fever_sai": return;   // ja cobertos pelo evento Fever (cheer + varredura + apito do GameDirector)
                case "placar_tique": if (now - inst.lastScoreTick > 1.0) inst.scoreTicks = 0; inst.lastScoreTick = now; if (now - inst.lastTick < 0.03) return; inst.lastTick = now; break;
            }
            var plan = UiPlan(id, inst.scoreTicks); if (key == "placar_tique") inst.scoreTicks++;
            double t = now + 0.005;
            if (key == "vai" && inst.conductor && inst.conductor.Timeline != null) { double b = inst.conductor.DspOfSb(Quantizer.NextBar(inst.conductor.Sb + 0.05)); if (b > t) t = b; }   // no tempo 1
            foreach (var l in plan) inst.Play(l.id, t + l.offset, l.vol, l.pitch, inst.uiGroup);
        }

        // ------------------------------------------------------------ eventos (GameDirector.Awake limpa os eventos: assina no Start)
        bool hooked;
        void OnEnable() { inst = this; Hook(true); }
        void OnDisable() { Hook(false); filter.Clear(); ApplyCutoff(FeelFilterEnvelope.Open); if (inst == this) inst = null; }
        internal void Hook(bool on)
        {
            if (events == null || hooked == on) return;
            hooked = on;
            if (on)
            {
                events.RunMiss += OnRunMiss; events.RunHit += OnRunHit; events.FightJudge += OnJudge; events.FocusJudge += OnJudge; events.RunCollect += OnCollect;
                events.Fever += OnFever; events.Reward += OnReward; events.RunObstacleWarn += OnObstacleWarn; events.FocusPrompt += OnPrompt; events.FocusExit += OnFocusExit; events.Fight += OnFight; events.Finale += OnFinale; events.CpRewind += OnRewind;
            }
            else
            {
                events.RunMiss -= OnRunMiss; events.RunHit -= OnRunHit; events.FightJudge -= OnJudge; events.FocusJudge -= OnJudge; events.RunCollect -= OnCollect;
                events.Fever -= OnFever; events.Reward -= OnReward; events.RunObstacleWarn -= OnObstacleWarn; events.FocusPrompt -= OnPrompt; events.FocusExit -= OnFocusExit; events.Fight -= OnFight; events.Finale -= OnFinale; events.CpRewind -= OnRewind;
            }
        }

        double Now => AudioSettings.dspTime;
        double At(double dsp) { double n = Now; return dsp > n + 0.002 ? dsp : n + 0.005; }
        double NextEighth() { if (conductor == null || conductor.Timeline == null) return Now + 0.005; return At(conductor.NextGridDsp(2)); }

        public void Thud(double dsp, bool strong)
        {
            double t = At(dsp);
            filter.Thud(t, strong ? 500f : 800f, 0.02, strong ? 0.4 : 0.25);
            foreach (var l in ThudPlan(strong)) Play(l.id, t + l.offset, l.vol, l.pitch, sfxGroup);
        }
        public void Cheer(Swell s)
        {
            double t = NextEighth();
            foreach (var l in CheerPlan(s, Has)) Play(l.id, t + l.offset, l.vol, l.pitch, povoGroup ? povoGroup : sfxGroup);
        }

        void OnRunMiss(NoteEvent e) => Thud(e.dsp, false);
        void OnRunHit(HitEvent e) => Thud(e.dsp, true);
        void OnJudge(JudgeEvent e)
        {
            if (e.j == Judgement.Miss) { if (!e.train) Thud(e.dsp, false); return; }
            if (e.j == Judgement.Espelho && !e.wrong) Sparkle(e.dsp);
        }
        void OnCollect(NoteEvent e) { if (e.j == Judgement.Espelho) Sparkle(e.dsp); }
        void Sparkle(double dsp) => Play("triangulo", At(dsp), 0.126f, 1.5f, sfxGroup);   // -18 dB
        void OnFever(FeverEvent e)
        {
            double t = At(e.dsp);
            if (e.kind == "on")
            {
                double drop = conductor != null && conductor.Timeline != null ? conductor.DspOfSb(DropSb(conductor.Sb)) : t + 1;
                filter.OpenTo(t, drop, 1200f); Cheer(Swell.Medium);
            }
            else if (e.kind == "warn")
            {
                double spb = conductor != null && conductor.Timeline != null ? conductor.SpbAt(conductor.Timeline.SbAt(t)) : 0.6;
                filter.Thud(t, 1800f, 0.02, spb);
            }
            else if (e.kind == "off" && e.reason != "roda" && e.reason != "reset") filter.Fall(t, 1200f, 0.5, 0.3);
        }
        void OnReward(string text) { if (text == "LINHA!") Cheer(Swell.Small); }
        void OnFocusExit(FocusEvent e) { if (e.ok) Cheer(Swell.Medium); }
        void OnFight(FightEvent e)
        {
            if (e.kind == "finisher") Cheer(Swell.Big);
            else if (e.kind == "telegraph") Cues(e.hitSb, false, "duelo:" + (e.act ?? e.move));   // o chamado do Boi ja e o "1"
        }
        void OnObstacleWarn(ObstacleWarnEvent e) { if (e.press) Cues(e.hitSb, e.kind != "cesto", "rua:" + e.kind); }
        void OnPrompt(PromptEvent e) => Cues(e.promptSb, false, "foco:" + e.act);   // o sino do foco ja avisa

        /// <summary>Agenda o aviso no grid (DspOfSb): nada toca atrasado (passou = pula).</summary>
        void Cues(double hitSb, bool pair, string verb)
        {
            if (conductor == null || conductor.Timeline == null) return;
            bool now = TakeNowTick(verb); double n = Now + 0.003;
            foreach (var c in CuePlan(pair, now))
            {
                double t = conductor.DspOfSb(hitSb + c.beat); if (t < n) continue;
                Play(c.id, t, c.vol, c.pitch, sfxGroup);
            }
        }
        void OnFinale(FightEvent e) { if (e.kind == "levantada" || e.kind == "mesura") Cheer(Swell.Big); }
        void OnRewind(CheckpointEvent e) { if (pool != null) foreach (var p in pool) if (p) p.Stop(); filter.Clear(); Rewind(); }   // nada agendado no grid velho

        /// <summary>REBOBINAR (estilo Sayonara): "zwiiip" de fita (a propria musica de tras para frente, acelerando, 0,45 s) ja,
        /// e a musica abaixa por baixo dele (-10 dB, volta em ~0,5 s) + passa-baixa curto. Chame tambem de um evento novo de rebobinar.</summary>
        public void Rewind()
        {
            double t = Now + 0.005; lastRewind = Now;
            Play("rebobina", t, 0.9f, 1f, sfxGroup);
            if (Has("ooo")) Play("ooo", t + 0.08, 0.3f, 1f, povoGroup ? povoGroup : sfxGroup);   // o povo: "oooo" junto com a fita
            filter.Thud(t, 900f, 0.02, 0.45);
            if (duck) duck.DuckAll(t, 0.32f, 0.3, 0.2);
        }

        // ------------------------------------------------------------ som
        AudioSource[] pool; int next;
        bool Has(string id) { if (!bank) return false; foreach (var e in bank.entries) if (e.id == id && e.clip) return true; return false; }
        void Play(string id, double dsp, float vol, float pitch, AudioMixerGroup group)
        {
            if (!bank) return;
            var (clip, gain) = bank.Get(id); if (!clip) return;
            if (pool == null)
            {
                pool = new AudioSource[12];
                for (int i = 0; i < pool.Length; i++) { var go = new GameObject("Feel_" + i); go.transform.SetParent(transform, false); var s = go.AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = 0; pool[i] = s; }
            }
            var src = pool[next]; next = (next + 1) % pool.Length;
            src.Stop(); src.outputAudioMixerGroup = group; src.clip = clip; src.volume = Mathf.Clamp01(vol * gain * volume); src.pitch = pitch; src.PlayScheduled(dsp);
        }

        // ------------------------------------------------------------ filtro na musica
        readonly List<AudioLowPassFilter> lpf = new();
        int boundCount = -1; float lastCut = FeelFilterEnvelope.Open;
        static bool Web => Application.platform == RuntimePlatform.WebGLPlayer;

        void Bind()
        {
            lpf.Clear(); boundCount = conductor ? conductor.StemCount : -1;
            if (!conductor || Web) return;
            foreach (var s in conductor.GetComponentsInChildren<AudioSource>(true))
            {
                string n = s.gameObject.name; if (!n.StartsWith("Stem_A_") && !n.StartsWith("Stem_B_")) continue;
                var f = s.GetComponent<AudioLowPassFilter>(); if (!f) f = s.gameObject.AddComponent<AudioLowPassFilter>();
                f.lowpassResonanceQ = 1f; f.cutoffFrequency = FeelFilterEnvelope.Open; f.enabled = false; lpf.Add(f);
            }
        }

        void ApplyCutoff(float c)
        {
            if (Web) { if (duck) duck.MusicMul = FeelFilterEnvelope.WebMul(c); return; }
            bool on = c < FeelFilterEnvelope.Open - 1f;
            foreach (var f in lpf) { if (!f) continue; if (on) f.cutoffFrequency = c; f.enabled = on; }
        }

        void LateUpdate()
        {
            if (conductor && boundCount != conductor.StemCount) Bind();
            float c = filter.Cutoff(conductor ? conductor.DspNow : Now);
            if (Mathf.Abs(c - lastCut) < 0.5f && !(c >= FeelFilterEnvelope.Open && lastCut < FeelFilterEnvelope.Open)) return;
            lastCut = c; ApplyCutoff(c);
        }

        void Start()
        {
            if (!conductor) conductor = GetComponent<SongConductor>();
            if (!conductor) conductor = Services.Get<SongConductor>();
            if (!conductor) conductor = FindFirstObjectByType<SongConductor>();
            if (!duck && conductor) duck = conductor.GetComponent<HitDuck>();
            if (!bank) { var b = Resources.FindObjectsOfTypeAll<SfxBankSO>(); if (b.Length > 0) bank = b[0]; }
            if (!events) { var ev = Resources.FindObjectsOfTypeAll<GameEventsSO>(); if (ev.Length > 0) events = ev[0]; }
            if (conductor)
                foreach (var s in conductor.GetComponentsInChildren<AudioSource>(true))
                {
                    var g = s.outputAudioMixerGroup; if (!g || !g.audioMixer) continue;
                    AudioMixerGroup Find(string n) { var m = g.audioMixer.FindMatchingGroups(n); return m.Length > 0 ? m[0] : null; }
                    if (!sfxGroup) sfxGroup = Find("Jogador"); if (!povoGroup) povoGroup = Find("Povo"); if (!uiGroup) uiGroup = Find("UI");
                    break;
                }
            inst = this; Hook(true);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindFirstObjectByType<FeelAudio>()) return;
            var c = FindFirstObjectByType<SongConductor>();
            if (c) c.gameObject.AddComponent<FeelAudio>().conductor = c;
        }
    }
}
