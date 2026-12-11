using UnityEngine;

namespace LevantaBoi.Core
{
    /// <summary>
    /// Padroes pintados do cenario no PSX Lit (ids 1-9, cinza tingido pela cor do papel, compensado pela media).
    /// O id vem do uv2.y da malha (glTFast inverte o v: id = round((1-v)*255)); 0 ou sem uv2 = liso.
    /// 1-5 (chao/telha) ladrilham em u de mundo; 6-9 (porta, veneziana, janela, azulejo) usam o UV 0..1 da peca.
    /// Uso (CENARIO): PSXPatterns.Apply(mat, kit.patterns, kit.patMean, kit.patTile).
    /// </summary>
    public static class PSXPatterns
    {
        public const string Keyword = "_PSX_PAT";
        static readonly int[] TexIds = new int[10];
        static readonly int MeanA = Shader.PropertyToID("_PatMeanA"), MeanB = Shader.PropertyToID("_PatMeanB"), MeanC = Shader.PropertyToID("_PatMeanC"),
            TileA = Shader.PropertyToID("_PatTileA"), TileB = Shader.PropertyToID("_PatTileB"), TileC = Shader.PropertyToID("_PatTileC"),
            KA = Shader.PropertyToID("_PatKA"), KB = Shader.PropertyToID("_PatKB"), KC = Shader.PropertyToID("_PatKC"), On = Shader.PropertyToID("_PatOn");

        /// <summary>Contraste padrao por id (equivalente ao env.js do protoF para 1-5; pecas de fachada com a media cheia).</summary>
        public static readonly float[] DefaultContrast = { 0, 0.18f, 0.55f, 0.2f, 0.09f, 0.12f, 1, 1, 1, 1 };

        static PSXPatterns() { for (int i = 1; i < 10; i++) TexIds[i] = Shader.PropertyToID("_Pat" + i); }

        /// <param name="patterns">indice = id (0 ignorado)</param>
        /// <param name="mean">luminancia media crua (0..1) de cada padrao; &lt;= 0,05 = 1</param>
        /// <param name="tile">u de mundo por ladrilho (ids 1-5)</param>
        /// <param name="contrast">opcional: 0 = liso, 1 = cinza/media cheio (padrao DefaultContrast)</param>
        public static void Apply(Material m, Texture2D[] patterns, float[] mean, Vector2[] tile, float[] contrast = null)
        {
            if (!m || patterns == null) return;
            float Mn(int i) => mean != null && i < mean.Length && mean[i] > 0.05f ? mean[i] : 1f;
            Vector2 Tl(int i) => tile != null && i < tile.Length && tile[i].x > 0 && tile[i].y > 0 ? tile[i] : new Vector2(2.4f, 2.4f);
            float K(int i) => contrast != null && i < contrast.Length ? contrast[i] : DefaultContrast[i];
            bool any = false;
            for (int i = 1; i < 10; i++)
            {
                var t = i < patterns.Length ? patterns[i] : null;
                if (t) any = true;   // o shader usa sampler_point_repeat inline (ignora o import da textura)
                m.SetTexture(TexIds[i], t ? t : Texture2D.whiteTexture);
            }
            m.SetVector(MeanA, new Vector4(Mn(1), Mn(2), Mn(3), Mn(4)));
            m.SetVector(MeanB, new Vector4(Mn(5), Mn(6), Mn(7), Mn(8)));
            m.SetVector(MeanC, new Vector4(Mn(9), 1, 1, 1));
            Vector2 a = Tl(1), b = Tl(2), c = Tl(3), d = Tl(4), e = Tl(5);
            m.SetVector(TileA, new Vector4(a.x, a.y, b.x, b.y));
            m.SetVector(TileB, new Vector4(c.x, c.y, d.x, d.y));
            m.SetVector(TileC, new Vector4(e.x, e.y, 1, 1));
            m.SetVector(KA, new Vector4(K(1), K(2), K(3), K(4)));
            m.SetVector(KB, new Vector4(K(5), K(6), K(7), K(8)));
            m.SetVector(KC, new Vector4(K(9), 1, 1, 1));
            SetEnabled(m, any);
        }

        public static void SetEnabled(Material m, bool on)
        {
            if (!m) return;
            m.SetFloat(On, on ? 1 : 0);
            if (on) m.EnableKeyword(Keyword); else m.DisableKeyword(Keyword);
        }
    }
}
