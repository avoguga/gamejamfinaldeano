using System;
using System.Collections.Generic;
using UnityEngine;

namespace LevantaBoi.Core
{
    /// <summary>
    /// Os CLIPES do PLANO_V3 (js/data/clips.js): cada clipe e a animacao-mestra de um trecho da musica, com a trilha
    /// de camera em chaves presas a batidas. Gerado pelo importador (LevantaBoi > Importar dados do protoF).
    /// </summary>
    [CreateAssetMenu(menuName = "LevantaBoi/Cinema/Conjunto de Clipes", fileName = "SO_Clipes")]
    public sealed class ClipSetSO : ScriptableObject
    {
        public List<ClipDef> clips = new();

        [NonSerialized] List<CameraKey> flat;

        public ClipDef At(double sb)
        {
            for (int i = clips.Count - 1; i >= 0; i--) if (sb >= clips[i].b0) return clips[i];
            return clips.Count > 0 ? clips[0] : null;
        }

        public ClipDef ById(string id) => clips.Find(c => c.id == id);

        /// <summary>Chave ativa em sb, a anterior (para blend) e o progresso do blend 0..1.</summary>
        public (CameraKey key, CameraKey prev, float k) CamAt(double sb)
        {
            if (flat == null) Rebuild();
            if (flat.Count == 0) return (null, null, 1);
            int idx = 0;
            for (int j = 0; j < flat.Count; j++) { if (flat[j].b <= sb + 1e-6) idx = j; else break; }
            var key = flat[idx]; var prev = idx > 0 ? flat[idx - 1] : null;
            float k = key.blend > 0 && prev != null ? Mathf.Clamp01((float)((sb - key.b) / key.blend)) : 1f;
            return (key, prev, k);
        }

        public void Rebuild()
        {
            flat = new List<CameraKey>();
            for (int i = 0; i < clips.Count - 1; i++) if (clips[i].b1 > clips[i + 1].b0) clips[i].b1 = clips[i + 1].b0;
            foreach (var c in clips) for (int i = 0; i < c.cam.Count; i++) { c.cam[i].clipId = c.id; c.cam[i].uid = c.id + ":" + i; flat.Add(c.cam[i]); }
            flat.Sort((a, b) => a.b.CompareTo(b.b));
        }


        /// <summary>Le o clips.json exportado do protoF (js/data/clips.js). Clipes sem b0 (o LEVANTA, em lv) ficam de fora.</summary>
        public const double LV = 352;

