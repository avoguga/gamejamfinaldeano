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
