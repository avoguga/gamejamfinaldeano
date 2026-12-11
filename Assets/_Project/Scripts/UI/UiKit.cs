using System.Collections.Generic;
using LevantaBoi.Core;
using UnityEngine;

namespace LevantaBoi.UI
{
    /// <summary>
    /// Kit "FOLHETO DE CORDEL" (ideias/v4/UI_REF.md): pecas desenhadas em codigo no PixelCanvas, no mundo grafico do folguedo.
    /// Papel de folheto com borda talhada, faixa de chita, cordao de bandeirinhas, fita do chapeu (foco do menu), espelho,
    /// tecla creme com lateral, estrela das notas e carimbo. Tudo pixel inteiro, cor 15 bits, sem alfa parcial.
    /// Aleatorio so por hash da posicao (o mesmo desenho todo quadro, sem alocar).
    /// </summary>
    public static class UiKit
    {
        // ------------------------------------------------------------ cores do kit (moldura; as de papel de jogo ficam no HudStyle)
        public static readonly Color32 Papel = HudStyle.Creme, PapelS = HudStyle.CremeS, PapelE = HudStyle.Q("#A88E66"), Tinta = HudStyle.Tinta,
            Vinho = HudStyle.Vinho, Verm = HudStyle.Q("#D7263D"), Ouro = HudStyle.Ouro, OuroS = HudStyle.DirecaoS, Azul = HudStyle.Q("#1B4FBF"),
            Verde = HudStyle.Q("#2FBF71"), Laranja = HudStyle.Q("#FF7A1A"), Roxo = HudStyle.Q("#7B2CBF"), Rosa = HudStyle.Segurar,
            Branco = HudStyle.Branco, Espelho = HudStyle.Espelho, EspelhoOff = HudStyle.EspelhoOff, Cinza = HudStyle.Cinza;
        static readonly Color32[] Bandeiras = { Verm, Ouro, Azul, Verde, Laranja, Roxo, Rosa };

        /// <summary>MOVIMENTO REDUZIDO (a opcao REDUZIR MOVIMENTO): sem balanco, sem tremida, pulsos viram troca de cor.</summary>
        public static bool ReduceMotion => GameOptions.ReduceShake;

