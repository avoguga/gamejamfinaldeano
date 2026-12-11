using System.Collections.Generic;
using UnityEngine;

namespace LevantaBoi.UI
{
    /// <summary>
    /// Fonte bitmap 5x7 propria (porte do protoF js/game/font.js): cada glifo = 7 linhas de 5 bits, largura
    /// proporcional (so as colunas acesas), 1 px entre letras, espaco = 3 px. Acentos (2 linhas acima) e cedilha
    /// (2 px abaixo) desenhados por cima da letra base. Sem arquivo de fonte: desenha direto no IPixelTarget.
    /// </summary>
    public static class PixelFont
    {
        public const int CapH = 7;

        static readonly Dictionary<char, int[]> G = new()
        {
            ['A'] = new[] { 14, 17, 17, 31, 17, 17, 17 }, ['B'] = new[] { 30, 17, 17, 30, 17, 17, 30 }, ['C'] = new[] { 14, 17, 16, 16, 16, 17, 14 },
            ['D'] = new[] { 30, 17, 17, 17, 17, 17, 30 }, ['E'] = new[] { 31, 16, 16, 30, 16, 16, 31 }, ['F'] = new[] { 31, 16, 16, 30, 16, 16, 16 },
            ['G'] = new[] { 14, 17, 16, 23, 17, 17, 15 }, ['H'] = new[] { 17, 17, 17, 31, 17, 17, 17 }, ['I'] = new[] { 14, 4, 4, 4, 4, 4, 14 },
            ['J'] = new[] { 7, 2, 2, 2, 2, 18, 12 }, ['K'] = new[] { 17, 18, 20, 24, 20, 18, 17 }, ['L'] = new[] { 16, 16, 16, 16, 16, 16, 31 },
            ['M'] = new[] { 17, 27, 21, 21, 17, 17, 17 }, ['N'] = new[] { 17, 25, 21, 19, 17, 17, 17 }, ['O'] = new[] { 14, 17, 17, 17, 17, 17, 14 },
            ['P'] = new[] { 30, 17, 17, 30, 16, 16, 16 }, ['Q'] = new[] { 14, 17, 17, 17, 21, 18, 13 }, ['R'] = new[] { 30, 17, 17, 30, 20, 18, 17 },
            ['S'] = new[] { 15, 16, 16, 14, 1, 1, 30 }, ['T'] = new[] { 31, 4, 4, 4, 4, 4, 4 }, ['U'] = new[] { 17, 17, 17, 17, 17, 17, 14 },
            ['V'] = new[] { 17, 17, 17, 17, 17, 10, 4 }, ['W'] = new[] { 17, 17, 17, 21, 21, 21, 10 }, ['X'] = new[] { 17, 17, 10, 4, 10, 17, 17 },
            ['Y'] = new[] { 17, 17, 10, 4, 4, 4, 4 }, ['Z'] = new[] { 31, 1, 2, 4, 8, 16, 31 },
            ['0'] = new[] { 14, 17, 19, 21, 25, 17, 14 }, ['1'] = new[] { 4, 12, 4, 4, 4, 4, 14 }, ['2'] = new[] { 14, 17, 1, 2, 4, 8, 31 },
            ['3'] = new[] { 30, 1, 1, 14, 1, 1, 30 }, ['4'] = new[] { 2, 6, 10, 18, 31, 2, 2 }, ['5'] = new[] { 31, 16, 30, 1, 1, 17, 14 },
            ['6'] = new[] { 6, 8, 16, 30, 17, 17, 14 }, ['7'] = new[] { 31, 1, 2, 4, 8, 8, 8 }, ['8'] = new[] { 14, 17, 17, 14, 17, 17, 14 },
            ['9'] = new[] { 14, 17, 17, 15, 1, 2, 12 },
            ['.'] = new[] { 0, 0, 0, 0, 0, 0, 4 }, [','] = new[] { 0, 0, 0, 0, 0, 4, 8 }, ['!'] = new[] { 4, 4, 4, 4, 4, 0, 4 },
            ['?'] = new[] { 14, 17, 1, 2, 4, 0, 4 }, [':'] = new[] { 0, 0, 4, 0, 0, 4, 0 }, [';'] = new[] { 0, 0, 4, 0, 0, 4, 8 },
            ['-'] = new[] { 0, 0, 0, 14, 0, 0, 0 }, ['+'] = new[] { 0, 4, 4, 31, 4, 4, 0 }, ['\''] = new[] { 4, 4, 0, 0, 0, 0, 0 },
            ['"'] = new[] { 10, 10, 0, 0, 0, 0, 0 }, ['('] = new[] { 2, 4, 8, 8, 8, 4, 2 }, [')'] = new[] { 8, 4, 2, 2, 2, 4, 8 },
            ['/'] = new[] { 1, 1, 2, 4, 8, 16, 16 }, ['['] = new[] { 14, 8, 8, 8, 8, 8, 14 }, [']'] = new[] { 14, 2, 2, 2, 2, 2, 14 },
            ['%'] = new[] { 24, 25, 2, 4, 8, 19, 3 }, ['='] = new[] { 0, 0, 31, 0, 31, 0, 0 }, ['*'] = new[] { 0, 21, 14, 31, 14, 21, 0 },
            ['#'] = new[] { 10, 31, 10, 10, 31, 10, 0 }, ['_'] = new[] { 0, 0, 0, 0, 0, 0, 31 }, ['>'] = new[] { 8, 4, 2, 1, 2, 4, 8 },
            ['<'] = new[] { 2, 4, 8, 16, 8, 4, 2 },
            ['←'] = new[] { 0, 4, 8, 31, 8, 4, 0 }, ['→'] = new[] { 0, 4, 2, 31, 2, 4, 0 },     // setas esq / dir
            ['↑'] = new[] { 4, 14, 21, 4, 4, 4, 4 }, ['↓'] = new[] { 4, 4, 4, 4, 21, 14, 4 },     // setas cima / baixo
            ['♪'] = new[] { 6, 5, 4, 4, 12, 28, 24 }, ['♥'] = new[] { 0, 10, 31, 31, 14, 4, 0 }, // nota, coracao
            ['●'] = new[] { 0, 14, 31, 31, 31, 14, 0 }, ['·'] = new[] { 0, 0, 0, 4, 0, 0, 0 },   // bola, ponto medio
        };

