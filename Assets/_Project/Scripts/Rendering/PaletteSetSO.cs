using System;
using System.Collections.Generic;
using LevantaBoi.Core;
using UnityEngine;

namespace LevantaBoi.Rendering
{
    /// <summary>
    /// As paletas por clipe (SEC do render.js do protoF, A1 §3): rampa do cenario, paleta CHAR, luz-chave, hemisferica,
    /// rim, nevoa e ceu. Os nomes e hex nao mudam (REV_ARTE §b5). Gerado de palettes.json pelo importador.
    /// </summary>
    [CreateAssetMenu(menuName = "LevantaBoi/Arte/Paletas por Clipe", fileName = "SO_Paletas")]
    public sealed class PaletteSetSO : ScriptableObject
    {
        public List<PaletteDef> pals = new();
        public List<string> aliasFrom = new(), aliasTo = new();
        [Tooltip("Ceu e nevoa do CENARIO por clipe (env.js P[clipe], envClip do palettes.json). A nevoa e a do 1o clipe de cada paleta (syncPostFog).")]
        public List<EnvLookDef> envLooks = new();

        public EnvLookDef Env(string clipId) => string.IsNullOrEmpty(clipId) ? null : envLooks.Find(x => x.id == clipId);

        public PaletteDef Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var p = pals.Find(x => x.id == id);
            if (p != null) return p;
            int i = aliasFrom.IndexOf(id);
            if (i >= 0) return pals.Find(x => x.id == aliasTo[i]);
            p = pals.Find(x => x.id == id + "_v3");
            return p;
        }

        public void LoadJson(string json)
        {
            var root = MiniJson.Parse(json).AsObj();
            pals.Clear(); aliasFrom.Clear(); aliasTo.Clear();
            if (root.Get("alias") is Dictionary<string, object> al) foreach (var kv in al) { aliasFrom.Add(kv.Key); aliasTo.Add(kv.Value as string); }
            // cenario (env.js): ceu do proprio clipe; nevoa do 1o clipe que usa a mesma paleta (protoF syncPostFog -> RND.setEnvPalette)
            envLooks.Clear();
            var fogByPal = new Dictionary<string, (Color c, float n, float f)>();
            if (root.Get("envClip") is Dictionary<string, object> ec)
                foreach (var kv in ec)
                {
                    var d = kv.Value.AsObj(); if (d == null) continue;
                    var e = new EnvLookDef { id = kv.Key };
                    foreach (var h in d.Get("sky").AsList()) if (h is string s) e.sky.Add(LBMath.Hex(s));
                    var fc = d.Str("fog"); var own = (c: fc != null ? LBMath.Hex(fc) : (e.sky.Count > 2 ? e.sky[2] : Color.gray), n: (float)d.Num("fogN", 16), f: (float)d.Num("fogF", 70));
                    int ai = aliasFrom.IndexOf(kv.Key); string pal = ai >= 0 ? aliasTo[ai] : kv.Key;
                    if (!fogByPal.TryGetValue(pal, out var fg)) fogByPal[pal] = fg = own;
                    e.fogColor = fg.c; e.fogNear = fg.n; e.fogFar = fg.f;
                    envLooks.Add(e);
                }
            foreach (var kv in root.Get("pals").AsObj())
            {
                var d = kv.Value.AsObj();
                var p = new PaletteDef { id = kv.Key };
                foreach (var h in d.Get("env").AsList()) if (h is string s) p.env.Add(LBMath.Hex(s));
                foreach (var h in d.Get("char").AsList()) if (h is string s && s.Length > 0) p.chars.Add(LBMath.Hex(s));
                foreach (var h in d.Get("sky").AsList()) if (h is string s) p.sky.Add(LBMath.Hex(s));
                var key = d.Get("key").AsList(); if (key.Count >= 3) { p.keyColor = LBMath.Hex(key[0] as string); p.keyIntensity = (float)key[1].ToNum(); var v = key[2].AsList(); p.keyPos = new Vector3((float)v[0].ToNum(), (float)v[1].ToNum(), -(float)v[2].ToNum()); }
                var hemi = d.Get("hemi").AsList(); if (hemi.Count >= 3) { p.hemiSky = LBMath.Hex(hemi[0] as string); p.hemiGround = LBMath.Hex(hemi[1] as string); p.hemiIntensity = (float)hemi[2].ToNum(); }
                var rim = d.Get("rim").AsList(); if (rim.Count >= 2) { p.rimColor = LBMath.Hex(rim[0] as string); p.rimK = (float)rim[1].ToNum(); }
                var fog = d.Get("fog").AsList(); if (fog.Count >= 3) { p.fogColor = LBMath.Hex(fog[0] as string); p.fogNear = (float)fog[1].ToNum(); p.fogFar = (float)fog[2].ToNum(); }
                foreach (var h in d.Get("crowd").AsList()) if (h is string s) p.crowd.Add(LBMath.Hex(s));
                p.night = p.id.StartsWith("roda") || p.id.StartsWith("levanta") || p.id.StartsWith("boss") || p.id.Contains("noite") || p.id.StartsWith("apito");
                pals.Add(p);
            }
        }
    }

    [Serializable]
    public sealed class EnvLookDef
    {
        public string id;
        public List<Color> sky = new();   // topo, meio, horizonte (sRGB)
        public Color fogColor = Color.gray;
        public float fogNear = 16, fogFar = 70;
    }

    [Serializable]
    public sealed class PaletteDef
    {
        public string id;
        public List<Color> env = new(), chars = new(), sky = new(), crowd = new();
        public Color keyColor = Color.white, hemiSky = Color.gray, hemiGround = Color.gray, rimColor = Color.white, fogColor = Color.gray;
        public float keyIntensity = 2.6f, hemiIntensity = 1.2f, rimK = 0.55f, fogNear = 14, fogFar = 46;
        public Vector3 keyPos = new(0.3f, 1.4f, -0.7f);
        public bool night;
        public Texture lut;
    }
}
