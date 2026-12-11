using System.Collections.Generic;
using UnityEngine;

namespace LevantaBoi.UI
{
    /// <summary>
    /// Os icones da UI desenhados em codigo (porte do protoF js/art/uiart.js), ja no look PSX: cor 15 bits, sem alfa
    /// parcial, sem subpixel. Conjunto fechado (REV_UX c.4): 1 tecla ESPACO, 2-3 teclas de seta, 4 barra de segurar,
    /// 5 octogono (PixelCanvas.Oct), 6 triangulo de ameaca, 7 losango de fita, 8 espelho de folego; mais os de
    /// sistema: rebobinar e cursor. A bandeirinha e a pauta sao molduras de grupo, nao icones de acao.
    /// </summary>
    public static class UiIcons
    {
        public const string Espaco = "ESPAÇO";
        static readonly Dictionary<string, PixelSprite> memo = new();

        static Color32 Tinta => HudStyle.Tinta;

        /// <summary>1. Tecla creme do kit de cordel (UiKit.Key): rotulo na fonte Texto, 22 px de altura com a lateral.</summary>
        public static PixelSprite Keycap(string label = Espaco, bool pressed = false, int minW = 44) => UiKit.Key(label, pressed, Mathf.Min(minW, 30));

        /// <summary>2/3. Tecla amarela de seta do kit (UiKit.Arrow), 20x22. dir = 'L' | 'R' | 'U' | 'D'.</summary>
        public static PixelSprite ArrowKey(char dir, bool pressed = false) => UiKit.Arrow(dir, pressed);

        /// <summary>Tecla pequena 11x9 (dentro da bandeirinha): seta = glifo, ESPACO = risco de "tecla larga".</summary>
        public static PixelSprite MiniKey(char label)
        {
            string k = "mk" + label;
            if (memo.TryGetValue(k, out var s)) return s;
            s = new PixelSprite(11, 9);
            s.Rect(0, 0, 11, 9, Tinta); s.Rect(1, 1, 9, 6, HudStyle.Creme); s.Rect(1, 7, 9, 1, HudStyle.SombraTecla);
            if (label == 'L' || label == 'R')
            {
                s.Rect(1, 1, 9, 6, HudStyle.Direcao); s.Rect(1, 7, 9, 1, HudStyle.DirecaoS); s.Rect(3, 4, 5, 1, Tinta);
                int d = label == 'L' ? 1 : -1, tip = label == 'L' ? 3 : 7;
                s.Rect(tip + d, 3, 1, 3, Tinta); s.Rect(tip + 2 * d, 2, 1, 5, Tinta);
            }
            else if (label == 'H') { s.Rect(3, 5, 5, 1, Tinta); s.Rect(2, 3, 7, 1, HudStyle.Segurar); }   // segurar
            else s.Rect(3, 5, 5, 1, Tinta);
            return memo[k] = s;
        }

        /// <summary>4. Barra de segurar 40x4 magenta, enche da esquerda (k 0..1). cx = centro, y = topo.</summary>
        public static void HoldBar(PixelCanvas cv, int cx, int y, float k)
        {
            int x0 = cx - 20; k = Mathf.Clamp01(k);
            cv.Rect(x0 - 1, y - 1, 42, 6, Tinta); cv.Rect(x0, y, 40, 4, HudStyle.SegurarFundo);
            int f = Mathf.RoundToInt(40 * k);
            if (f > 0) { cv.Rect(x0, y, f, 4, HudStyle.Segurar); cv.Rect(x0, y, f, 1, HudStyle.SegurarBrilho); }
        }

        /// <summary>6. Triangulo de ameaca 9 px vermelho (11x11 com contorno); dir = para onde aponta: L R U D.</summary>
        public static PixelSprite Threat(char dir)
        {
            string k = "th" + dir;
            if (memo.TryGetValue(k, out var s)) return s;
            s = new PixelSprite(11, 11);
            void Tri(Color32 col, int grow)
            {
                for (int i = 0; i < 9; i++)
                {
                    int half = i / 2 + grow;
                    for (int j = -half; j <= half; j++)
                    {
                        int px, py;
                        if (dir == 'D') { px = 5 + j; py = 9 - i; }
                        else if (dir == 'U') { px = 5 + j; py = 1 + i; }
                        else if (dir == 'R') { px = 9 - i; py = 5 + j; }
                        else { px = 1 + i; py = 5 + j; }
                        s.Px(px, py, col);
                    }
                }
            }
            Tri(Tinta, 1); Tri(HudStyle.Ameaca, 0);
            return memo[k] = s;
        }

