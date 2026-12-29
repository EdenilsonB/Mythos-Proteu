using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Mythos.Proteu.Camera.Quadros;

namespace Mythos.Proteu.App.Services.Origens;

/// <summary>
/// Ajusta uma imagem ao quadro da câmera: inteira, sem distorcer, no meio, com a cor de fundo em volta.
/// </summary>
public static class ImagemParada
{
    /// <exception cref="ImagemInvalidaException">Com o texto para o usuário.</exception>
    public static uint[] Carregar(string arquivo, Color fundo)
    {
        return LeitorImagem.Traduzir(() =>
        {
            BitmapSource imagem = LeitorImagem.Decodificar(LeitorImagem.LerArquivo(arquivo));
            return Pixels(Renderizar(imagem, Encaixar(imagem.PixelWidth, imagem.PixelHeight), fundo));
        });
    }

    /// <summary>
    /// Maior área com a proporção da imagem que cabe no quadro, no meio dele.
    /// </summary>
    public static Rect Encaixar(double largura, double altura)
    {
        double escala = Math.Min(FormatoQuadro.Largura / largura, FormatoQuadro.Altura / altura);
        double l = Math.Max(1, Math.Round(largura * escala));
        double a = Math.Max(1, Math.Round(altura * escala));
        return new Rect(Math.Floor((FormatoQuadro.Largura - l) / 2), Math.Floor((FormatoQuadro.Altura - a) / 2), l, a);
    }

    /// <param name="fundo">Em volta e no que for transparente; null deixa transparente.</param>
    public static RenderTargetBitmap Renderizar(BitmapSource imagem, Rect area, Color? fundo = null)
    {
        DrawingVisual visual = new();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);

        using (DrawingContext desenho = visual.RenderOpen())
        {
            if (fundo is { } cor)
            {
                desenho.DrawRectangle(new SolidColorBrush(Color.FromRgb(cor.R, cor.G, cor.B)), null,
                    new Rect(0, 0, FormatoQuadro.Largura, FormatoQuadro.Altura));
            }

            desenho.DrawImage(imagem, area);
        }

        RenderTargetBitmap tela = new(FormatoQuadro.Largura, FormatoQuadro.Altura, 96, 96, PixelFormats.Pbgra32);
        tela.Render(visual);
        return tela;
    }

    public static uint[] Pixels(RenderTargetBitmap tela)
    {
        uint[] pixels = new uint[FormatoQuadro.Pixels];
        tela.CopyPixels(pixels, FormatoQuadro.Largura * 4, 0);
        return pixels;
    }
}
