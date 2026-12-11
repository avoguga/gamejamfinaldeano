using System.Collections.Generic;
using LevantaBoi.Core;
using UnityEngine;
using UnityEngine.Audio;

namespace LevantaBoi.Rhythm
{
    /// <summary>
    /// Palma do Levanta (LV15-32), igual ao protoF (sfx.js levanta:palma, passe de mix 2026-12-11):
    /// palma do jogador na frente + pisada de tamanco (a palma-pisada T11); o povo bate junto 18 e 27 ms DEPOIS (precedencia: o ouvido
    /// acha a do jogador primeiro); ESPELHO = palma dobrada (2a mao 16 ms depois, pitch 1,08) + brilho de triangulo; a cada 4 boas seguidas
    /// o povo responde "e!" no contratempo. A banda abre espaco no toque: HitDuck com profundidade 0,75 e o stem "base" (onde estao as
    /// palmas da banda) a 0,55 por 60 ms. Miss nao toca e zera a sequencia; RASPOU toca fraco e zera.
    /// Ligacao: assina sozinho GameEventsSO.LevantaPalma (84a8b44) e Finale (rideCollect = brilho de triangulo, como o protoF ride:collect).
    /// Se nao estiver na cena, se instala no SongConductor depois de carregar a cena e acha banco/eventos/grupo 'Jogador' sozinho.
    /// </summary>
    public sealed class LevantaClap : MonoBehaviour
    {
        public SfxBankSO bank;
        public AudioMixerGroup group;
        public HitDuck duck;
        public GameEventsSO events;
        [Range(0, 2)] public float volume = 1f;

        public struct Layer { public string id; public double offset; public float vol, pitch; }

        int run;
        public int Run => run;
        AudioSource[] pool; int next;

        public static float VelOf(Judgement j) => j == Judgement.Espelho ? 1f : j == Judgement.Raspou ? 0.6f : 0.85f;

        /// <summary>As camadas de uma palma (puro, testado). run = boas seguidas ANTES desta; devolve tambem o novo run.</summary>
        public static List<Layer> Plan(Judgement j, double spb, int runBefore, out int runAfter)
        {
            var L = new List<Layer>();
            if (j == Judgement.Miss) { runAfter = 0; return L; }
            float v = VelOf(j);
            L.Add(new Layer { id = "palma", offset = 0, vol = 1.0f * v, pitch = 1 });
            L.Add(new Layer { id = "tamanco", offset = 0, vol = 0.4f * v, pitch = 1 });
            L.Add(new Layer { id = "palma", offset = 0.018, vol = 0.2f, pitch = 0.97f });   // o povo junto, logo atras
            L.Add(new Layer { id = "palma", offset = 0.027, vol = 0.16f, pitch = 1.03f });
            if (j == Judgement.Espelho) { L.Add(new Layer { id = "palma", offset = 0.016, vol = 0.55f, pitch = 1.08f }); L.Add(new Layer { id = "triangulo", offset = 0, vol = 0.12f, pitch = 1.5f }); }
            if (j == Judgement.Raspou) runAfter = 0;
            else { runAfter = runBefore + 1; if (runAfter % 4 == 0) L.Add(new Layer { id = "ee_fraco", offset = spb * 0.5, vol = 0.5f, pitch = 1 }); }
            return L;
        }

        public void ResetRun() => run = 0;

        // ------------------------------------------------------------ ligacao (GameDirector.Awake limpa os eventos: assina no Start)
        bool hooked;
        void OnEnable() => Hook(true);
        void OnDisable() => Hook(false);
        internal void Hook(bool on)
        {
            if (events == null || hooked == on) return;
            hooked = on;
            if (on) { events.LevantaPalma += Palma; events.Finale += OnFinale; events.CpRewind += OnRewind; }
            else { events.LevantaPalma -= Palma; events.Finale -= OnFinale; events.CpRewind -= OnRewind; }
        }
        void OnRewind(CheckpointEvent e) => run = 0;

        void Start()
        {
            if (!bank) { var b = Resources.FindObjectsOfTypeAll<SfxBankSO>(); if (b.Length > 0) bank = b[0]; }
            if (!events) { var ev = Resources.FindObjectsOfTypeAll<GameEventsSO>(); if (ev.Length > 0) events = ev[0]; }
            if (!group)
            {
                var cond = Services.Get<SongConductor>() ?? (SongConductor)FindFirstObjectByType(typeof(SongConductor));
                if (cond) foreach (var s in cond.GetComponentsInChildren<AudioSource>(true)) { var g = s.outputAudioMixerGroup; if (g && g.audioMixer) { var m = g.audioMixer.FindMatchingGroups("Jogador"); if (m.Length > 0) { group = m[0]; break; } } }
            }
            Hook(true);
        }

        /// <summary>Garupa (LV34-60): fita pega = brilho de triangulo subindo com a contagem (protoF ride:collect); a nota ja e do gameplay.</summary>
        void OnFinale(FightEvent e)
        {
            if (e.kind != "rideCollect") return;
            double now = AudioSettings.dspTime;
            Play("triangulo", e.dsp > now + 0.002 ? e.dsp : now + 0.005, 0.3f * volume, 1f + (e.index % 5) * 0.06f);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindFirstObjectByType<LevantaClap>()) return;
            var c = FindFirstObjectByType<SongConductor>();
            if (c) c.gameObject.AddComponent<LevantaClap>();
        }

        public void Palma(JudgeEvent e)
        {
            var cond = Services.Get<SongConductor>();
            double spb = cond != null && cond.Timeline != null ? cond.SpbAt(e.sb) : 0.5;
            var layers = Plan(e.j, spb, run, out run);
            if (layers.Count == 0) return;
            double now = AudioSettings.dspTime, t = e.dsp > now + 0.002 ? e.dsp : now + 0.005;   // no grid; se ja passou, agora
            if (!duck) duck = cond ? cond.GetComponent<HitDuck>() : FindFirstObjectByType<HitDuck>();
            if (duck)
            {
                foreach (var id in HitDuck.Full) duck.Envelope(id).Add(t, 0.75f, duck.hold, duck.release);
                duck.Envelope("base").Add(t, 0.55f, 0.06, duck.release);   // as palmas da banda abrem espaco
            }
            foreach (var l in layers) Play(l.id, t + l.offset, l.vol * volume, l.pitch);
        }

        void Play(string id, double dsp, float vol, float pitch)
        {
            if (!bank) return;
            var (clip, gain) = bank.Get(id); if (!clip) return;
            if (pool == null)
            {
                pool = new AudioSource[10];
                for (int i = 0; i < pool.Length; i++) { var go = new GameObject("Palma_" + i); go.transform.SetParent(transform, false); var s = go.AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = 0; s.outputAudioMixerGroup = group; pool[i] = s; }
            }
            var src = pool[next]; next = (next + 1) % pool.Length;
            src.Stop(); src.clip = clip; src.volume = Mathf.Clamp01(vol * gain); src.pitch = pitch; src.PlayScheduled(dsp);
        }
    }
}