        /// <summary>Pauta de 3 linhas 48x19 com a cabeca de nota em 'h' | 'm' | 'l'; withKey poe a tecla ao lado.</summary>
        public static PixelSprite Staff(char level, bool withKey)
        {
            string k = "st" + level + withKey;
            if (memo.TryGetValue(k, out var s)) return s;
            var key = withKey ? (level == 'h' ? ArrowKey('R') : level == 'l' ? ArrowKey('L') : Keycap()) : null;
            int extra = withKey ? key.w + 2 : 0, sh = withKey ? Mathf.Max(19, key.h) : 19, sy = (sh - 19) / 2;
            s = new PixelSprite(48 + extra, sh);
            var st = new PixelSprite(48, 19);
            st.Rect(0, 0, 48, 19, Tinta); st.Rect(1, 1, 46, 17, HudStyle.PautaFundo);
            st.Rect(3, 4, 42, 1, HudStyle.CremeS); st.Rect(3, 9, 42, 1, HudStyle.CremeS); st.Rect(3, 14, 42, 1, HudStyle.CremeS);
            int ny = level == 'h' ? 4 : level == 'l' ? 14 : 9;
            st.Rect(21, ny - 3, 7, 7, Tinta); st.Rect(22, ny - 2, 5, 5, HudStyle.Ouro); st.Rect(22, ny - 2, 2, 1, HudStyle.NotaBrilho);
            st.Rect(27, Mathf.Max(1, ny - 9), 1, ny - 2 - Mathf.Max(1, ny - 9), HudStyle.Creme);
            s.Blit(st, 0, sy);
            if (withKey) s.Blit(key, 50, (sh - key.h) / 2);
            return memo[k] = s;
        }

        /// <summary>
        /// Bandeirinha do varal 16x19. shape: 'd' losango, 'c' circulo, 'b' barra, 'a' seta, 'n' nada.
        /// state: 0 apagada, 1 chama (acesa), 2 da vez, 3 acerto, 4 erro. icon (opcional) entra no lugar da forma quando acesa.
        /// </summary>
        public static PixelSprite Flag(char shape, int state, char icon = '\0')
        {
            string k = "fl" + shape + state + icon;
            if (memo.TryGetValue(k, out var s)) return s;
            const int W = 16, H = 19;
            s = new PixelSprite(W, H);
            bool on = state == 1 || state == 2 || state == 3, grey = state == 4;
            var face = grey ? HudStyle.Apagado : on ? HudStyle.Creme : HudStyle.BandeiraOff;
            void Body(Color32 col, int inset)
            {
                for (int y = 0; y < H; y++)
                {
                    float notch = y > 12 ? (y - 12) * 1.15f : -1;
                    for (int xx = inset; xx < W - inset; xx++)
                    {
                        float dc = Mathf.Abs(xx + 0.5f - W / 2f);
                        if (y >= inset && (notch < 0 || dc > notch) && !(inset > 0 && y > H - 1 - inset)) s.Px(xx, y, col);
                    }
                }
            }
            Body(Tinta, 0); Body(face, 1);
            s.Rect(0, 0, W, 2, Tinta);   // dobra na corda
            var sc = grey ? HudStyle.CremeS : on ? (state == 2 ? HudStyle.Ouro : HudStyle.Toque) : HudStyle.FormaOff;
            int cx = 8, cy = 8;
            if (icon != '\0' && (state == 1 || state == 2)) { var ic = MiniKey(icon); s.Blit(ic, cx - ic.w / 2, cy - ic.h / 2); }
            else if (shape == 'd') { for (int i = -3; i <= 3; i++) { int w = 3 - Mathf.Abs(i); s.Rect(cx - w - 1, cy + i, w * 2 + 2, 1, Tinta); s.Rect(cx - w, cy + i, w * 2, 1, sc); } }
            else if (shape == 'c')
            {
                int[] o = { -1, -2, -3, -3, -3, -2, -1 }, ww = { 2, 4, 6, 6, 6, 4, 2 };
                for (int i = 0; i < 7; i++) { s.Rect(cx + o[i] - 1, cy - 3 + i, ww[i] + 2, 1, Tinta); s.Rect(cx + o[i], cy - 3 + i, ww[i], 1, sc); }
            }
            else if (shape == 'b') { s.Rect(cx - 5, cy - 2, 10, 5, Tinta); s.Rect(cx - 4, cy - 1, 8, 3, sc); }
            else if (shape == 'a') { for (int i = 0; i < 4; i++) s.Rect(cx - 2 + i, cy - 3 + i, 1, 7 - 2 * i, sc); s.Rect(cx - 5, cy - 1, 3, 3, sc); }
            if (state == 3) { s.Rect(cx - 2, 13, 4, 3, Tinta); s.Rect(cx - 1, 13, 2, 2, HudStyle.Branco); }
            return memo[k] = s;
        }

