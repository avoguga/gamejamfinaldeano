using System;
using System.Collections.Generic;
using UnityEngine;

namespace LevantaBoi.Rhythm
{
    /// <summary>
    /// Sons curtos por nome (zab, sino, espadas, tum, prato, apito, ganza, chocalho, triangulo, casco, ooo, ee, rufo).
    /// Nome sem WAV = som sintetico provisorio, para a fatia nunca ficar muda.
    /// </summary>
    [CreateAssetMenu(menuName = "LevantaBoi/Musica/Banco de SFX", fileName = "SO_BancoSFX")]
    public sealed class SfxBankSO : ScriptableObject
    {
        [Serializable] public struct Entry { public string id; public AudioClip clip; [Range(0, 2)] public float gain; }
        public List<Entry> entries = new();

        [NonSerialized] Dictionary<string, AudioClip> synth;

        public (AudioClip clip, float gain) Get(string id)
        {
            foreach (var e in entries) if (e.id == id && e.clip) return (e.clip, e.gain <= 0 ? 1 : e.gain);
            synth ??= new Dictionary<string, AudioClip>();
            if (!synth.TryGetValue(id, out var c)) synth[id] = c = Make(id);
            return (c, 1);
        }

        static AudioClip Make(string id) => id switch
        {
            "zab" => ProceduralAudio.Thump("zab", 62, 0.35f, 0.15f),
            "tum" => ProceduralAudio.Thump("tum", 48, 0.5f, 0.3f),
            "alfaia" => ProceduralAudio.Thump("alfaia", 85, 0.25f, 0.25f),
            "sino" => ProceduralAudio.Tick("sino", 1760, 0.35f),
            "gongue" => ProceduralAudio.Tick("gongue", 880, 0.25f),
            "triangulo" => ProceduralAudio.Tick("triangulo", 3520, 0.6f),
            "espadas" => ProceduralAudio.Noise("espadas", 0.18f, 22f, 11),
            "ganza" => ProceduralAudio.Noise("ganza", 0.05f, 80f, 5),
            "chocalho" => ProceduralAudio.Noise("chocalho", 0.09f, 45f, 7),
            "casco" => ProceduralAudio.Thump("casco", 160, 0.12f, 0.5f),
            "prato" => ProceduralAudio.Noise("prato", 0.9f, 4f, 13),
            "apito" => ProceduralAudio.Tick("apito", 2600, 0.3f),
            "rufo" => ProceduralAudio.Noise("rufo", 0.6f, 3f, 21),
            _ => ProceduralAudio.Tick(id, 1200, 0.08f),
        };
    }
}
