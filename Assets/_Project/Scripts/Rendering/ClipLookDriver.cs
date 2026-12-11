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
        [Header("Paridade com o protoF PSX (ARTE)")]
        [Tooltip("Nevoa do cenario (env.js uFogP): perto/longe em u do protoF, teto e faixas.")]
        public float envFogNear = 30f, envFogFar = 80f, envFogMax = 0.86f, envFogSteps = 4f;
        [Tooltip("protoF PSX (render.js, tinta 9): ceu do env.js P[clipe] e nevoa continua do 1o clipe da paleta, teto 0,82. Desligado = valores fixos acima + ceu do SEC.")]
        public bool envLookFromClip = true;
        public float envFogMaxClip = 0.82f;
        [Tooltip("0 = cenario com a cor chapada da paleta/vertice (protoF), 1 = gouraud cheio.")]
        [Range(0, 1)] public float envLitK = 0.35f;
        [Tooltip("ditherK de dia / de noite (render.js: 0,8 / 1,5).")]
        public float ditherDay = 0.8f, ditherNight = 1.5f;

        /// <summary>Ajuste de look por clipe (ARTE, polimento): ceu/nevoa no lugar do env do protoF e tinta no cenario de cor exata (pos).</summary>
        [System.Serializable] public sealed class ClipOverride
        {
            public string clip; public Color sky0, sky1, sky2, fog; public Color envTint = Color.white;
            [Tooltip("Elevacao do sol em graus (< 0 = a da paleta). Mais baixo = luz rasante de fim de tarde.")] public float keyElev = -1;
        }
        [Tooltip("Abertura (cortejo 16-48) como fim de tarde: o azul limpo do dia lia menos PSX que o resto (pedido do lider).")]
        public List<ClipOverride> overrides = new()
        {
            new ClipOverride { clip = "cortejo", sky0 = new Color(0.306f, 0.37f, 0.62f), sky1 = new Color(0.78f, 0.6f, 0.62f), sky2 = new Color(0.957f, 0.784f, 0.604f),
                fog = new Color(0.92f, 0.77f, 0.63f), envTint = new Color(1f, 0.92f, 0.82f), keyElev = 22 },
        };

        static readonly int KeyColor = Shader.PropertyToID("_PSX_KeyColor"), KeyDir = Shader.PropertyToID("_PSX_KeyDir"),
            HemiSky = Shader.PropertyToID("_PSX_HemiSky"), HemiGround = Shader.PropertyToID("_PSX_HemiGround"), Rim = Shader.PropertyToID("_PSX_Rim"),
            Fog = Shader.PropertyToID("_PSX_Fog"), FogColor = Shader.PropertyToID("_PSX_FogColor"),
            Sky0 = Shader.PropertyToID("_PSX_Sky0"), Sky1 = Shader.PropertyToID("_PSX_Sky1"), Sky2 = Shader.PropertyToID("_PSX_Sky2"),
            EnvFog = Shader.PropertyToID("_PSX_EnvFog"), EnvLitK = Shader.PropertyToID("_PSX_EnvLitK"), CrowdWarm = Shader.PropertyToID("_PSX_CrowdWarm"),
            Crowd0 = Shader.PropertyToID("_PSX_Crowd0"), Crowd1 = Shader.PropertyToID("_PSX_Crowd1"), Crowd2 = Shader.PropertyToID("_PSX_Crowd2"),
            Pal = Shader.PropertyToID("_PSX_Pal"), PalLab = Shader.PropertyToID("_PSX_PalLab"), PalB = Shader.PropertyToID("_PSX_PalB"), PalLabB = Shader.PropertyToID("_PSX_PalLabB"), Wipe = Shader.PropertyToID("_PSX_Wipe"), EnvTint = Shader.PropertyToID("_PSX_EnvTint"), Post = Shader.PropertyToID("_PSX_PostParams");

        struct Look { public Color key, hemiS, hemiG, rim, fog, s0, s1, s2, tint; public Vector3 dir; public float fogN, fogF, dither, eN, eF, eMax, eSteps; }
        Look from, to, cur; float t0 = -10;
        readonly Vector4[] pal = new Vector4[32], lab = new Vector4[32], palB = new Vector4[32], labB = new Vector4[32];
        int palN, palNB;   // REV_ARTE #21: a paleta anterior fica em _PSX_PalB e o pos troca por mascara Bayer 4x4 durante o blend
        public string Current { get; private set; }

        void OnEnable() { if (events) events.ClipEnter += OnClip; Set(startPalette, true); }
        void OnDisable() { if (events) events.ClipEnter -= OnClip; }

        void OnClip(ClipEvent e) => Set(e.pal ?? e.id, false, e.id);

        public void Set(string id, bool instant) => Set(id, instant, id);

        /// <param name="id">paleta do pos (SEC)</param><param name="clipId">clipe (ceu e nevoa do cenario, env.js)</param>
        public void Set(string id, bool instant, string clipId)
        {
            var p = palettes ? palettes.Get(id) : null;
            if (p == null) return;
            Current = p.id;
            var env = envLookFromClip && palettes ? palettes.Env(clipId) : null;
            var l = new Look
            {
                key = p.keyColor.linear * (p.keyIntensity * keyScale), dir = p.keyPos.normalized,
                hemiS = p.hemiSky.linear * (p.hemiIntensity * hemiScale), hemiG = p.hemiGround.linear * (p.hemiIntensity * hemiScale),
                rim = new Color(p.rimColor.linear.r, p.rimColor.linear.g, p.rimColor.linear.b, p.rimK),
                fog = p.fogColor.linear, fogN = p.fogNear * fogScale, fogF = p.fogFar * fogScale,
                s0 = (p.sky.Count > 0 ? p.sky[0] : p.fogColor).linear, s1 = (p.sky.Count > 1 ? p.sky[1] : p.fogColor).linear, s2 = (p.sky.Count > 2 ? p.sky[2] : p.fogColor).linear,
                dither = p.night ? ditherNight : ditherDay,
                eN = envFogNear, eF = envFogFar, eMax = envFogMax, eSteps = envFogSteps, tint = Color.white,
            };
            if (env != null)
            {
                // protoF PSX: o cenario de cor exata (tinta 9) pega a nevoa do pos com f continuo * 0,82 e o ceu do env.js
                if (env.sky.Count >= 3) { l.s0 = env.sky[0].linear; l.s1 = env.sky[1].linear; l.s2 = env.sky[2].linear; }
                l.fog = env.fogColor.linear; l.eN = env.fogNear; l.eF = env.fogFar; l.eMax = envFogMaxClip; l.eSteps = 0;
            }
            var ov = overrides?.Find(x => x != null && x.clip == clipId);
            if (ov != null)
            {
                l.s0 = ov.sky0.linear; l.s1 = ov.sky1.linear; l.s2 = ov.sky2.linear; l.fog = ov.fog.linear; l.tint = ov.envTint.linear;
                if (ov.keyElev >= 0) { var d = l.dir; var h = new Vector3(d.x, 0, d.z); if (h.sqrMagnitude < 1e-4f) h = Vector3.forward; h.Normalize(); float e = ov.keyElev * Mathf.Deg2Rad; l.dir = (h * Mathf.Cos(e) + Vector3.up * Mathf.Sin(e) * Mathf.Sign(d.y == 0 ? 1 : d.y)).normalized; }
            }
            from = instant ? l : cur; to = l; t0 = instant ? -10 : Time.unscaledTime;
            // paleta da gradacao: env + char (sem repetir)
            var cols = new List<Color>();
            foreach (var c in p.env) if (!cols.Contains(c) && cols.Count < 32) cols.Add(c);
            foreach (var c in p.chars) if (!cols.Contains(c) && cols.Count < 32) cols.Add(c);
            if (instant || palN == 0) { palNB = cols.Count; } else { System.Array.Copy(pal, palB, 32); System.Array.Copy(lab, labB, 32); palNB = palN; }
            for (int i = 0; i < 32; i++)
            {
                var c = i < cols.Count ? cols[i].linear : Color.black;
                pal[i] = c; lab[i] = OKLab(c);
            }
            if (instant || palN == 0) { System.Array.Copy(pal, palB, 32); System.Array.Copy(lab, labB, 32); }
            palN = cols.Count;
            Shader.SetGlobalVectorArray(Pal, pal); Shader.SetGlobalVectorArray(PalLab, lab);
            Shader.SetGlobalVectorArray(PalB, palB); Shader.SetGlobalVectorArray(PalLabB, labB);
            Shader.SetGlobalVector(Wipe, new Vector4(instant ? 1 : 0, palNB, 0, 0));
            // rampa do povo (render.js crowdR); paletas sem rampa usam a de noite do protoF
            Color[] cr = { Hex("#3A3666"), Hex("#5A5688"), Hex("#7E78AC") };
            for (int i = 0; i < 3 && i < p.crowd.Count; i++) cr[i] = p.crowd[i];
            Shader.SetGlobalColor(Crowd0, cr[0].linear); Shader.SetGlobalColor(Crowd1, cr[1].linear); Shader.SetGlobalColor(Crowd2, cr[2].linear);
            bool warmPal = p.id.StartsWith("levanta") || p.id.StartsWith("festa");
            Shader.SetGlobalFloat(CrowdWarm, warmPal ? 0f : 1f);
            var post = Shader.GetGlobalVector(Post); post.z = cols.Count; Shader.SetGlobalVector(Post, post);
            if (instant) Push(l);
        }

        void Update()
        {
            float k = blendSeconds <= 0 ? 1 : Mathf.Clamp01((Time.unscaledTime - t0) / blendSeconds);
            k = k * k * (3 - 2 * k);
            Shader.SetGlobalVector(Wipe, new Vector4(k, palNB, 0, 0));
            cur = new Look
            {
                key = Color.Lerp(from.key, to.key, k), dir = Vector3.Slerp(from.dir, to.dir, k), hemiS = Color.Lerp(from.hemiS, to.hemiS, k), hemiG = Color.Lerp(from.hemiG, to.hemiG, k),
                rim = Color.Lerp(from.rim, to.rim, k), fog = Color.Lerp(from.fog, to.fog, k), fogN = Mathf.Lerp(from.fogN, to.fogN, k), fogF = Mathf.Lerp(from.fogF, to.fogF, k),
                s0 = Color.Lerp(from.s0, to.s0, k), s1 = Color.Lerp(from.s1, to.s1, k), s2 = Color.Lerp(from.s2, to.s2, k), dither = Mathf.Lerp(from.dither, to.dither, k),
                eN = Mathf.Lerp(from.eN, to.eN, k), eF = Mathf.Lerp(from.eF, to.eF, k), eMax = Mathf.Lerp(from.eMax, to.eMax, k), eSteps = k < 0.5f ? from.eSteps : to.eSteps,
                tint = Color.Lerp(from.tint.a > 0 ? from.tint : Color.white, to.tint.a > 0 ? to.tint : Color.white, k),
            };
            Push(cur);
        }

        void Push(Look l)
        {
            Shader.SetGlobalColor(KeyColor, l.key); Shader.SetGlobalVector(KeyDir, l.dir);
            Shader.SetGlobalColor(HemiSky, l.hemiS); Shader.SetGlobalColor(HemiGround, l.hemiG); Shader.SetGlobalColor(Rim, l.rim);
            Shader.SetGlobalVector(Fog, new Vector4(l.fogN, l.fogF, 1, 0)); Shader.SetGlobalColor(FogColor, l.fog);
            Shader.SetGlobalVector(EnvFog, new Vector4(l.eN * fogScale, l.eF * fogScale, l.eMax, l.eSteps)); Shader.SetGlobalFloat(EnvLitK, envLitK);
            Shader.SetGlobalColor(EnvTint, l.tint.a > 0 ? l.tint : Color.white);
            Shader.SetGlobalColor(Sky0, l.s0); Shader.SetGlobalColor(Sky1, l.s1); Shader.SetGlobalColor(Sky2, l.s2);
            var prof = !psxVolume ? null : Application.isPlaying ? psxVolume.profile : psxVolume.sharedProfile;
            if (prof && prof.TryGet<PSXSettings>(out var s)) { s.ditherK.overrideState = true; s.ditherK.value = l.dither; }
            var cam = Camera.main; if (cam) cam.backgroundColor = l.s2;
        }

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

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
