using System;
using System.Collections.Generic;
using UnityEngine;

namespace LevantaBoi.UI
{
    /// <summary>
    /// Fonte bitmap 1 bit assada de fontes OFL (Tools~/ui/bake_fonts.py) em Resources/UI/Fonts/*.txt. Kit "folheto de
    /// cordel" (UI_REF.md): Cartaz = tipo de madeira de cartaz (titulos, julgamento, carimbos), Texto = corpo (menus, dicas),
    /// Num = numeros. y de desenho = topo da maiuscula (acento sobe acima, cedilha desce abaixo, sem mexer na linha).
    /// Glifo que falta (setas, nota, ponto medio) cai na PixelFont 5x7, centrado na altura da maiuscula.
    /// </summary>
    public sealed class BitmapFont
    {
        struct G { public int ox, oy, adv, w, h; public short[] px; }   // px = pares (x,y) acesos, ja com ox/oy

        public readonly string id;
        public int CapH { get; private set; } = 7;
        public int LineH { get; private set; } = 10;
        int space = 3;
        readonly Dictionary<char, G> glyphs = new();
        public bool Loaded => glyphs.Count > 0;

        BitmapFont(string id) { this.id = id; }

        static readonly Dictionary<string, BitmapFont> cache = new();
        public static BitmapFont Get(string id)
        {
            if (cache.TryGetValue(id, out var f)) return f;
            f = new BitmapFont(id);
            var ta = Resources.Load<TextAsset>("UI/Fonts/" + id);
            if (ta) f.Parse(ta.text); else Debug.LogWarning("[BitmapFont] falta Resources/UI/Fonts/" + id + ".txt (usa a 5x7)");
            cache[id] = f;
            return f;
        }

        public static BitmapFont Cartaz18 => Get("cartaz18");
        public static BitmapFont Cartaz24 => Get("cartaz24");
        public static BitmapFont Cartaz30 => Get("cartaz30");
        public static BitmapFont Cartaz46 => Get("cartaz46");
        public static BitmapFont Texto => Get("texto16");
        public static BitmapFont Num => Get("num20");
        public static BitmapFont Num30 => Get("num30");
        /// <summary>Fonte de JOGO (Bungee, OFL): tudo que e feedback em jogo (EXCELENTE!, COMBO, DANCE DANCE!, placar, ranks).</summary>
        public static BitmapFont Jogo11 => Get("jogo11");
        public static BitmapFont Jogo13 => Get("jogo13");
        public static BitmapFont Jogo14 => Get("jogo14");
        public static BitmapFont Jogo16 => Get("jogo16");
        public static BitmapFont Jogo20 => Get("jogo20");
        public static BitmapFont Jogo26 => Get("jogo26");
        public static BitmapFont Cartaz20 => Get("cartaz20");
        public static BitmapFont Cartaz56 => Get("cartaz56");
        public static BitmapFont Texto13 => Get("texto13");
        public static BitmapFont Jogo18 => Get("jogo18");
        public static BitmapFont Jogo22 => Get("jogo22");
        public static BitmapFont Jogo28 => Get("jogo28");

        void Parse(string text)
        {
            var lines = text.Split('\n');
            var head = lines[0].Trim().Split(' ');
            if (head.Length < 4 || head[0] != "LBFONT") { Debug.LogWarning("[BitmapFont] cabecalho invalido: " + id); return; }
            CapH = int.Parse(head[1]); LineH = int.Parse(head[2]); space = int.Parse(head[3]);
            var buf = new List<short>(256);
            for (int i = 1; i < lines.Length; i++)
            {
                var p = lines[i].Trim().Split(' ');
                if (p.Length < 6) continue;
                var g = new G { ox = int.Parse(p[1]), oy = int.Parse(p[2]), adv = int.Parse(p[3]), w = int.Parse(p[4]), h = int.Parse(p[5]) };
                buf.Clear();
                for (int y = 0; y < g.h && 6 + y < p.Length; y++)
                {
                    ulong row = Convert.ToUInt64(p[6 + y], 16);
                    for (int x = 0; x < g.w; x++)
                        if ((row >> (g.w - 1 - x) & 1UL) != 0) { buf.Add((short)(x + g.ox)); buf.Add((short)(y + g.oy)); }
                }
                g.px = buf.ToArray();
                glyphs[(char)int.Parse(p[0])] = g;
            }
        }

        static char Norm(char ch) => ch == 'º' || ch == 'ª' ? ch : char.ToUpperInvariant(ch);

        public int CharW(char ch)
        {
            if (ch == ' ') return space;
            ch = Norm(ch);
            if (glyphs.TryGetValue(ch, out var g)) return g.adv;
            return PixelFont.CharW(ch) + 2;   // reserva da 5x7
        }

        public int TextW(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            int w = 0; foreach (char ch in s) w += CharW(ch);
            return w;
        }

        /// <summary>Desenha s com a caneta em x e o topo da maiuscula em y. Devolve o x final.</summary>
        public int Draw(IPixelTarget t, string s, int x, int y, Color32 col)
        {
            if (string.IsNullOrEmpty(s)) return x;
            foreach (char raw in s)
            {
                if (raw == ' ') { x += space; continue; }
                char ch = Norm(raw);
                if (glyphs.TryGetValue(ch, out var g))
                {
                    var px = g.px;
                    for (int i = 0; i < px.Length; i += 2) t.Px(x + px[i], y + px[i + 1], col);
                    x += g.adv;
                }
                else
                {   // seta, nota, ponto medio etc.: a 5x7 centrada na maiuscula
                    PixelFont.Draw(t, ch.ToString(), x + 1, y + Mathf.Max(0, (CapH - 7) / 2), col);
                    x += PixelFont.CharW(ch) + 2;
                }
            }
            return x;
        }

        /// <summary>Quebra em linhas de no maximo maxW px.</summary>
        public List<string> Wrap(string s, int maxW)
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

        /// <summary>Caracteres de s que nao tem glifo nem reserva na 5x7 (para os testes).</summary>
        public string Missing(string s)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char raw in s ?? "")
            {
                if (raw == ' ' || raw == '\n') continue;
                char ch = Norm(raw);
                if (!glyphs.ContainsKey(ch) && !PixelFont.Has(ch) && sb.ToString().IndexOf(ch) < 0) sb.Append(ch);
            }
            return sb.ToString();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => cache.Clear();
    }
}
