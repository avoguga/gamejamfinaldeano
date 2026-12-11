using System;
using UnityEngine;

namespace LevantaBoi.UI
{
    /// <summary>Alvo de pixel (framebuffer do HUD ou sprite). Origem no canto superior esquerdo, y para baixo.</summary>
    public interface IPixelTarget { void Px(int x, int y, Color32 c); }

    public enum TextAlign { Left, Center, Right }

    /// <summary>Sprite pequeno desenhado em codigo (icones da UI). Linha 0 = topo. Alfa 0 = transparente.</summary>
    public sealed class PixelSprite : IPixelTarget
    {
        public readonly int w, h;
        public readonly Color32[] px;

        public PixelSprite(int w, int h) { this.w = w; this.h = h; px = new Color32[w * h]; }

        public void Px(int x, int y, Color32 c) { if ((uint)x < (uint)w && (uint)y < (uint)h) px[y * w + x] = c; }
        public Color32 Get(int x, int y) => px[y * w + x];

        public void Rect(int x, int y, int rw, int rh, Color32 c)
        {
            for (int j = 0; j < rh; j++) for (int i = 0; i < rw; i++) Px(x + i, y + j, c);
        }

        public void Blit(PixelSprite s, int x, int y)
        {
            for (int j = 0; j < s.h; j++) for (int i = 0; i < s.w; i++) { var c = s.px[j * s.w + i]; if (c.a != 0) Px(x + i, y + j, c); }
        }
    }

    /// <summary>
    /// Framebuffer do HUD na resolucao interna (480x270): tudo e desenhado em pixel inteiro e so escalado no fim, com
    /// filtro Point (REV_UX c.7). Transparencia so opaca ou 50/50 (alfa 128); paineis com dithering ordenado.
    /// </summary>
    public sealed class PixelCanvas : IPixelTarget
    {
        public readonly int W, H;
        public readonly Texture2D Tex;
        readonly Color32[] buf;

        static readonly int[] Bayer4 = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

        public PixelCanvas(int w, int h)
        {
            W = w; H = h; buf = new Color32[w * h];
            Tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "HUD_" + w + "x" + h, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            Upload();
        }

        public void Clear() => Array.Clear(buf, 0, buf.Length);
        public void Upload() { Tex.SetPixels32(buf); Tex.Apply(false); }

        public void Px(int x, int y, Color32 c)
        {
            if ((uint)x >= (uint)W || (uint)y >= (uint)H) return;
            buf[(H - 1 - y) * W + x] = c;
        }

        /// <summary>Modo 50/50 do PS1: media com o que ja esta no HUD, ou alfa 128 sobre o jogo.</summary>
        public void Half(int x, int y, Color32 c)
        {
            if ((uint)x >= (uint)W || (uint)y >= (uint)H) return;
            ref var d = ref buf[(H - 1 - y) * W + x];
            if (d.a == 0) d = new Color32(c.r, c.g, c.b, 128);
            else d = new Color32((byte)((d.r + c.r) >> 1), (byte)((d.g + c.g) >> 1), (byte)((d.b + c.b) >> 1), d.a > 128 ? d.a : (byte)128);
        }

        public void Rect(int x, int y, int w, int h, Color32 c)
        {
            int x0 = Mathf.Max(0, x), y0 = Mathf.Max(0, y), x1 = Mathf.Min(W, x + w), y1 = Mathf.Min(H, y + h);
            for (int j = y0; j < y1; j++) { int row = (H - 1 - j) * W; for (int i = x0; i < x1; i++) buf[row + i] = c; }
        }

        public void RectHalf(int x, int y, int w, int h, Color32 c)
        {
            for (int j = y; j < y + h; j++) for (int i = x; i < x + w; i++) Half(i, j, c);
        }

        /// <summary>Cobertura k (0..1) com dithering ordenado 4x4 (fade e paineis; nunca gradiente suave).</summary>
        public void Dither(int x, int y, int w, int h, Color32 c, float k)
        {
            if (k <= 0) return;
            if (k >= 0.97f) { Rect(x, y, w, h, c); return; }
            int x0 = Mathf.Max(0, x), y0 = Mathf.Max(0, y), x1 = Mathf.Min(W, x + w), y1 = Mathf.Min(H, y + h);
            for (int j = y0; j < y1; j++)
                for (int i = x0; i < x1; i++)
                    if ((Bayer4[(j & 3) * 4 + (i & 3)] + 0.5f) / 16f < k) buf[(H - 1 - j) * W + i] = c;
        }

