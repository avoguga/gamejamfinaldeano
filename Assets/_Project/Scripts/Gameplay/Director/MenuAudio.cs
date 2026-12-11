using UnityEngine;
using UnityEngine.Audio;

namespace LevantaBoi.Gameplay
{
    /// <summary>
    /// Sons de menu do AUDIO (Audio/SFX/UI, grupo UI): mover (UI_Mover_0..7 pelo indice % 8, pentatonica de Sol),
    /// selecionar, voltar, negar, opcao liga/desliga, jogar, pausa/despausa e a cama em loop da pausa (fade 0,6 s / 0,2 s).
    /// Tudo com ignoreListenerPause (a pausa para o AudioListener) e fora do grid (agora). Musica do titulo em loop
    /// (MUS_titulo_96, grupo Stems), some ao JOGAR. Montado pelo SliceSceneBuilder.
    /// </summary>
    public sealed class MenuAudio : MonoBehaviour
    {
        public AudioMixerGroup uiGroup, musicGroup;
        public AudioClip[] mover = new AudioClip[8];
        public AudioClip selecionar, voltar, negar, opcaoLiga, opcaoDesliga, jogar, pausa, despausa, pausaCama, tituloMusica;
        [Tooltip("CALIBRAR: apito da contagem e bumbo (zabumba) agendados no dsp exato.")]
        public AudioClip calibApito, calibZab, calibZabForte, calibToque;
        [Range(0, 1)] public float volume = 0.8f, tituloVolume = 0.7f;

        AudioSource[] voices, calib; int next, nextCalib; AudioSource cama, titulo;
        float camaTarget, camaSpeed, tituloTarget, tituloSpeed;

        void Awake()
        {
            voices = new AudioSource[6];
            for (int i = 0; i < voices.Length; i++) voices[i] = Src("UI_Voz_" + i, uiGroup, false);
            calib = new AudioSource[14];
            for (int i = 0; i < calib.Length; i++) calib[i] = Src("UI_Calib_" + i, uiGroup, false);
            cama = Src("UI_PausaCama", uiGroup, true); cama.clip = pausaCama; cama.volume = 0;
            titulo = Src("MUS_Titulo", musicGroup, true); titulo.clip = tituloMusica; titulo.volume = 0; titulo.ignoreListenerPause = false;
        }

        AudioSource Src(string n, AudioMixerGroup g, bool loop)
        {
            var go = new GameObject(n); go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = 0; s.loop = loop; s.outputAudioMixerGroup = g; s.ignoreListenerPause = true;
            return s;
        }

        void Play(AudioClip c, float vol = 1)
        {
            if (!c || voices == null) return;
            var s = voices[next]; next = (next + 1) % voices.Length;
            s.Stop(); s.clip = c; s.volume = volume * vol; s.PlayScheduled(AudioSettings.dspTime + 0.01);
        }

        public void Mover(int index) => Play(mover != null && mover.Length > 0 ? mover[((index % mover.Length) + mover.Length) % mover.Length] : null);
        public void Selecionar() => Play(selecionar);
        public void Voltar() => Play(voltar);
        public void Negar() => Play(negar);
        public void Opcao(bool on) => Play(on ? opcaoLiga : opcaoDesliga);
        public void Jogar() { Play(jogar); TituloMusica(false); }
        public void Pausa() { Play(pausa); Cama(true); }
        public void Despausa(bool som) { if (som) Play(despausa); Cama(false); }

        void At(AudioClip c, double dsp, float vol, float pitch)
        {
            if (!c || calib == null) return;
            var s = calib[nextCalib]; nextCalib = (nextCalib + 1) % calib.Length;
            s.Stop(); s.clip = c; s.volume = vol; s.pitch = pitch; s.PlayScheduled(dsp);
        }
        // CAL_* do AUDIO: transiente a 24 amostras do inicio (CalibrationAudio.OnsetSec) -> agenda adiantado para bater no grid
        const double Onset = 24.0 / 48000.0;
        public void CalibApito(double dsp) { At(calibApito, dsp - Onset, 1f, 1f); TituloMusica(false); }
        public void CalibZab(double dsp, bool accent) => At(accent && calibZabForte ? calibZabForte : calibZab, dsp - Onset, 1f, 1f);
        public void CalibToque() => At(calibToque, AudioSettings.dspTime + 0.005, 0.8f, 1f);
        public void CalibStop() { if (calib != null) foreach (var s in calib) if (s) s.Stop(); TituloMusica(true); }

        void Cama(bool on)
        {
            if (!cama || !cama.clip) return;
            if (on && !cama.isPlaying) { cama.volume = 0; cama.Play(); }
            camaTarget = on ? 1 : 0; camaSpeed = 1f / (on ? 0.6f : 0.2f);
        }

        public void TituloMusica(bool on)
        {
            if (!titulo || !titulo.clip) return;
            if (on && !titulo.isPlaying) { titulo.volume = 0; titulo.Play(); }
            tituloTarget = on ? tituloVolume : 0; tituloSpeed = on ? tituloVolume / 1.0f : tituloVolume / 0.4f;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (cama && cama.isPlaying)
            {
                cama.volume = Mathf.MoveTowards(cama.volume, camaTarget * volume, camaSpeed * volume * dt);
                if (camaTarget == 0 && cama.volume <= 0.001f) cama.Stop();
            }
            if (titulo && titulo.isPlaying)
            {
                titulo.volume = Mathf.MoveTowards(titulo.volume, tituloTarget, tituloSpeed * dt);
                if (tituloTarget == 0 && titulo.volume <= 0.001f) titulo.Stop();
            }
        }
    }
}
