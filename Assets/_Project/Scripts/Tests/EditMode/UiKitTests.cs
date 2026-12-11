using System.IO;
using LevantaBoi.UI;
using NUnit.Framework;
using UnityEngine;

namespace LevantaBoi.Tests
{
    /// <summary>Kit de UI "folheto de cordel" (UI_REF.md): fontes assadas carregam e cobrem o portugues; as pecas desenham sem erro.</summary>
    public class UiKitTests
    {
        const string PtBr = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 .,:;!?'\"()-+/%×ÁÀÂÃÉÊÍÓÔÕÚÜÇ←→↑↓·";

        [TestCase("cartaz18"), TestCase("cartaz24"), TestCase("cartaz30"), TestCase("cartaz46"), TestCase("texto16"), TestCase("num20")]
        public void FonteCarregaECobreOPortugues(string id)
        {
            var f = BitmapFont.Get(id);
            Assert.IsTrue(f.Loaded, "fonte nao carregou: Resources/UI/Fonts/" + id + ".txt");
            Assert.AreEqual("", f.Missing(PtBr), "glifos sem desenho em " + id);
            Assert.Greater(f.CapH, 6);
            Assert.Greater(f.TextW("ESPAÇO"), PixelFont.TextW("ESPAÇO"), "a fonte do kit deveria ser maior que a 5x7");
        }

        [Test]
        public void AcentoNaoMexeNaLinha()
        {   // y = topo da maiuscula: o "A" e o "Á" comecam a letra na mesma linha
            var f = BitmapFont.Texto;
            var a = new PixelCanvas(40, 40); var b = new PixelCanvas(40, 40);
            f.Draw(a, "A", 10, 20, Color.white); f.Draw(b, "Á", 10, 20, Color.white);
            Assert.AreEqual(Bottom(a), Bottom(b));
        }

        static int Bottom(PixelCanvas c)
        {
            c.Upload(); var px = c.Tex.GetPixels32();
            for (int y = 0; y < c.H; y++) for (int x = 0; x < c.W; x++) if (px[y * c.W + x].a > 0) return y;   // linha mais baixa (textura de baixo para cima)
            return -1;
        }

        [Test]
        public void PecasDesenhamEFolhaDeAmostra()
        {
            var cv = new PixelCanvas(480, 270);
            cv.Rect(0, 0, 480, 270, HudStyle.Q("#3A3050"));
            UiKit.Bandeirinhas(cv, -4, 484, 1, 0.5f);
            UiKit.Text(cv, BitmapFont.Cartaz30, "LEVANTA,", 14, 22, HudStyle.Creme, TextAlign.Left, true, UiKit.Verm, 3);
            UiKit.Text(cv, BitmapFont.Cartaz46, "BOI!", 24, 54, HudStyle.Ouro, TextAlign.Left, true, UiKit.Verm, 3);
            UiKit.Chita(cv, 14, 100, 168, 8);
            UiKit.Paper(cv, 14, 114, 160, 90, 7);
            UiKit.Ribbon(cv, 28, 121, 126, 17, UiKit.Verm, HudStyle.Vinho);
            UiKit.Gem(cv, 24, 129, 4, true);
            UiKit.Text(cv, BitmapFont.Texto, "JOGAR", 38, 124, HudStyle.Creme, TextAlign.Left, false, HudStyle.Vinho, 1);
            UiKit.Text(cv, BitmapFont.Texto, "COMO JOGAR", 38, 143, HudStyle.Tinta, TextAlign.Left, false);
            cv.Blit(UiKit.Key(UiIcons.Espaco), 200, 120); cv.Blit(UiKit.Key(UiIcons.Espaco, true), 280, 120);
            cv.Blit(UiKit.Arrow('L'), 200, 150); cv.Blit(UiKit.Arrow('R'), 224, 150); cv.Blit(UiKit.Arrow('U'), 248, 150); cv.Blit(UiKit.Arrow('D'), 272, 150);
            for (int k = 0; k < 5; k++) UiKit.Star(cv, 206 + k * 12, 190, 5, k < 3 ? UiKit.Ouro : UiKit.Papel, k < 3 ? HudStyle.Tinta : UiKit.PapelE, k < 3);
            UiKit.Stamp(cv, "MESTRE", "NOTA DA RODA", 380, 200, UiKit.Verm, -8f, 1f);
            UiKit.Text(cv, BitmapFont.Cartaz24, "ESPELHO!", 360, 60, HudStyle.Espelho, TextAlign.Center, true, HudStyle.Vinho);
            UiKit.Text(cv, BitmapFont.Num, "68.410", 470, 6, HudStyle.Creme, TextAlign.Right);
            UiKit.Check(cv, 300, 160, HudStyle.Tinta);
            cv.Upload();
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Docs/previa/ui"));
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, "kit_amostra.png"), cv.Tex.EncodeToPNG());
            Object.DestroyImmediate(cv.Tex);
        }
    }
}