        static uint Hash(int x, int y, int s)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + s * 2147483647);
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }
        }
        static bool Chance(int x, int y, int s, float p) => (Hash(x, y, s) & 0xFFFF) < p * 65536f;

        // ------------------------------------------------------------ texto
        sealed class Offset : IPixelTarget
        {
            public PixelCanvas cv; public int dx, dy; public Color32 c;
            public void Px(int x, int y, Color32 _) => cv.Px(x + dx, y + dy, c);
        }
        static readonly Offset off = new();

        public static int TextW(BitmapFont f, string s) => f != null && f.Loaded ? f.TextW(s) : PixelFont.TextW(s);

        /// <summary>
        /// Texto numa fonte do kit. y = topo da maiuscula. outline = contorno de 1 px em tinta (8 vizinhos);
        /// shadow = sombra solida deslocada (sh px para baixo e para a direita), como o registro fora do cartaz de festa.
        /// </summary>
        public static int Text(PixelCanvas cv, BitmapFont f, string s, int x, int y, Color32 col, TextAlign al = TextAlign.Left,
                               bool outline = true, Color32? shadow = null, int sh = 2)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            if (f == null || !f.Loaded) { cv.Text(s, x, y, col, al, 1, outline); return PixelFont.TextW(s); }
            int w = f.TextW(s);
            if (al == TextAlign.Center) x -= w / 2; else if (al == TextAlign.Right) x -= w;
            off.cv = cv;
            if (shadow.HasValue)
            {
                off.c = shadow.Value;
                for (int k = 1; k <= sh; k++) { off.dx = k + (outline ? 1 : 0); off.dy = k + (outline ? 1 : 0); f.Draw(off, s, x, y, default); }
            }
            if (outline)
            {
                off.c = Tinta;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        if (dx != 0 || dy != 0) { off.dx = dx; off.dy = dy; f.Draw(off, s, x, y, default); }
            }
            f.Draw(cv, s, x, y, col);
            return w;
        }

        // ------------------------------------------------------------ papel de folheto
        /// <summary>
        /// Folheto de cordel: borda de tinta de 2 px com entalhes de goiva, papel creme com fibras, filete interno de tinta
        /// (com falhas) e sombra solida de 2 px (impressao deslocada).
        /// </summary>
        public static void Paper(PixelCanvas cv, int x, int y, int w, int h, int seed = 1, bool frame = true, Color32? fill = null, bool shadow = true)
        {
            var fc = fill ?? Papel;
            if (shadow) { cv.Rect(x + 2, y + h, w, 2, Tinta); cv.Rect(x + w, y + 2, 2, h, Tinta); }
            cv.Rect(x, y + 1, w, h - 2, Tinta);
            for (int i = x + 1; i < x + w - 1; i++)
            {   // a borda de cima e de baixo nao e reta: entalhes de 1 px
                if (!Chance(i, y, seed, 0.18f)) cv.Px(i, y, Tinta);
                if (!Chance(i, y + h, seed, 0.18f)) cv.Px(i, y + h - 1, Tinta);
            }
            cv.Rect(x + 2, y + 2, w - 4, h - 4, fc);
            if (fc.r == Papel.r && fc.g == Papel.g && fc.b == Papel.b)
                for (int j = y + 3; j < y + h - 3; j++)
                    for (int i = x + 3; i < x + w - 3; i++)
                        if ((Hash(i, j, seed + 7) & 63) == 0) cv.Px(i, j, PapelS);   // fibras
            if (!frame) return;
            for (int i = x + 4; i < x + w - 4; i++)
            {
                if (!Chance(i, 0, seed + 3, 0.06f)) cv.Px(i, y + 4, Tinta);
                if (!Chance(i, 1, seed + 3, 0.06f)) cv.Px(i, y + h - 5, Tinta);
            }
            for (int j = y + 4; j < y + h - 4; j++)
            {
                if (!Chance(0, j, seed + 5, 0.06f)) cv.Px(x + 4, j, Tinta);
                if (!Chance(1, j, seed + 5, 0.06f)) cv.Px(x + w - 5, j, Tinta);
            }
        }

        /// <summary>Placa escura de leitura (tinta em xadrez 75%) atras de texto sobre a cena.</summary>
        public static void Plate(PixelCanvas cv, int x, int y, int w, int h, float k = 0.75f) => cv.Dither(x, y, w, h, Tinta, k);

        // ------------------------------------------------------------ chita (ladrilho 16x16)
        static Color32[] chita;
        static Color32[] ChitaTile()
        {
            if (chita != null) return chita;
            var t = new Color32[256];
            for (int i = 0; i < 256; i++) t[i] = Verm;
            void P(int x, int y, Color32 c) => t[((y % 16 + 16) % 16) * 16 + (x % 16 + 16) % 16] = c;
            void Flor(int cx, int cy, Color32 pet, Color32 mid)
            {
                int[] d = { 0, -2, 0, 2, -2, 0, 2, 0, -1, -1, 1, -1, -1, 1, 1, 1, 0, -1, 0, 1, -1, 0, 1, 0 };
                for (int i = 0; i < d.Length; i += 2) P(cx + d[i], cy + d[i + 1], pet);
                P(cx, cy, mid);
            }
            P(7, 4, Verde); P(8, 5, Verde); P(6, 5, Verde); P(7, 12, Verde); P(6, 11, Verde); P(8, 11, Verde);
            Flor(3, 4, Branco, Ouro); Flor(11, 12, Ouro, Azul);
            P(12, 3, Azul); P(4, 12, Branco); P(8, 8, Ouro);
            return chita = t;
        }

        /// <summary>Faixa de chita com filete de tinta em cima e embaixo. ox desloca o padrao (rolar no tempo).</summary>
        public static void Chita(PixelCanvas cv, int x, int y, int w, int h, int ox = 0, bool filete = true)
        {
            var t = ChitaTile();
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                    cv.Px(x + i, y + j, t[(j & 15) * 16 + ((i + ox) & 15)]);
            if (filete) { cv.Rect(x, y - 1, w, 1, Tinta); cv.Rect(x, y + h, w, 1, Tinta); }
        }

        // ------------------------------------------------------------ bandeirinhas
        /// <summary>Cordao de bandeirinhas de x0 a x1 (barriga de sag px). phase balanca as pontas (desligado no movimento reduzido).</summary>
        public static void Bandeirinhas(PixelCanvas cv, int x0, int x1, int y, float phase, int step = 16, int sag = 8)
        {
            int n = Mathf.Max(2, (x1 - x0) / step + 1);
            int Ry(int x) { float t = (x - x0) / (float)Mathf.Max(1, x1 - x0); return y + Mathf.RoundToInt(sag * 4 * t * (1 - t)); }
            for (int x = x0; x <= x1; x++) cv.Px(x, Ry(x), Tinta);
            for (int i = 0; i < n - 1; i++)
            {
                int fx = x0 + i * step, fy = Ry(fx + step / 2);
                int sw = ReduceMotion ? 0 : Mathf.RoundToInt(1.5f * Mathf.Sin(phase + i * 0.9f));
                Tri(cv, fx + 2, fy + 1, fx + step - 2, fy + 1, fx + step / 2 + sw, fy + 10, Bandeiras[i % Bandeiras.Length], true);
            }
        }

        /// <summary>Triangulo cheio (com contorno de tinta opcional).</summary>
        public static void Tri(PixelCanvas cv, int ax, int ay, int bx, int by, int cx, int cy, Color32 c, bool outline)
        {
            int x0 = Mathf.Min(ax, Mathf.Min(bx, cx)), x1 = Mathf.Max(ax, Mathf.Max(bx, cx));
            int y0 = Mathf.Min(ay, Mathf.Min(by, cy)), y1 = Mathf.Max(ay, Mathf.Max(by, cy));
            static float E(float px, float py, float qx, float qy, float rx, float ry) => (qx - px) * (ry - py) - (qy - py) * (rx - px);
            float area = E(ax, ay, bx, by, cx, cy); if (Mathf.Abs(area) < 0.5f) return;
            for (int j = y0; j <= y1; j++)
                for (int i = x0; i <= x1; i++)
                {
                    float px = i + 0.5f, py = j + 0.5f;
                    float w0 = E(bx, by, cx, cy, px, py), w1 = E(cx, cy, ax, ay, px, py), w2 = E(ax, ay, bx, by, px, py);
                    bool inside = area > 0 ? (w0 >= 0 && w1 >= 0 && w2 >= 0) : (w0 <= 0 && w1 <= 0 && w2 <= 0);
                    if (inside) cv.Px(i, j, c);
                }
            if (outline) { cv.Line(ax, ay, bx, by, Tinta); cv.Line(bx, by, cx, cy, Tinta); cv.Line(cx, cy, ax, ay, Tinta); }
        }

        // ------------------------------------------------------------ fita (foco do menu), espelho, estrela, check
        /// <summary>Fita do chapeu: barra com rabo em V nas duas pontas e uma sombra de 1 px. (x,y,w,h) = miolo.</summary>
        public static void Ribbon(PixelCanvas cv, int x, int y, int w, int h, Color32 c, Color32 cs)
        {
            int mid = h / 2;
            for (int j = 0; j < h; j++)
            {
                int notch = Mathf.Abs(j - mid) >= mid ? 0 : 5 - Mathf.RoundToInt(5f * Mathf.Abs(j - mid) / Mathf.Max(1, mid));
                cv.Rect(x - 6 + notch, y + j, w + 12 - 2 * notch, 1, c);
            }
            cv.Rect(x - 6, y + h, w + 12, 1, cs);
        }

        /// <summary>Espelho do chapeu (losango): azul-espelho com brilho; apagado = escuro e rachado.</summary>
        public static void Gem(PixelCanvas cv, int cx, int cy, int r, bool on)
        {
            for (int j = -r - 1; j <= r + 1; j++) { int w = r + 1 - Mathf.Abs(j); cv.Rect(cx - w, cy + j, 2 * w + 1, 1, Tinta); }
            for (int j = -r; j <= r; j++) { int w = r - Mathf.Abs(j); cv.Rect(cx - w, cy + j, 2 * w + 1, 1, on ? Espelho : EspelhoOff); }
            if (on) { cv.Rect(cx - 1, cy - r + 2, 2, 1, Branco); cv.Px(cx - 2, cy - r + 3, Branco); }
            else { cv.Px(cx, cy - 1, Cinza); cv.Px(cx + 1, cy, Cinza); cv.Px(cx, cy + 1, Cinza); }
        }

        /// <summary>Estrela de 5 pontas cheia (cor) com contorno; vazia = so contorno sobre papel.</summary>
        public static void Star(PixelCanvas cv, int cx, int cy, int r, Color32 fill, Color32 outline, bool filled = true)
        {
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = -Mathf.PI / 2 + i * Mathf.PI / 5, rr = i % 2 == 0 ? r : r * 0.46f;
                pts[i] = new Vector2(cx + rr * Mathf.Cos(a), cy + rr * Mathf.Sin(a));
            }
            bool In(float px, float py)
            {
                bool c = false;
                for (int i = 0, j = 9; i < 10; j = i++)
                    if ((pts[i].y > py) != (pts[j].y > py) && px < (pts[j].x - pts[i].x) * (py - pts[i].y) / (pts[j].y - pts[i].y) + pts[i].x) c = !c;
                return c;
            }
            for (int j = cy - r - 1; j <= cy + r + 1; j++)
                for (int i = cx - r - 1; i <= cx + r + 1; i++)
                {
                    bool me = In(i + 0.5f, j + 0.5f);
                    bool edge = !me && (In(i + 1.5f, j + 0.5f) || In(i - 0.5f, j + 0.5f) || In(i + 0.5f, j + 1.5f) || In(i + 0.5f, j - 0.5f));
                    if (edge) cv.Px(i, j, outline);
                    else if (me && filled) cv.Px(i, j, fill);
                }
        }

        /// <summary>Visto (check) de 10x8 px, traco de 2.</summary>
        public static void Check(PixelCanvas cv, int x, int y, Color32 c)
        {
            int[] d = { 0, 3, 1, 4, 2, 5, 3, 4, 4, 3, 5, 2, 6, 1, 7, 0 };
            for (int i = 0; i < d.Length; i += 2) cv.Rect(x + d[i], y + d[i + 1], 2, 2, c);
        }

        // ------------------------------------------------------------ teclas
        static readonly Dictionary<string, PixelSprite> memo = new();

        /// <summary>
        /// Tecla creme do kit: contorno de tinta, face creme, lateral de 3 px (afunda 2 px no pressed), rotulo na fonte Texto.
        /// Altura 22 (19 + lateral). minW = largura minima.
        /// </summary>
        public static PixelSprite Key(string label, bool pressed = false, int minW = 30, Color32? face = null, Color32? side = null)
        {
            var f = BitmapFont.Texto; bool bf = f.Loaded;
            string k = "k" + label + pressed + minW + (face.HasValue ? face.Value.r + "," + face.Value.g : "");
            if (memo.TryGetValue(k, out var s)) return s;
            int lw = bf ? f.TextW(label) : PixelFont.TextW(label), ch = bf ? f.CapH : 7;
            int w = Mathf.Max(minW, lw + 14), h = ch + 8, off = pressed ? 2 : 0;
            s = new PixelSprite(w, h + 3);
            var fc = face ?? Papel; var sc = side ?? PapelE;
            s.Rect(0, off, w, h + 3 - off, Tinta);
            s.Rect(1, h - 1, w - 2, 3 - off, sc);
            s.Rect(1, 1 + off, w - 2, h - 2, fc);
            s.Rect(2, 1 + off, w - 4, 1, Branco);
            int tx = w / 2 - lw / 2, ty = 4 + off;
            if (bf) f.Draw(s, label, tx, ty, Tinta); else PixelFont.Draw(s, label, tx, ty, Tinta);
            return memo[k] = s;
        }

        /// <summary>Tecla de seta amarela (direcao) 20x22 com a seta desenhada grossa. dir = L R U D.</summary>
        public static PixelSprite Arrow(char dir, bool pressed = false)
        {
            string k = "a" + dir + pressed;
            if (memo.TryGetValue(k, out var s)) return s;
            const int w = 20, h = 19; int off = pressed ? 2 : 0;
            s = new PixelSprite(w, h + 3);
            s.Rect(0, off, w, h + 3 - off, Tinta);
            s.Rect(1, h - 1, w - 2, 3 - off, HudStyle.DirecaoS);
            s.Rect(1, 1 + off, w - 2, h - 2, HudStyle.Direcao);
            s.Rect(2, 1 + off, w - 4, 1, HudStyle.Brilho);
            int cx = w / 2, cy = 8 + off;
            for (int i = 0; i < 5; i++)
            {   // ponta (triangulo 5 px) + haste (3 px)
                switch (dir)
                {
                    case 'L': s.Rect(cx - 5 + i, cy - i, 1, 2 * i + 1, Tinta); break;
                    case 'R': s.Rect(cx + 5 - i, cy - i, 1, 2 * i + 1, Tinta); break;
                    case 'U': s.Rect(cx - i, cy - 5 + i, 2 * i + 1, 1, Tinta); break;
                    default: s.Rect(cx - i, cy + 5 - i, 2 * i + 1, 1, Tinta); break;
                }
            }
            if (dir == 'L') s.Rect(cx, cy - 1, 6, 3, Tinta);
            else if (dir == 'R') s.Rect(cx - 5, cy - 1, 6, 3, Tinta);
            else if (dir == 'U') s.Rect(cx - 1, cy, 3, 6, Tinta);
            else s.Rect(cx - 1, cy - 5, 3, 6, Tinta);
            return memo[k] = s;
        }

        /// <summary>Dica de rodape: tecla + texto creme. Devolve a largura usada. y = topo da tecla.</summary>
        public static int KeyHint(PixelCanvas cv, int x, int y, string key, string text, Color32? col = null)
        {
            var k = key.Length == 1 && "←→↑↓".IndexOf(key[0]) >= 0 ? Arrow(key == "←" ? 'L' : key == "→" ? 'R' : key == "↑" ? 'U' : 'D') : Key(key);
            cv.Blit(k, x, y);
            int w = k.w + 5;
            var f = BitmapFont.Texto;
            w += Text(cv, f, text, x + w, y + 4, col ?? Papel);
            return w;
        }


        // ------------------------------------------------------------ cue unico (playtest 1)
        static readonly int[] Bayer4 = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

        /// <summary>Anel (coroa circular) de raio r e espessura th, cobertura k em xadrez ordenado (fade sem alfa).</summary>
        public static void Annulus(PixelCanvas cv, int cx, int cy, float r, float th, Color32 c, float k = 1f)
        {
            if (k <= 0.02f || r <= 0) return;
            float r0 = Mathf.Max(0, r - th / 2f), r1 = r + th / 2f; int R = Mathf.CeilToInt(r1) + 1;
            float a0 = r0 * r0, a1 = r1 * r1;
            for (int j = -R; j <= R; j++)
                for (int i = -R; i <= R; i++)
                {
                    float d = (i + 0.5f) * (i + 0.5f) + (j + 0.5f) * (j + 0.5f);
                    if (d < a0 || d > a1) continue;
                    int x = cx + i, y = cy + j;
                    if (k < 0.97f && (Bayer4[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f >= k) continue;
                    cv.Px(x, y, c);
                }
        }

        /// <summary>Anel com contorno de tinta de 1 px dos dois lados.</summary>
        public static void InkRing(PixelCanvas cv, int cx, int cy, float r, float th, Color32 c, float k = 1f)
        {
            Annulus(cv, cx, cy, r, th + 2, Tinta, k);
            Annulus(cv, cx, cy, r, th, c, k);
        }

        /// <summary>Tecla pequena (rotulo 5x7) que cabe dentro do aro do cue: ESPACO = 42x15 (+3 de lateral).</summary>
        public static PixelSprite SmallKey(string label, bool pressed = false, bool lit = false)
        {
            string k = "sk" + label + pressed + lit;
            if (memo.TryGetValue(k, out var s)) return s;
            int lw = PixelFont.TextW(label), w = lw + 10, h = 13, off = pressed ? 2 : 0;
            s = new PixelSprite(w, h + 3);
            s.Rect(0, off, w, h + 3 - off, Tinta);
            s.Rect(1, h - 1, w - 2, 3 - off, PapelE);
            s.Rect(1, 1 + off, w - 2, h - 2, lit ? HudStyle.Brilho : Papel);
            s.Rect(2, 1 + off, w - 4, 1, Branco);
            PixelFont.Draw(s, label, w / 2 - lw / 2, 3 + off, Tinta);
            return memo[k] = s;
        }

        // ------------------------------------------------------------ carimbo
        sealed class Mask : IPixelTarget
        {
            public readonly int w, h; public readonly bool[] m;
            public Mask(int w, int h) { this.w = w; this.h = h; m = new bool[w * h]; }
            public void Px(int x, int y, Color32 c) { if ((uint)x < (uint)w && (uint)y < (uint)h) m[y * w + x] = true; }
            public void Rect(int x, int y, int rw, int rh) { for (int j = 0; j < rh; j++) for (int i = 0; i < rw; i++) Px(x + i, y + j, default); }
        }
        static readonly Dictionary<string, Mask> stamps = new();

        static Mask StampMask(string text, string sub)
        {
            string key = text + "|" + sub;
            if (stamps.TryGetValue(key, out var mk)) return mk;
            var f = BitmapFont.Cartaz24; var fs = BitmapFont.Texto;
            int tw = TextW(f, text), sw = sub != null ? TextW(fs, sub) : 0, pad = 7;
            int W = Mathf.Max(tw, sw) + pad * 2 + 4, H = f.CapH + pad * 2 + (sub != null ? fs.CapH + 5 : 0) + 2;
            mk = new Mask(W, H);
            mk.Rect(0, 0, W, 2); mk.Rect(0, H - 2, W, 2); mk.Rect(0, 0, 2, H); mk.Rect(W - 2, 0, 2, H);
            mk.Rect(4, 4, W - 8, 1); mk.Rect(4, H - 5, W - 8, 1); mk.Rect(4, 4, 1, H - 8); mk.Rect(W - 5, 4, 1, H - 8);
            if (f.Loaded) f.Draw(mk, text, (W - tw) / 2, pad + 1, default); else PixelFont.Draw(mk, text, (W - tw) / 2, pad + 1, default, 2);
            if (sub != null) { if (fs.Loaded) fs.Draw(mk, sub, (W - sw) / 2, pad + f.CapH + 5, default); else PixelFont.Draw(mk, sub, (W - sw) / 2, pad + f.CapH + 5, default); }
            return stamps[key] = mk;
        }

        /// <summary>
        /// Carimbo: moldura dupla + texto de cartaz (+ subtitulo), girado angle graus, escala s (2 -> 1 no stamp-in),
        /// com falhas de tinta (10%). Centro em (cx, cy).
        /// </summary>
        public static void Stamp(PixelCanvas cv, string text, string sub, int cx, int cy, Color32 col, float angle = -8f, float s = 1f, int seed = 3)
        {
            var mk = StampMask(text, sub);
            float a = angle * Mathf.Deg2Rad, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            float hw = mk.w / 2f, hh = mk.h / 2f;
            int R = Mathf.CeilToInt(Mathf.Sqrt(hw * hw + hh * hh) * s) + 1;
            for (int j = -R; j <= R; j++)
                for (int i = -R; i <= R; i++)
                {
                    float u = (ca * i + sa * j) / s + hw, v = (-sa * i + ca * j) / s + hh;
                    int ui = Mathf.FloorToInt(u), vi = Mathf.FloorToInt(v);
                    if ((uint)ui >= (uint)mk.w || (uint)vi >= (uint)mk.h || !mk.m[vi * mk.w + ui]) continue;
                    if (Chance(ui, vi, seed, 0.10f)) continue;
                    cv.Px(cx + i, cy + j, col);
                }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { memo.Clear(); stamps.Clear(); }
    }
}
