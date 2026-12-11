using System;
using System.Collections.Generic;
using LevantaBoi.Core;
using UnityEngine;

namespace LevantaBoi.Gameplay
{
    /// <summary>
    /// Passos "assados" quadro a quadro (anim.json, gerado no Blender por Tools~/blender/anim/export.py).
    /// Cada clipe: quadros em degrau (fpb quadros por batida; 6 = 12 fps a 120 bpm) com, por osso, a rotacao delta D
    /// (espaco alinhado ao modelo no repouso, convencao Unity) e deslocamento/escala opcionais.
    /// O DancePlayer reconstroi a rotacao local com inv(Wrest_pai) * D * Wrest_osso: serve para o rig rigido atual e para
    /// modelos com skin cujos ossos tenham o mesmo nome e outra orientacao de repouso.
    /// </summary>
    [CreateAssetMenu(menuName = "LevantaBoi/Animacao (anim.json)", fileName = "SO_Anim")]
    public sealed class AnimClipsSO : ScriptableObject
    {
        [Serializable] public sealed class Track { public int bone; public float[] r = new float[0], p = new float[0], s = new float[0]; }
        [Serializable] public sealed class Clip
        {
            public string id, rig;
            public float len = 1, fpb = 6, contact, legs = 1;
            public int n = 1;
            public bool loop, hold, squash, hand;
            public List<Vector2> expr = new();
            public List<Track> tracks = new();
        }
        [Serializable] public sealed class Rig { public string id; public string mirror = "x"; public string[] bones = new string[0]; }

        public List<Rig> rigs = new();
        public List<Clip> clips = new();

        [NonSerialized] Dictionary<string, Clip> map;
        void OnEnable() => map = null;
        public void ResetMaps() => map = null;

        public Rig GetRig(string id) { foreach (var r in rigs) if (r.id == id) return r; return null; }
        public Clip Get(string rig, string id)
        {
            if (id == null) return null;
            if (map == null) { map = new Dictionary<string, Clip>(); foreach (var c in clips) if (c != null) map[c.rig + "/" + c.id] = c; }
            return map.TryGetValue(rig + "/" + id, out var k) ? k : null;
        }

        public void LoadJson(string json)
        {
            var root = MiniJson.Parse(json).AsObj() ?? throw new FormatException("anim.json invalido");
            rigs.Clear(); clips.Clear();
            var R = root.Get("rigs").AsObj();
            var boneIx = new Dictionary<string, Dictionary<string, int>>();
            if (R != null) foreach (var kv in R)
            {
                var o = kv.Value.AsObj(); var bl = new List<string>();
                foreach (var b in o.Get("bones").AsList()) if (b is string s) bl.Add(s);
                rigs.Add(new Rig { id = kv.Key, mirror = o.Str("mirror", "x"), bones = bl.ToArray() });
                var ix = new Dictionary<string, int>(); for (int i = 0; i < bl.Count; i++) ix[bl[i]] = i; boneIx[kv.Key] = ix;
            }
            var C = root.Get("clips").AsObj();
            if (C != null) foreach (var rk in C)
            {
                if (!boneIx.TryGetValue(rk.Key, out var ix)) continue;
                foreach (var kv in rk.Value.AsObj())
                {
                    var o = kv.Value.AsObj(); if (o == null) continue;
                    var c = new Clip
                    {
                        id = kv.Key, rig = rk.Key, len = (float)o.Num("len", 1), fpb = (float)o.Num("fpb", 6), n = (int)o.Num("n", 1),
                        contact = (float)o.Num("contact", 0), legs = (float)o.Num("legs", 1), loop = o.Bool("loop"), hold = o.Bool("hold"),
                        squash = o.Bool("squash"), hand = o.Str("src") == "hand"
                    };
                    foreach (var e in o.Get("expr").AsList()) { var l = e.AsList(); if (l.Count >= 2) c.expr.Add(new Vector2((float)l[0].ToNum(), (float)l[1].ToNum())); }
                    var B = o.Get("bones").AsObj();
                    if (B != null) foreach (var bk in B)
                    {
                        if (!ix.TryGetValue(bk.Key, out int bi)) continue;
                        var bo = bk.Value.AsObj();
                        c.tracks.Add(new Track { bone = bi, r = Arr(bo.Get("r"), c.n * 4), p = Arr(bo.Get("p"), c.n * 3), s = Arr(bo.Get("s"), c.n * 3) });
                    }
                    clips.Add(c);
                }
            }
            map = null;
        }

        static float[] Arr(object o, int want)
        {
            var l = o.AsList(); if (l.Count != want) return new float[0];
            var a = new float[l.Count]; for (int i = 0; i < a.Length; i++) a[i] = (float)l[i].ToNum();
            return a;
        }
    }
}
