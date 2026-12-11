using System.IO;
using System.Text.RegularExpressions;
using LevantaBoi.Core;
using LevantaBoi.Fight;
using LevantaBoi.Gameplay;
using LevantaBoi.Rendering;
using LevantaBoi.Rhythm;
using UnityEditor;
using UnityEngine;

namespace LevantaBoi.EditorTools
{
    /// <summary>
    /// JSON -> ScriptableObjects (Etapa 3). Fonte de cada dado, em ordem de prioridade:
    /// Data/Import (unity-assets) > Audio/song.json (audio) > Data/Gerado (exportado do protoF pelo unity-setup).
    /// Recriavel: rodar de novo sobrescreve os SOs sem quebrar referencias (mesmo asset, conteudo novo).
    /// </summary>
    public static class DataImporter
    {
        public const string Root = "Assets/_Project";
        public const string OutDir = Root + "/ScriptableObjects/Fatia";

        public sealed class Result
        {
            public SongDataSO song; public ChartDataSO timeline; public ClipSetSO clips; public PaletteSetSO palettes; public DuelDataSO duel;
            public NoteBankSO notes; public SfxBankSO sfx; public GameEventsSO events;
        }

        [MenuItem("LevantaBoi/Importar dados (JSON -> SOs)")]
        public static void ImportMenu() { var r = ImportAll(); Debug.Log($"[Importar] ok: {r.song.notes.Count} notas, {r.clips.clips.Count} clipes, {r.palettes.pals.Count} paletas, {r.duel.phases.Count} fases de briga"); }

        public static Result ImportAll()
        {
            Directory.CreateDirectory(OutDir);
            var r = new Result();
            r.song = Asset<SongDataSO>("SO_Song");
            r.song.LoadJson(Read("Audio/song.json", "Data/Import/song.json", "Data/Gerado/song.json"));
            BindStems(r.song);
            Dirty(r.song);

            r.timeline = Asset<ChartDataSO>("SO_Timeline");
            r.timeline.LoadJson(Read("Data/Import/tl.json", "Data/Gerado/tl.json"), Read("Data/Import/focus.json", "Data/Gerado/focus.json"));
            Dirty(r.timeline);

            r.clips = Asset<ClipSetSO>("SO_Clips");
            r.clips.LoadJson(Read("Data/Import/clips.json", "Data/Gerado/clips.json"));
            Dirty(r.clips);

            r.palettes = Asset<PaletteSetSO>("SO_Paletas");
            r.palettes.LoadJson(Read("Data/Import/palettes.json", "Data/Gerado/palettes.json"));
            Dirty(r.palettes);

            r.duel = Asset<DuelDataSO>("SO_Duelo");
            r.duel.LoadJson(Read("Data/Import/fight.json", "Data/Gerado/fight.json"));
            Dirty(r.duel);

            r.notes = Asset<NoteBankSO>("SO_NoteBank");
            BindHandSamples(r.notes);
            Dirty(r.notes);

            r.sfx = Asset<SfxBankSO>("SO_SfxBank");
            BindSfx(r.sfx);
            Dirty(r.sfx);

            r.events = Asset<GameEventsSO>("SO_GameEvents");
            AssetDatabase.SaveAssets();
            return r;
        }

        static string Read(params string[] rel)
        {
            foreach (var p in rel) { var full = Path.Combine(Root, p); if (File.Exists(full)) return File.ReadAllText(full); }
            throw new FileNotFoundException("nenhum de: " + string.Join(", ", rel));
        }

        static T Asset<T>(string name) where T : ScriptableObject
        {
            string path = $"{OutDir}/{name}.asset";
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a) return a;
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        static void Dirty(Object o) => EditorUtility.SetDirty(o);

        /// <summary>Mao do jogador: SFX_MaoCurta_&lt;midi&gt;.wav (curta, ritmica) do agente de audio; sem eles fica o pluck sintetico.</summary>
        static void BindHandSamples(NoteBankSO bank)
        {
            bank.samples.Clear();
            var rx = new Regex(@"SFX_MaoCurta_(\d+)$");
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip SFX_MaoCurta", new[] { Root + "/Audio" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var m = rx.Match(Path.GetFileNameWithoutExtension(path)); if (!m.Success) continue;
                bank.samples.Add(new NoteBankSO.Sample { midi = int.Parse(m.Groups[1].Value), clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path) });
            }
            bank.samples.Sort((a, b) => a.midi.CompareTo(b.midi));
        }

        /// <summary>SFX nomeados (SFX_&lt;Id&gt;.wav, ex. SFX_Alfaia.wav) em Audio/SFX; os que faltarem usam o sintetico do SfxBankSO.</summary>
        static void BindSfx(SfxBankSO bank)
        {
            bank.entries.Clear();
            string[] ids = { "zab", "tum", "alfaia", "sino", "gongue", "triangulo", "espadas", "ganza", "chocalho", "casco", "prato", "apito", "rufo", "alfaiaUnissono", "palma", "tamanco", "ee_fraco" };   // palma/tamanco/ee_fraco: LevantaClap do AUDIO
            foreach (var id in ids)
                foreach (var guid in AssetDatabase.FindAssets("t:AudioClip SFX_" + id, new[] { Root + "/Audio/SFX" }))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    var n = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                    var lid = id.ToLowerInvariant();
                    if (n != "sfx_" + lid && !n.StartsWith("sfx_" + lid + "_")) continue;
                    bank.entries.Add(new SfxBankSO.Entry { id = id, clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path), gain = 1 });
                    break;
                }
            // torcida (FeelAudio do AUDIO): nome exato (o prefixo "ee" pegaria o SFX_Ee_Fraco)
            foreach (var (id, file) in new[] { ("aplauso", "SFX_Aplauso"), ("ee", "SFX_Ee"), ("ee_forte", "SFX_Ee_Forte"), ("rebobina", "SFX_Rebobina"), ("ooo", "SFX_Ooo"), ("coracao", "SFX_Boi_BumboGrave"), ("pratoInv", "SFX_PratoInvertido_1s") })   // coracao/pratoInv: momentos de tensao (Rodada 5)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/SFX/" + file + ".wav");
                if (clip) bank.entries.Add(new SfxBankSO.Entry { id = id, clip = clip, gain = 1 }); else Debug.LogWarning("[Importar] sem " + file);
            }
            // calibracao (CalibrationAudio do AUDIO): Audio/SFX/Calib/CAL_*.wav
            foreach (var (id, file) in new[] { ("cal_zab_forte", "CAL_Zabumba_Forte"), ("cal_zab", "CAL_Zabumba"), ("cal_apito", "CAL_Apito"), ("cal_toque", "CAL_Toque") })
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/SFX/Calib/" + file + ".wav");
                if (clip) bank.entries.Add(new SfxBankSO.Entry { id = id, clip = clip, gain = 1 }); else Debug.LogWarning("[Importar] sem " + file);
            }
        }

        static void BindStems(SongDataSO song)
        {
            foreach (var s in song.stems)
            {
                if (string.IsNullOrEmpty(s.file)) continue;
                var path = $"{Root}/Audio/{s.file}".Replace('\\', '/');
                s.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            }
        }
    }
}
