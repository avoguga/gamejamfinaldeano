using System;
using System.Collections.Generic;
using LevantaBoi.Core;
using UnityEngine;

namespace LevantaBoi.Rhythm
{
    /// <summary>
    /// Envelope de duck de um stem (mesma forma do AUD.stemDuck do protoF): comeca 4 ms antes do toque, cai linear ate k em 10 ms,
    /// segura `hold` s e volta para 1 exponencialmente (constante de tempo rel/3, como setTargetAtTime). Varios toques: vale o menor ganho.
    /// Puro (sem Unity): testado em EditMode.
    /// </summary>
    public sealed class HitDuckEnvelope
    {
        public const double Pre = 0.004, Attack = 0.01;
        struct Duck { public double start; public float k; public double hold, tau; }
        readonly List<Duck> ducks = new();

        public int Active => ducks.Count;

        public void Add(double dspHit, float k, double hold, double rel)
        {
            ducks.Add(new Duck { start = dspHit - Pre, k = Mathf.Clamp01(k), hold = Math.Max(0, hold), tau = Math.Max(1e-4, rel / 3.0) });
        }

        public void Clear() => ducks.Clear();

        public static float GainOf(double now, double start, float k, double hold, double tau)
        {
            if (now <= start) return 1f;
            double a = now - start;
            if (a < Attack) return (float)(1 - (1 - k) * (a / Attack));
            a -= Attack;
            if (a <= hold) return k;
            return (float)(1 - (1 - k) * Math.Exp(-(a - hold) / tau));
        }

        /// <summary>Ganho (0..1) no instante dsp `now`; descarta toques que ja voltaram a menos de 0,1 dB de 1.</summary>
        public float Gain(double now)
        {
            float g = 1f;
            for (int i = ducks.Count - 1; i >= 0; i--)
            {
                var d = ducks[i];
                if (now > d.start + Attack + d.hold + d.tau * 6) { ducks.RemoveAt(i); continue; }
                g = Mathf.Min(g, GainOf(now, d.start, d.k, d.hold, d.tau));
            }
            return g;
        }
    }