        public void Line(int x0, int y0, int x1, int y1, Color32 c, int th = 1)
        {
            int n = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0));
            for (int s = 0; s <= n; s++)
            {
                float t = n == 0 ? 0 : s / (float)n;
                int x = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t)), y = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
                Rect(x - th / 2, y - th / 2, th, th, c);
            }
        }

        /// <summary>Octogono de contorno (o aro de aproximacao do REV_UX c.4 #5).</summary>
        public void Oct(int cx, int cy, float r, Color32 c, int th)
        {
            for (int i = 0; i < 8; i++)
            {
                float a0 = (i + 0.5f) / 8f * Mathf.PI * 2, a1 = (i + 1.5f) / 8f * Mathf.PI * 2;
                Line(Mathf.RoundToInt(cx + Mathf.Cos(a0) * r), Mathf.RoundToInt(cy + Mathf.Sin(a0) * r),
                     Mathf.RoundToInt(cx + Mathf.Cos(a1) * r), Mathf.RoundToInt(cy + Mathf.Sin(a1) * r), c, th);
            }
        }

        /// <summary>Aro (elipse com ry = r * squash), espessura em px.</summary>
        public void Ring(int cx, int cy, float r, Color32 c, int th = 1, float squash = 1f)
        {
            int n = Mathf.Max(16, Mathf.RoundToInt(r * 7));
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2;
                Rect(Mathf.RoundToInt(cx + Mathf.Cos(a) * r) - th / 2, Mathf.RoundToInt(cy + Mathf.Sin(a) * r * squash) - th / 2, th, th, c);
            }
        }

        /// <summary>Copia um sprite (canto sup. esq.); scale com vizinho mais proximo.</summary>
        public void Blit(PixelSprite s, int x, int y, float scale = 1f)
        {
            if (s == null) return;
            if (scale == 1f)
            {
                for (int j = 0; j < s.h; j++) for (int i = 0; i < s.w; i++) { var c = s.px[j * s.w + i]; if (c.a != 0) Px(x + i, y + j, c); }
                return;
            }
            int dw = Mathf.RoundToInt(s.w * scale), dh = Mathf.RoundToInt(s.h * scale);
            for (int j = 0; j < dh; j++)
                for (int i = 0; i < dw; i++)
                {
                    var c = s.px[Mathf.Min(s.h - 1, (int)(j / scale)) * s.w + Mathf.Min(s.w - 1, (int)(i / scale))];
                    if (c.a != 0) Px(x + i, y + j, c);
                }
        }

        /// <summary>Copia centrado em (cx, cy), arredondado ao pixel inteiro.</summary>
        public void BlitC(PixelSprite s, int cx, int cy, float scale = 1f)
        {
            if (s == null) return;
            int dw = Mathf.RoundToInt(s.w * scale), dh = Mathf.RoundToInt(s.h * scale);
            Blit(s, cx - dw / 2, cy - dh / 2, scale);
        }

        /// <summary>Texto na fonte 5x7; y = topo da altura de 7 px. Contorno de 1 px em tinta por padrao (c.2).</summary>
        public void Text(string s, int x, int y, Color32 col, TextAlign al = TextAlign.Left, int scale = 1, bool outline = true)
        {
            if (string.IsNullOrEmpty(s)) return;
            int w = PixelFont.TextW(s) * scale;
            if (al == TextAlign.Center) x -= w / 2; else if (al == TextAlign.Right) x -= w;
            if (outline) PixelFont.DrawOutlined(this, s, x, y, col, HudStyle.Tinta, scale);
            else PixelFont.Draw(this, s, x, y, col, scale);
        }

        /// <summary>
        /// Copia com escala (vizinho mais proximo) em volta do centro (cx, cy) e cobertura k em xadrez ordenado (saida em dither,
        /// sem alfa). tint != null pinta todo pixel aceso de uma cor (o quadro "branco puro" do pop).
        /// </summary>
        public void BlitFx(PixelSprite s, float cx, float cy, float scale = 1f, float k = 1f, Color32? tint = null)
        {
            if (s == null || scale <= 0.01f || k <= 0.02f) return;
            int dw = Mathf.Max(1, Mathf.RoundToInt(s.w * scale)), dh = Mathf.Max(1, Mathf.RoundToInt(s.h * scale));
            int x0 = Mathf.RoundToInt(cx - dw / 2f), y0 = Mathf.RoundToInt(cy - dh / 2f);
            for (int j = 0; j < dh; j++)
            {
                int y = y0 + j; if ((uint)y >= (uint)H) continue;
                int sy = Mathf.Min(s.h - 1, (int)(j * s.h / (float)dh));
                for (int i = 0; i < dw; i++)
                {
                    int x = x0 + i; if ((uint)x >= (uint)W) continue;
                    if (k < 0.97f && (Bayer4[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f >= k) continue;
                    var c = s.px[sy * s.w + Mathf.Min(s.w - 1, (int)(i * s.w / (float)dw))];
                    if (c.a == 0) continue;
                    buf[(H - 1 - y) * W + x] = tint ?? c;
                }
            }
        }
    }
}