        /// <summary>8. Espelho de folego: losango 11x11 do kit (moldura de tinta, miolo azul-espelho; apagado = escuro e rachado).</summary>
        public static PixelSprite Mirror(bool on)
        {
            string k = "mi" + on;
            if (memo.TryGetValue(k, out var s)) return s;
            s = new PixelSprite(11, 11);
            for (int j = -5; j <= 5; j++) { int w = 5 - Mathf.Abs(j); s.Rect(5 - w, 5 + j, 2 * w + 1, 1, Tinta); }
            for (int j = -4; j <= 4; j++) { int w = 4 - Mathf.Abs(j); s.Rect(5 - w, 5 + j, 2 * w + 1, 1, on ? HudStyle.Espelho : HudStyle.EspelhoOff); }
            if (on) { s.Rect(4, 2, 2, 1, HudStyle.Branco); s.Px(3, 3, HudStyle.Branco); }
            else { s.Px(5, 3, HudStyle.Cinza); s.Px(6, 4, HudStyle.Cinza); s.Px(5, 5, HudStyle.Cinza); s.Px(4, 6, HudStyle.Cinza); s.Px(5, 7, HudStyle.Cinza); }   // rachado
            return memo[k] = s;
        }

        /// <summary>7. Losango de fita (coletavel) 9x9: ciano com contorno creme.</summary>
        public static PixelSprite Fita()
        {
            if (memo.TryGetValue("fita", out var s)) return s;
            s = new PixelSprite(9, 9);
            for (int i = -4; i <= 4; i++) { int w = 4 - Mathf.Abs(i); s.Rect(4 - w, 4 + i, w * 2 + 1, 1, HudStyle.Creme); }
            for (int i = -3; i <= 3; i++) { int w = 3 - Mathf.Abs(i); s.Rect(4 - w, 4 + i, w * 2 + 1, 1, HudStyle.Toque); }
            s.Px(3, 2, HudStyle.Branco);
            return memo["fita"] = s;
        }

        /// <summary>Sistema: rebobinar 16x16 (arco com ponta de seta), creme com contorno.</summary>
        public static PixelSprite Rewind()
        {
            if (memo.TryGetValue("rw", out var s)) return s;
            var core = new PixelSprite(16, 16);
            for (int a = 0; a < 300; a++)
            {
                float t = (40 + a) * Mathf.Deg2Rad;
                int px = Mathf.RoundToInt(8 + 5.5f * Mathf.Cos(t)), py = Mathf.RoundToInt(8 + 5.5f * Mathf.Sin(t));
                core.Px(px, py, HudStyle.Creme); core.Px(px + 1, py, HudStyle.Creme);
            }
            core.Rect(1, 4, 5, 1, HudStyle.Creme); core.Rect(2, 3, 3, 1, HudStyle.Creme); core.Px(3, 2, HudStyle.Creme);
            s = Outline(core);
            return memo["rw"] = s;
        }

        /// <summary>Sistema: cursor de menu 5x7 ouro.</summary>
        public static PixelSprite Cursor()
        {
            if (memo.TryGetValue("cur", out var s)) return s;
            s = new PixelSprite(5, 7);
            for (int i = 0; i < 4; i++) s.Rect(i, i, 1, 7 - 2 * i, HudStyle.Ouro);
            return memo["cur"] = s;
        }

        // contorno de 1 px em tinta em volta dos pixels acesos (sprite cresce 1 px de cada lado)
        static PixelSprite Outline(PixelSprite src)
        {
            var s = new PixelSprite(src.w + 2, src.h + 2);
            for (int y = 0; y < src.h; y++)
                for (int x = 0; x < src.w; x++)
                    if (src.Get(x, y).a != 0) { s.Px(x, y + 1, Tinta); s.Px(x + 2, y + 1, Tinta); s.Px(x + 1, y, Tinta); s.Px(x + 1, y + 2, Tinta); }
            s.Blit(src, 1, 1);
            return s;
        }
    }
}