    /// <summary>
    /// Passe de mix do AUDIO (protoF 2026-12-11, tools/mix_check.js): cada toque bom do jogador abre um buraco curto nos stems agudos
    /// e cheios da banda para o toque passar (no protoF o pior 10% dos toques foi de +2 para >= +5,7 dB acima da banda em 1-5 kHz).
    /// - caixas, agbe, gongue, baqueVirado, coroFever: -3 dB (FEVER -6 dB) por 50 ms, volta em 120 ms;
    /// - base (ganza/palmas/triangulo junto com o baixo da sanfona) e coro (coro + povo): metade da profundidade;
    /// - sanfona8va: ~-10 dB por meia batida sob a nota da mao, volta em 0,8 batida (a guia ja abaixa pelo duckOnHand do SongConductor).
    /// Le os eventos (RunCollect, RunGolpe, FightJudge, Fever) e escreve o volume dos AudioSources dos stems em LateUpdate:
    /// volume = SongConductor.StemGain(id) * envelope (o maestro continua mandando nas camadas; aqui so multiplica).
    /// Se nao for montado na cena, se instala sozinho no SongConductor depois de carregar a cena.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class HitDuck : MonoBehaviour
    {
        public SongConductor conductor;
        public GameEventsSO events;
        [Tooltip("Ganho no toque fora/dentro do FEVER (0,7 = -3 dB, 0,5 = -6 dB), como o protoF.")]
        public float k = 0.7f, kFever = 0.5f;
        public float hold = 0.05f, release = 0.12f;
        [Tooltip("Ganho da sanfona 8va sob a nota da mao.")]
        public float melodyK = 0.32f;

        public static readonly string[] Full = { "caixas", "agbe", "gongue", "baqueVirado", "coroFever" };
        public static readonly string[] Half = { "base", "coro" };
        public const string Octave = "sanfona8va";

        public bool Fever { get; private set; }
        readonly Dictionary<string, HitDuckEnvelope> env = new();
        readonly Dictionary<string, List<AudioSource>> src = new();
        readonly HashSet<string> dirty = new();
        int boundCount = -1;

        public HitDuckEnvelope Envelope(string id) { if (!env.TryGetValue(id, out var e)) env[id] = e = new HitDuckEnvelope(); return e; }

        /// <summary>Profundidade efetiva para um stem (Half = metade da queda em dB-linear, como 1-(1-k)/2).</summary>
        public float DepthFor(string id)
        {
            float kk = Fever ? kFever : k;
            if (Array.IndexOf(Full, id) >= 0) return kk;
            if (Array.IndexOf(Half, id) >= 0) return 1 - (1 - kk) * 0.5f;
            return 1f;
        }

        /// <summary>Um toque bom em dsp (no grid). melody = a mao tocou nota (abaixa a sanfona 8va).</summary>
        public void Hit(double dsp, bool melody = true)
        {
            foreach (var id in Full) Envelope(id).Add(dsp, DepthFor(id), hold, release);
            foreach (var id in Half) Envelope(id).Add(dsp, DepthFor(id), hold, release);
            if (melody)
            {
                double spb = conductor && conductor.Timeline != null ? conductor.SpbAt(conductor.Timeline.SbAt(dsp)) : 0.6;
                Envelope(Octave).Add(dsp, melodyK, spb * 0.5, spb * 0.8);
            }
        }

        /// <summary>Abaixa TODOS os stems (ex.: o "zwip" do rebobinar do FeelAudio).</summary>
        public void DuckAll(double dsp, float k, double holdS, double relS)
        {
            if (conductor && boundCount != conductor.StemCount) Rebind();
            foreach (var id in src.Keys) Envelope(id).Add(dsp, k, holdS, relS);
        }

        public void SetFever(bool on) => Fever = on;
        public void ClearAll() { foreach (var e in env.Values) e.Clear(); }

        // ------------------------------------------------------------ eventos
        void OnEnable() { Hook(true); }
        void OnDisable() { Hook(false); Restore(); }
        bool hooked;
        void Hook(bool on)
        {
            if (events == null || hooked == on) return;
            hooked = on;
            if (on) { events.RunCollect += OnCollect; events.RunGolpe += OnGolpe; events.FightJudge += OnJudge; events.Fever += OnFever; events.CpRewind += OnRewind; }
            else { events.RunCollect -= OnCollect; events.RunGolpe -= OnGolpe; events.FightJudge -= OnJudge; events.Fever -= OnFever; events.CpRewind -= OnRewind; }
        }
        void OnCollect(NoteEvent e) => Hit(e.dsp);   // RunCollect so sai em fita pega
        void OnGolpe(ActionEvent e) => Hit(e.dsp);
        void OnJudge(JudgeEvent e) { if (e.j != Judgement.Miss && !e.wrong) Hit(e.dsp); }
        void OnFever(FeverEvent e) { if (e.kind == "on") Fever = true; else if (e.kind == "off") Fever = false; }
        void OnRewind(CheckpointEvent e) { Fever = false; ClearAll(); }

        // ------------------------------------------------------------ volume
        void Start()
        {
            if (!conductor) conductor = GetComponent<SongConductor>();
            if (!conductor) conductor = FindFirstObjectByType<SongConductor>();
            if (!events) { var all = Resources.FindObjectsOfTypeAll<GameEventsSO>(); if (all.Length > 0) events = all[0]; }
            Hook(true);
        }

        void Rebind()
        {
            src.Clear(); boundCount = conductor ? conductor.StemCount : -1;
            if (!conductor) return;
            foreach (var s in conductor.GetComponentsInChildren<AudioSource>(true))
            {
                string n = s.gameObject.name; if (!n.StartsWith("Stem_A_") && !n.StartsWith("Stem_B_")) continue;
                string id = n.Substring(7);
                if (!src.TryGetValue(id, out var l)) src[id] = l = new List<AudioSource>();
                l.Add(s);
            }
        }

        /// <summary>Fator de volume em TODOS os stems (FeelAudio no WebGL, onde nao ha filtros de audio). 1 = nada.</summary>
        public float MusicMul = 1f;
        float lastMul = 1f, lastTk;

        /// <summary>
        /// Rodada 5 (momento de tensao): 0..1, a musica "rala". Sem AudioMixer no web: volume por stem. Fica a percussao (alfaias,
        /// caixas); a base desce ate TensionBase e o resto (guia, coro, sanfona 8va, boi, agbe, gongue, apito) ate TensionRest.
        /// O Feel (TensionFx) sobe em ~1 batida e zera de uma vez no instante em que a tecla soa (a banda volta inteira).
        /// </summary>
        public static float TensionK;
        public const float TensionBase = 0.35f, TensionRest = 0.18f;
        public static readonly string[] TensionKeep = { "alfaias", "caixas" };
        /// <summary>Ganho de um stem com a tensao tk (puro, testado).</summary>
        public static float TensionMul(string id, float tk)
        {
            tk = Mathf.Clamp01(tk); if (tk <= 0) return 1f;
            float depth = Array.IndexOf(TensionKeep, id) >= 0 ? 1f : id == "base" ? TensionBase : TensionRest;
            return 1f - tk * (1f - depth);
        }

        void LateUpdate()
        {
            if (!conductor) return;
            if (boundCount != conductor.StemCount) Rebind();
            double now = conductor.DspNow;
            float mul = Mathf.Clamp01(MusicMul), tk = Mathf.Clamp01(TensionK);
            if (mul < 0.9999f || lastMul < 0.9999f || tk > 1e-4f || lastTk > 1e-4f)
            {   // fator global ativo (ou acabou de voltar a 1): escreve todos os stems
                foreach (var kv in src)
                {
                    float g = env.TryGetValue(kv.Key, out var e) ? e.Gain(now) : 1f;
                    Write(kv.Value, conductor.StemGain(kv.Key) * g * mul * TensionMul(kv.Key, tk));
                    if (g < 0.9999f) dirty.Add(kv.Key); else dirty.Remove(kv.Key);
                }
                lastMul = mul; lastTk = tk; return;
            }
            foreach (var kv in env)
            {
                if (!src.TryGetValue(kv.Key, out var list)) continue;
                float g = kv.Value.Gain(now);
                if (g >= 0.9999f) { if (dirty.Remove(kv.Key)) Write(list, conductor.StemGain(kv.Key)); continue; }
                dirty.Add(kv.Key);
                Write(list, conductor.StemGain(kv.Key) * g);
            }
        }

        static void Write(List<AudioSource> list, float v) { if (v < 0) return; foreach (var s in list) if (s) s.volume = v; }
        void Restore() { if (!conductor) return; foreach (var id in dirty) if (src.TryGetValue(id, out var l)) Write(l, conductor.StemGain(id)); dirty.Clear(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var c = FindFirstObjectByType<SongConductor>();
            if (c && !c.GetComponent<HitDuck>()) c.gameObject.AddComponent<HitDuck>().conductor = c;
        }
    }
}
