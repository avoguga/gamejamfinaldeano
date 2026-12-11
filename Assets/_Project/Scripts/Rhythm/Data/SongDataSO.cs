using System;
using System.Collections.Generic;
using LevantaBoi.Core;
using UnityEngine;

namespace LevantaBoi.Rhythm
{
    /// <summary>
    /// A musica como dados (song.js do protoF / song.json do audio): mapa de andamento, secoes, toadas por frase e
    /// a melodia absoluta. Gerado pelo importador; FromJson tambem roda em teste.
    /// </summary>
    [CreateAssetMenu(menuName = "LevantaBoi/Musica/Dados da Musica", fileName = "SO_Musica")]
    public sealed class SongDataSO : ScriptableObject
    {
        public int beatsPerBar = 2;
        public double startOffsetSec;
        public List<TempoPoint> plan = new();
        public List<SectionDef> sections = new();
        public List<string> phraseTune = new();
        public List<TuneDef> tunes = new();
        public List<SongNote> notes = new();
        public List<StemDef> stems = new();

        [NonSerialized] TempoMap tempo;
        public TempoMap Tempo => tempo ??= new TempoMap(plan);
        void OnEnable() => tempo = null;
        void OnValidate() => tempo = null;

        public SectionDef SectionAt(double sb) { foreach (var s in sections) if (sb < s.b1) return s; return sections.Count > 0 ? sections[^1] : null; }
        public SectionDef SectionById(string id) => sections.Find(s => s.id == id);

        public TuneDef TuneAt(double sb)
        {
            int p = (int)Math.Floor(sb / 16);
            if (p < 0) return null;
            string k = p < phraseTune.Count ? phraseTune[p] : (p % 2 == 1 ? "PISA" : "ABRE");
            return k == null ? null : tunes.Find(t => t.id == k);
        }

        /// <summary>Notas com b0 &lt;= b &lt; b1 (lista ordenada por b).</summary>
        public void NotesIn(double b0, double b1, List<SongNote> into, string who = null)
        {
            into.Clear();
            int i = LowerBound(b0);
            for (; i < notes.Count && notes[i].b < b1; i++) if (who == null || who.IndexOf(notes[i].who) >= 0) into.Add(notes[i]);
        }

        public int LowerBound(double b)
        {
            int lo = 0, hi = notes.Count;
            while (lo < hi) { int m = (lo + hi) >> 1; if (notes[m].b < b) lo = m + 1; else hi = m; }
            return lo;
        }

        // ------------------------------------------------------------ importacao
        public void LoadJson(string json)
        {
            var root = MiniJson.Parse(json).AsObj() ?? throw new FormatException("song.json: raiz nao e objeto");
            beatsPerBar = (int)root.Num("beatsPerBar", 2);
            startOffsetSec = root.Num("startOffsetSec", 0);
            plan.Clear(); foreach (var o in root.Get("plan").AsList()) { var d = o.AsObj(); plan.Add(new TempoPoint(d.Num("b"), d.Num("bpm", 100))); }
            sections.Clear(); foreach (var o in root.Get("sections").AsList()) { var d = o.AsObj(); sections.Add(new SectionDef { id = d.Str("id"), name = d.Str("name"), b0 = d.Num("b0"), b1 = d.Num("b1", 1e5) }); }
            phraseTune.Clear(); foreach (var o in root.Get("phraseTune").AsList()) phraseTune.Add(o as string);
            tunes.Clear();
            if (root.Get("tunes") is Dictionary<string, object> td)
                foreach (var kv in td)
                {
                    var d = kv.Value.AsObj(); var t = new TuneDef { id = kv.Key, root = (int)d.Num("root", 55), who = d.Str("who", "MMMMPPPP") };
                    foreach (var s in d.Get("scale").AsList()) t.scale.Add((int)s.ToNum());
                    tunes.Add(t);
                }
            // formato do audio (song.json oficial): "phrases":[{p, tune, root, scale, who}] no lugar de tunes/phraseTune
            if (root.Get("phrases") is List<object> phl && phl.Count > 0)
            {
                foreach (var o in phl)
                {
                    var d = o.AsObj(); int p = (int)d.Num("p"); string k = d.Str("tune");
                    while (phraseTune.Count <= p) phraseTune.Add(null);
                    phraseTune[p] = k;
                    if (k == null || tunes.Exists(t => t.id == k)) continue;
                    var t = new TuneDef { id = k, root = (int)d.Num("root", 55), who = d.Str("who", "MMMMPPPP") };
                    foreach (var sc in d.Get("scale").AsList()) t.scale.Add((int)sc.ToNum());
                    tunes.Add(t);
                }
            }
            notes.Clear(); foreach (var o in root.Get("notes").AsList()) { var d = o.AsObj(); notes.Add(new SongNote { b = d.Num("b"), dur = (float)d.Num("dur", 0.5), m = (int)d.Num("m", 74), who = (d.Str("who", "M") + "M")[0] }); }
            notes.Sort((a, b) => a.b.CompareTo(b.b));
            stems.Clear();
            foreach (var o in root.Get("stems").AsList())
            {
                var d = o.AsObj();
                var st = new StemDef { id = d.Str("id"), file = d.Str("file"), mixerGroup = d.Str("mixerGroup", "Stems"), chainMin = (int)d.Num("chainMin", 0), fever = d.Bool("fever"), duckOnHand = d.Bool("duckOnHand") };
                foreach (var c in d.Get("chainSections").AsList()) if (c is string cs) st.chainSections.Add(cs);
                stems.Add(st);
            }
            tempo = null;
        }
    }

    [Serializable] public sealed class SectionDef { public string id, name; public double b0, b1; }
    [Serializable] public sealed class TuneDef { public string id; public int root = 55; public List<int> scale = new(); public string who; }
    [Serializable] public struct SongNote { public double b; public float dur; public int m; public char who; }
    [Serializable] public sealed class StemDef
    {
        public string id, file, mixerGroup = "Stems"; public AudioClip clip;
        /// <summary>Camada de corrente: muda ate a corrente chegar a chainMin (so nas chainSections).</summary>
        public int chainMin; public bool fever, duckOnHand; public List<string> chainSections = new();
        public bool IsLayer => chainMin > 0 || fever;
    }
}