        public void LoadJson(string json)
        {
            clips.Clear();
            foreach (var o in MiniJson.Parse(json).AsList())
            {
                var d = o.AsObj();
                // o Levanta e a Festa vem em batidas relativas ao LV (protoF GM.LV: 352)
                bool lvClip = !(d.Get("b0") is double) && d.Get("lv0") is double;
                if (!lvClip && !(d.Get("b0") is double)) continue;
                double b0 = lvClip ? LV + d.Num("lv0") : d.Num("b0");
                double b1 = d.Get("b1") is double ? d.Num("b1") : d.Get("lv1") is double ? LV + d.Num("lv1") : 1e5;
                var c = new ClipDef { id = d.Str("id"), title = d.Str("title"), mec = d.Str("mec"), pal = d.Str("pal"), b0 = b0, b1 = b1 };
                foreach (var k in d.Get("check").AsList()) c.check.Add(k.ToNum());
                foreach (var e in d.Get("eventos").AsList()) { var ed = e.AsObj(); c.eventos.Add(new ClipEventDef { b = ed.Num("b"), tipo = ed.Str("tipo"), id = ed.Str("id"), side = (int)ed.Num("side") }); }
                foreach (var k in d.Get("cam").AsList())
                {
                    var q = k.AsObj(); bool lvKey = !q.Has("b") && q.Get("lv") is double; if (!q.Has("b") && !lvKey) continue;
                    var key = new CameraKey { b = lvKey ? LV + q.Num("lv") : q.Num("b"), mode = q.Str("mode", "chase"), cut = q.Bool("cut"), blend = (float)q.Num("blend"), via = q.Str("via"), side = q.Has("side") ? (int)q.Num("side") : 1, center = q.Str("center") };
                    float F(string n) => q.Has(n) && q[n] is double v ? (float)v : float.NaN;
                    key.dist = F("dist"); key.h = q.Has("h0") ? F("h0") : F("h"); key.h1 = F("h1");
                    if (q.Get("lvEnd") is double) key.bEnd = LV + q.Num("lvEnd"); else if (q.Get("bEnd") is double) key.bEnd = q.Num("bEnd"); key.fov = F("fov"); key.ty = F("ty"); key.look = F("look"); key.elev = F("elev");
                    key.drift = q.Has("drift") ? (float)q.Num("drift") : 0; key.bob = q.Has("bob") ? (float)q.Num("bob") : 0; key.yawRate = q.Has("yawRate") ? (float)q.Num("yawRate") : 0;
                    key.flip = q.Bool("flip"); if (q.Has("step")) key.ringStep = (float)q.Num("step"); if (q.Has("lead")) key.lead = (float)q.Num("lead"); if (q.Has("dir")) key.dir = (float)q.Num("dir");
                    if (q.Has("yaw")) { if (q.Get("yaw") is List<object> ya) { key.yaw = (float)ya[0].ToNum(); key.yaw2 = (float)ya[1].ToNum(); } else key.yaw = F("yaw"); }
                    if (q.Has("fov2")) key.fov2 = F("fov2");
                    if (q.Get("dolly") is List<object> dl) { key.dolly0 = (float)dl[0].ToNum(); key.dolly1 = (float)dl[1].ToNum(); }
                    if (q.Get("poses") is List<object> ps) { key.poses = new string[ps.Count]; for (int i = 0; i < ps.Count; i++) key.poses[i] = ps[i] as string; }
                    if (q.Get("sway") is Dictionary<string, object> sw) { key.swayDeg = (float)sw.Num("deg"); key.swayBeats = (float)sw.Num("beats", 8); }
                    if (q.Get("crane") is Dictionary<string, object> cr) { key.craneB0 = (float)cr.Num("b0"); key.craneB1 = (float)cr.Num("b1"); key.craneStep = (float)cr.Num("step"); }
                    c.cam.Add(key);
                }
                clips.Add(c);
            }
            clips.Sort((a, b) => a.b0.CompareTo(b.b0));
            for (int i = 0; i < clips.Count; i++) clips[i].bEndHint = i + 1 < clips.Count ? clips[i + 1].b0 : clips[i].b1;
            // hero/orbit usam o fim do clipe como bEnd
            foreach (var c in clips) foreach (var k in c.cam) if (double.IsNaN(k.bEnd)) k.bEnd = c.bEndHint;
            flat = null;
        }

        void OnEnable() => flat = null;
        void OnValidate() => flat = null;
    }

    [Serializable]
    public sealed class ClipDef
    {
        public string id, title, mec, pal;
        public double b0, b1;
        public List<CameraKey> cam = new();
        public List<double> check = new();
        public List<ClipEventDef> eventos = new();
        [NonSerialized] public double bEndHint;
    }

    [Serializable]
    public sealed class ClipEventDef { public double b; public string tipo, id; public int side; }

    /// <summary>Chave de camera (PLANO_V3 §2-3). Campos opcionais: NaN = nao definido (usa o padrao do modo).</summary>
    [Serializable]
    public sealed class CameraKey
    {
        public double b;
        public string mode = "chase";
        public bool cut;
        public float blend;
        public string via;              // "arc" | "over" | null
        public int side = 1;
        public string[] poses = { "default" };
        public float swayDeg, swayBeats;
        public float craneB0 = float.NaN, craneB1, craneStep;
        public float h1 = float.NaN;   // ride: altura no fim (h e a do comeco)
        public float dist = float.NaN, h = float.NaN, fov = float.NaN, fov2 = float.NaN, ty = float.NaN, look = float.NaN;
        public float lead, dir = 1, yaw = float.NaN, yaw2 = float.NaN, elev = float.NaN, elev2 = float.NaN;
        public float drift, ringStep = 22.5f, bob, yawRate, dolly0, dolly1;
        public bool flip;
        public string center;
        public double bEnd = double.NaN;
        [NonSerialized] public string clipId, uid;

        public static float Or(float v, float def) => float.IsNaN(v) ? def : v;
    }
}
