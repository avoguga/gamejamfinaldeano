using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace LevantaBoi.UI
{
    /// <summary>
    /// Guia de estilo da UI (REV_UX §c) em constantes: grade 480x270 (a resolucao interna do PSX; o HTML usa 400x225,
    /// aqui tudo e x1,2 nas posicoes e x1 nos tamanhos de pixel), zonas fixas, cores por papel ja em 15 bits e o
    /// conserto de acentos dos textos que chegam sem cedilha.
    /// </summary>
    public static class HudStyle
    {
        public const int W = 480, H = 270, Margem = 7;

        // zonas (REV_UX c.1, escaladas de 400x225)
        public static readonly RectInt ZTopo = new(0, 0, 480, 36);
        public static readonly RectInt ZLetreiro = new(120, 36, 240, 24);
        public static readonly RectInt ZAcao = new(29, 60, 422, 168);
        public static readonly RectInt ZBase = new(0, 228, 480, 42);
        public const int JulgX = 240, JulgY = 238;      // julgamento: centro-baixo, fixo
        public const int LetreiroY = 40;                 // linha do letreiro (carta, causa, historia)

        // cores por papel (c.3), quantizadas em 5 bits por canal (c.7)
        public static readonly Color32 Toque = Q("#4BF0C8"), Segurar = Q("#FF3FA4"), Direcao = Q("#FFD23F"), Perigo = Q("#C8FF3C"),
            Ameaca = Q("#FF3B30"), Ouro = Q("#FFC233"), Creme = Q("#F2E2C4"), Falha = Q("#E8879C"), Tinta = Q("#0B0E1A");
        // apoio (nao sao papeis: sombras, fundos, estados)
        public static readonly Color32 SombraTecla = Q("#8A7A60"), Apagado = Q("#5A5470"), Espelho = Q("#BFE8FF"), Branco = Q("#FFFFFF"),
            DirecaoS = Q("#B08A1C"), CremeS = Q("#C9B48E"), Corda = Q("#3A3050"), Brilho = Q("#FFF6E4"), SegurarFundo = Q("#4A1A38"),
            SegurarBrilho = Q("#FF9FD2"), PautaFundo = Q("#1C1830"), NotaBrilho = Q("#FFF0B0"), BandeiraOff = Q("#2A2440"),
            FormaOff = Q("#4A4468"), EspelhoOff = Q("#2E2A55"), Vinho = Q("#8E1B2C"), PainelRoxo = Q("#2A1745"), PainelEstandarte = Q("#2A0A14"),
            Ligado = Q("#9BE08A"), Cinza = Q("#8A84A0");
        // fita decorativa da carta (sem as cores reservadas de papel)
        public static readonly Color32[] Fita = { Q("#D7263D"), Q("#E8B04A"), Q("#1B4FBF"), Q("#2FBF71"), Q("#FF7A1A"), Q("#7B2CBF") };

        /// <summary>Quantiza para 15 bits (5 por canal), como o PS1.</summary>
        public static Color32 Q(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return Q((Color32)c);
        }

        public static Color32 Q(Color32 c)
        {
            static byte q(byte v) => (byte)Mathf.RoundToInt(Mathf.Round(v * 31f / 255f) * 255f / 31f);
            return new Color32(q(c.r), q(c.g), q(c.b), 255);
        }

        // ------------------------------------------------------------ portugues com acento (REV_UX fix 16)
        static readonly Dictionary<string, string> Acentos = new()
        {
            ["ESPACO"] = "ESPAÇO", ["TUNEL"] = "TÚNEL", ["NAO"] = "NÃO", ["COMECA"] = "COMEÇA", ["COMECAR"] = "COMEÇAR",
            ["BALANCO"] = "BALANÇO", ["LACO"] = "LAÇO", ["LICENCA"] = "LICENÇA", ["SEQUENCIA"] = "SEQUÊNCIA", ["MAOS"] = "MÃOS",
            ["FOLEGO"] = "FÔLEGO", ["CORDAO"] = "CORDÃO", ["CHAPEU"] = "CHAPÉU", ["AUTOMATICO"] = "AUTOMÁTICO", ["DIFICIL"] = "DIFÍCIL",
        };
        static readonly Regex Palavra = new(@"\b(" + string.Join("|", Acentos.Keys) + @")\b", RegexOptions.Compiled);
        static readonly Dictionary<string, string> cache = new();

        /// <summary>Maiusculas + acentos nas palavras conhecidas. Chamar ao receber o texto, nao por quadro.</summary>
        public static string Pt(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            if (cache.TryGetValue(s, out var r)) return r;
            r = Palavra.Replace(s.ToUpperInvariant(), m => Acentos[m.Value]);
            r = r.Replace("POR QUE?", "POR QUÊ?");
            if (cache.Count < 512) cache[s] = r;
            return r;
        }
    }
}
