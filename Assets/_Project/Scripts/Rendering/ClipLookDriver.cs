using System.Collections.Generic;
using LevantaBoi.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace LevantaBoi.Rendering
{
    /// <summary>
    /// Aplica a paleta/luz do clipe (REV_ARTE §b5-b7, SEC do protoF): luz-chave e hemisferica, rim, nevoa por vertice,
    /// ceu de 3 tons e a paleta da gradacao (env + char, ate 32 cores, OKLab). Troca com blend de 1 s no clip:enter.
    /// </summary>
    public sealed class ClipLookDriver : MonoBehaviour
    {
        public GameEventsSO events;
        public PaletteSetSO palettes;
        public Volume psxVolume;
        public string startPalette = "rua_manha";
        [Tooltip("Escala das intensidades do three.js (protoF) para o gouraud daqui.")]
        public float keyScale = 0.32f, hemiScale = 0.5f;
        public float blendSeconds = 1f;
        [Tooltip("Fator de nevoa por vertice (multiplica perto/longe do protoF, que media em u de mundo de outro tamanho).")]
        public float fogScale = 1f;

        static readonly int KeyColor = Shader.PropertyToID("_PSX_KeyColor"), KeyDir = Shader.PropertyToID("_PSX_KeyDir"),
            HemiSky = Shader.PropertyToID("_PSX_HemiSky"), HemiGround = Shader.PropertyToID("_PSX_HemiGround"), Rim = Shader.PropertyToID("_PSX_Rim"),
            Fog = Shader.PropertyToID("_PSX_Fog"), FogColor = Shader.PropertyToID("_PSX_FogColor"),
            Sky0 = Shader.PropertyToID("_PSX_Sky0"), Sky1 = Shader.PropertyToID("_PSX_Sky1"), Sky2 = Shader.PropertyToID("_PSX_Sky2"),
            Pal = Shader.PropertyToID("_PSX_Pal"), PalLab = Shader.PropertyToID("_PSX_PalLab"), Post = Shader.PropertyToID("_PSX_PostParams");

        struct Look { public Color key, hemiS, hemiG, rim, fog, s0, s1, s2; public Vector3 dir; public float fogN, fogF, dither; }
        Look from, to, cur; float t0 = -10;
        readonly Vector4[] pal = new Vector4[32], lab = new Vector4[32];
        public string Current { get; private set; }

        void OnEnable() { if (events) events.ClipEnter += OnClip; Set(startPalette, true); }
        void OnDisable() { if (events) events.ClipEnter -= OnClip; }

        void OnClip(ClipEvent e) => Set(e.pal ?? e.id, false);

        public void Set(string id, bool instant)
        {
            var p = palettes ? palettes.Get(id) : null;
            if (p == null) return;
            Current = p.id;
            var l = new Look
            {
                key = p.keyColor.linear * (p.keyIntensity * keyScale), dir = p.keyPos.normalized,
                hemiS = p.hemiSky.linear * (p.hemiIntensity * hemiScale), hemiG = p.hemiGround.linear * (p.hemiIntensity * hemiScale),
                rim = new Color(p.rimColor.linear.r, p.rimColor.linear.g, p.rimColor.linear.b, p.rimK),
                fog = p.fogColor.linear, fogN = p.fogNear * fogScale, fogF = p.fogFar * fogScale,
                s0 = (p.sky.Count > 0 ? p.sky[0] : p.fogColor).linear, s1 = (p.sky.Count > 1 ? p.sky[1] : p.fogColor).linear, s2 = (p.sky.Count > 2 ? p.sky[2] : p.fogColor).linear,
                dither = p.night ? 1.5f : 1f,
            };
            from = instant ? l : cur; to = l; t0 = instant ? -10 : Time.unscaledTime;
            // paleta da gradacao: env + char (sem repetir)
            var cols = new List<Color>();
            foreach (var c in p.env) if (!cols.Contains(c) && cols.Count < 32) cols.Add(c);
            foreach (var c in p.chars) if (!cols.Contains(c) && cols.Count < 32) cols.Add(c);
            for (int i = 0; i < 32; i++)
            {
                var c = i < cols.Count ? cols[i].linear : Color.black;
                pal[i] = c; lab[i] = OKLab(c);
            }
            Shader.SetGlobalVectorArray(Pal, pal); Shader.SetGlobalVectorArray(PalLab, lab);
            var post = Shader.GetGlobalVector(Post); post.z = cols.Count; Shader.SetGlobalVector(Post, post);
            if (instant) Push(l);
        }

        void Update()
        {
            float k = blendSeconds <= 0 ? 1 : Mathf.Clamp01((Time.unscaledTime - t0) / blendSeconds);
            k = k * k * (3 - 2 * k);
            cur = new Look
            {
                key = Color.Lerp(from.key, to.key, k), dir = Vector3.Slerp(from.dir, to.dir, k), hemiS = Color.Lerp(from.hemiS, to.hemiS, k), hemiG = Color.Lerp(from.hemiG, to.hemiG, k),
                rim = Color.Lerp(from.rim, to.rim, k), fog = Color.Lerp(from.fog, to.fog, k), fogN = Mathf.Lerp(from.fogN, to.fogN, k), fogF = Mathf.Lerp(from.fogF, to.fogF, k),
                s0 = Color.Lerp(from.s0, to.s0, k), s1 = Color.Lerp(from.s1, to.s1, k), s2 = Color.Lerp(from.s2, to.s2, k), dither = Mathf.Lerp(from.dither, to.dither, k),
            };
            Push(cur);
        }

        void Push(Look l)
        {
            Shader.SetGlobalColor(KeyColor, l.key); Shader.SetGlobalVector(KeyDir, l.dir);
            Shader.SetGlobalColor(HemiSky, l.hemiS); Shader.SetGlobalColor(HemiGround, l.hemiG); Shader.SetGlobalColor(Rim, l.rim);
            Shader.SetGlobalVector(Fog, new Vector4(l.fogN, l.fogF, 1, 0)); Shader.SetGlobalColor(FogColor, l.fog);
            Shader.SetGlobalColor(Sky0, l.s0); Shader.SetGlobalColor(Sky1, l.s1); Shader.SetGlobalColor(Sky2, l.s2);
            var prof = !psxVolume ? null : Application.isPlaying ? psxVolume.profile : psxVolume.sharedProfile;
            if (prof && prof.TryGet<PSXSettings>(out var s)) { s.ditherK.overrideState = true; s.ditherK.value = l.dither; }
            var cam = Camera.main; if (cam) cam.backgroundColor = l.s2;
        }

        static Vector4 OKLab(Color c)
        {
            float l = 0.4122214708f * c.r + 0.5363325363f * c.g + 0.0514459929f * c.b;
            float m = 0.2119034982f * c.r + 0.6806995451f * c.g + 0.1073969566f * c.b;
            float s = 0.0883024619f * c.r + 0.2817188376f * c.g + 0.6299787005f * c.b;
            l = Mathf.Pow(Mathf.Max(l, 0), 1f / 3); m = Mathf.Pow(Mathf.Max(m, 0), 1f / 3); s = Mathf.Pow(Mathf.Max(s, 0), 1f / 3);
            return new Vector4(0.2104542553f * l + 0.7936177850f * m - 0.0040720468f * s, 1.9779984951f * l - 2.4285922050f * m + 0.4505937099f * s, 0.0259040371f * l + 0.7827717662f * m - 0.8086757660f * s, 0);
        }
    }
}
