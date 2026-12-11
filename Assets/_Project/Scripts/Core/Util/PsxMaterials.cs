using System.Collections.Generic;
using UnityEngine;

namespace LevantaBoi.Core
{
    /// <summary>Cache de materiais PSX por cor (personagens e props procedurais ate a arte .glb chegar).</summary>
    public static class PsxMaterials
    {
        static readonly Dictionary<(string, Color32, float, float), Material> cache = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => cache.Clear();

        public static Material Char(Color c, float outline = 0.012f, float gold = 0) => Get("LevantaBoi/PSX Char", c, outline, gold);
        public static Material Lit(Color c, float unlit = 0) => Get("LevantaBoi/PSX Lit", c, unlit, 0);

        static Material Get(string shader, Color c, float a, float b)
        {
            var key = (shader, (Color32)c, a, b);
            if (cache.TryGetValue(key, out var m) && m) return m;
            var sh = Shader.Find(shader) ?? Shader.Find("Universal Render Pipeline/Unlit");
            m = new Material(sh) { name = shader.Substring(shader.LastIndexOf('/') + 1) + "_" + ColorUtility.ToHtmlStringRGB(c), enableInstancing = true };
            m.SetColor("_BaseColor", c);
            if (shader.EndsWith("Char")) { m.SetFloat("_Outline", a); m.SetFloat("_GoldFloor", b); }
            else m.SetFloat("_Unlit", a);
            cache[key] = m;
            return m;
        }

        /// <summary>Material de cenario com cor de vertice (malhas combinadas).</summary>
        public static Material VertexLit(float affine = 0, float snap = 1)
        {
            var key = ("vtx", (Color32)new Color(affine, snap, 0, 1), affine, snap);
            if (cache.TryGetValue(key, out var m) && m) return m;
            m = new Material(Shader.Find("LevantaBoi/PSX Lit")) { name = "PSX_Cenario_Vtx" };
            m.SetColor("_BaseColor", Color.white); m.SetFloat("_Affine", affine); m.SetFloat("_SnapK", snap);
            cache[key] = m;
            return m;
        }
    }
}