        // acentos: 2 linhas acima da letra
        static readonly int[][] Acc = { null, new[] { 2, 4 }, new[] { 8, 4 }, new[] { 4, 10 }, new[] { 13, 22 }, new[] { 10, 0 } };
        const int Agudo = 1, Grave = 2, Circ = 3, Til = 4, Trema = 5, Cedilha = 6;

        static readonly Dictionary<char, (char b, int acc)> Map = new()
        {
            ['Á'] = ('A', Agudo), ['À'] = ('A', Grave), ['Â'] = ('A', Circ), ['Ã'] = ('A', Til),
            ['É'] = ('E', Agudo), ['Ê'] = ('E', Circ), ['Í'] = ('I', Agudo), ['Ó'] = ('O', Agudo),
            ['Ô'] = ('O', Circ), ['Õ'] = ('O', Til), ['Ú'] = ('U', Agudo), ['Ü'] = ('U', Trema), ['Ç'] = ('C', Cedilha),
        };

        struct Glyph { public int[] rows; public int acc, mn, w; }
        static readonly Dictionary<char, Glyph> cache = new();

        static bool TryGet(char ch, out Glyph g)
        {
            if (cache.TryGetValue(ch, out g)) return g.rows != null;
            int[] rows = null; int acc = 0;
            if (G.TryGetValue(ch, out var r)) rows = r;
            else if (Map.TryGetValue(ch, out var m)) { rows = G[m.b]; acc = m.acc; }
            g = new Glyph { rows = rows, acc = acc, mn = 0, w = 3 };
            if (rows != null)
            {
                int mn = 5, mx = -1;
                foreach (var row in rows) for (int c = 0; c < 5; c++) if ((row & (16 >> c)) != 0) { if (c < mn) mn = c; if (c > mx) mx = c; }
                if (mx < 0) { mn = 0; mx = 2; }
                g.mn = mn; g.w = mx - mn + 1;
            }
            cache[ch] = g;
            return rows != null;
        }

        /// <summary>Tem glifo (ou letra base + acento) para ch?</summary>
        public static bool Has(char ch) => TryGet(char.ToUpperInvariant(ch), out _);

        public static int CharW(char ch)
        {
            if (ch == ' ') return 3;
            ch = char.ToUpperInvariant(ch);
            return TryGet(ch, out var g) ? g.w : 3;
        }

        /// <summary>Largura em px (escala 1).</summary>
        public static int TextW(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            int w = 0; foreach (char ch in s) w += CharW(ch) + 1;
            return Mathf.Max(0, w - 1);
        }

        /// <summary>Desenha (maiusculas). y = topo dos 7 px; acento ocupa y-2..y-1, cedilha y+7..y+8.</summary>
        public static int Draw(IPixelTarget t, string s, int x, int y, Color32 col, int scale = 1)
        {
            if (string.IsNullOrEmpty(s)) return x;
            foreach (char raw in s)
            {
                char ch = char.ToUpperInvariant(raw);
                if (ch != ' ' && TryGet(ch, out var g))
                {
                    for (int r = 0; r < 7; r++)
                        for (int c = 0; c < 5; c++)
                            if ((g.rows[r] & (16 >> c)) != 0) Block(t, x + (c - g.mn) * scale, y + r * scale, scale, col);
                    if (g.acc == Cedilha) { Block(t, x + (2 - g.mn) * scale, y + 7 * scale, scale, col); Block(t, x + (1 - g.mn) * scale, y + 8 * scale, scale, col); }
                    else if (g.acc > 0)
                    {
                        var a = Acc[g.acc];
                        for (int r = 0; r < 2; r++) for (int c = 0; c < 5; c++) if ((a[r] & (16 >> c)) != 0) Block(t, x + (c - g.mn) * scale, y + (r - 2) * scale, scale, col);
                    }
                }
                x += (CharW(ch) + 1) * scale;
            }
            return x;
        }

        /// <summary>Contorno de 1 px (4 vizinhos) e o texto por cima.</summary>
        public static void DrawOutlined(IPixelTarget t, string s, int x, int y, Color32 col, Color32 outline, int scale = 1)
        {
            Draw(t, s, x + 1, y, outline, scale); Draw(t, s, x - 1, y, outline, scale);
            Draw(t, s, x, y + 1, outline, scale); Draw(t, s, x, y - 1, outline, scale);
            Draw(t, s, x, y, col, scale);
        }

        /// <summary>Quebra em linhas de no maximo maxW px (escala 1).</summary>
        public static List<string> Wrap(string s, int maxW)
        {
            var lines = new List<string>(); string cur = "";
            foreach (var w in (s ?? "").Split(' '))
            {
                string t = cur.Length > 0 ? cur + " " + w : w;
                if (TextW(t) > maxW && cur.Length > 0) { lines.Add(cur); cur = w; } else cur = t;
            }
            if (cur.Length > 0) lines.Add(cur);
            return lines;
        }

        static void Block(IPixelTarget t, int x, int y, int s, Color32 c)
        {
            if (s == 1) { t.Px(x, y, c); return; }
            for (int j = 0; j < s; j++) for (int i = 0; i < s; i++) t.Px(x + i, y + j, c);
        }
    }
}
