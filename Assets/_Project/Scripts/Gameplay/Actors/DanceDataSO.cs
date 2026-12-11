using System;
using System.Collections.Generic;
using LevantaBoi.Core;
using UnityEngine;

namespace LevantaBoi.Gameplay
{
    /// <summary>
    /// dance.json do protoF (ACT.POSES / ACT.MOVES / ALIAS) ja resolvido: cada pose vira um vetor com todas as
    /// chaves de poseKeys (faltando = neutro). Euler em radianos, three.js (a conversao fica no DancePlayer).
    /// Tambem guarda as fitas lidas dos extras dos .glb (o glTFast nao traz extras em runtime).
    /// </summary>
    [CreateAssetMenu(menuName = "LevantaBoi/Danca (dance.json)", fileName = "SO_Danca")]
    public sealed class DanceDataSO : ScriptableObject
    {
        [Serializable] public sealed class Pose { public string id; public float[] v; }
        [Serializable] public sealed class Key { public float t; public string p; public string e = "lin"; }
        [Serializable] public sealed class Move
        {
            public string id;
            public float len = 1, contact, legs = 1, smear;
            public bool loop, hold, byK, hasTremble;
            public Vector2 tremble;
            public List<Key> keys = new();
            public List<Vector2> spin = new();   // (t, voltas)
            public List<Vector2> expr = new();   // (t, expressao)
        }
        [Serializable] public sealed class Alias { public string from, to; }
        [Serializable] public sealed class Ribbon
        {
            public string model, node;
            public float len = 0.5f, width = 0.1f, stiff;
            public Vector3 dir = Vector3.down;   // espaco local da ancora, three.js
            public Color[] colors = new Color[0];
        }

        public string[] keys = new string[0];
        public float[] neutral = new float[0];
        public string[] legKeys = new string[0];
        public float dimThigh = 0.29f, dimShin = 0.27f, dimHip = 0.64f;
        public List<Pose> poses = new();
        public List<Move> moves = new();
        public List<Alias> aliases = new();
        public List<string> boiModes = new();
        public List<Ribbon> ribbons = new();

        [NonSerialized] Dictionary<string, Pose> poseMap;
        [NonSerialized] Dictionary<string, Move> moveMap;
        [NonSerialized] Dictionary<string, string> aliasMap;
        [NonSerialized] Dictionary<string, int> keyMap;

        void OnEnable() => ResetMaps();
        public void ResetMaps() { poseMap = null; moveMap = null; aliasMap = null; keyMap = null; }

        void Maps()
        {
            if (poseMap != null) return;
            poseMap = new Dictionary<string, Pose>(); moveMap = new Dictionary<string, Move>(); aliasMap = new Dictionary<string, string>(); keyMap = new Dictionary<string, int>();
            foreach (var p in poses) if (p != null && p.id != null) poseMap[p.id] = p;
            foreach (var m in moves) if (m != null && m.id != null) moveMap[m.id] = m;
            foreach (var a in aliases) if (a != null && a.from != null) aliasMap[a.from] = a.to;
            for (int i = 0; i < keys.Length; i++) keyMap[keys[i]] = i;
        }

        public int KeyIndex(string k) { Maps(); return k != null && keyMap.TryGetValue(k, out var i) ? i : -1; }
        public float[] PoseValues(string id) { Maps(); return id != null && poseMap.TryGetValue(id, out var p) ? p.v : neutral; }
        public Move GetMove(string id) { Maps(); return id != null && moveMap.TryGetValue(id, out var m) ? m : null; }
        public string ResolveAlias(string id) { Maps(); return id != null && aliasMap.TryGetValue(id, out var to) ? to : id; }

        /// <summary>Fita do .glb (modelo + no); null se nao veio nos extras.</summary>
        public Ribbon FindRibbon(string model, string node)
        {
            Ribbon byNode = null;
            foreach (var r in ribbons)
            {
                if (r == null || r.node != node) continue;
                if (r.model == model) return r;
                byNode ??= r;
            }
            return byNode;
        }

        // ------------------------------------------------------------ importacao
        public void LoadJson(string json)
        {
            var root = MiniJson.Parse(json).AsObj();
            if (root == null) throw new FormatException("dance.json invalido");

            var kl = new List<string>();
            foreach (var k in root.Get("poseKeys").AsList()) if (k is string s) kl.Add(s);
            keys = kl.ToArray();

            var neu = root.Get("neutral").AsObj();
            neutral = new float[keys.Length];
            for (int i = 0; i < keys.Length; i++) neutral[i] = (float)neu.Num(keys[i], 0);

            var lk = new List<string>();
            foreach (var k in root.Get("legKeys").AsList()) if (k is string s) lk.Add(s);
            legKeys = lk.ToArray();

            var dim = root.Get("DIM").AsObj();
            dimThigh = (float)dim.Num("thigh", 0.29); dimShin = (float)dim.Num("shin", 0.27); dimHip = (float)dim.Num("hip", 0.64);

            poses.Clear();
            var P = root.Get("POSES").AsObj();
            if (P != null) foreach (var kv in P) poses.Add(new Pose { id = kv.Key, v = Resolve(kv.Value.AsObj()) });

            moves.Clear();
            var M = root.Get("MOVES").AsObj();
            if (M != null) foreach (var kv in M)
            {
                var o = kv.Value.AsObj(); if (o == null) continue;
                var mv = new Move
                {
                    id = kv.Key, len = (float)o.Num("len", 1), contact = (float)o.Num("contact", 0), legs = (float)o.Num("legs", 1), smear = (float)o.Num("smear", 0),
                    loop = o.Bool("loop"), hold = o.Bool("hold"), byK = o.Bool("byK")
                };
                int ki = 0;
                foreach (var ko in o.Get("keys").AsList())
                {
                    var kd = ko.AsObj(); if (kd == null) continue;
                    var key = new Key { t = (float)kd.Num("t", 0), e = kd.Str("e", "lin") };
                    var pv = kd.Get("p");
                    if (pv is string ps) key.p = ps;
                    else if (pv.AsObj() != null) { key.p = kv.Key + "#" + ki; poses.Add(new Pose { id = key.p, v = Resolve(pv.AsObj()) }); }
                    mv.keys.Add(key); ki++;
                }
                foreach (var s in o.Get("spin").AsList()) { var l = s.AsList(); if (l.Count >= 2) mv.spin.Add(new Vector2((float)l[0].ToNum(), (float)l[1].ToNum())); }
                foreach (var s in o.Get("expr").AsList()) { var l = s.AsList(); if (l.Count >= 2) mv.expr.Add(new Vector2((float)l[0].ToNum(), (float)l[1].ToNum())); }
                var tr = o.Get("tremble").AsList();
                if (tr.Count >= 2) { mv.hasTremble = true; mv.tremble = new Vector2((float)tr[0].ToNum(), (float)tr[1].ToNum()); }
                if (mv.keys.Count > 0) moves.Add(mv);
            }

            aliases.Clear();
            var A = root.Get("ALIAS").AsObj();
            if (A != null) foreach (var kv in A) if (kv.Value is string to) aliases.Add(new Alias { from = kv.Key, to = to });

            boiModes.Clear();
            foreach (var b in root.Get("BOI_MODES").AsList()) if (b is string s && !boiModes.Contains(s)) boiModes.Add(s);

            ResetMaps();
        }

        float[] Resolve(Dictionary<string, object> o)
        {
            var v = new float[keys.Length];
            for (int i = 0; i < keys.Length; i++) v[i] = o != null && o.Has(keys[i]) ? (float)o.Num(keys[i]) : neutral[i];
            return v;
        }
    }
}
