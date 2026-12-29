using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Mythos.Proteu.Tests.Apoio;

/// <summary>
/// Imagens inventadas, gravadas na pasta do teste.
/// </summary>
public static class ImagensTeste
{
    public static BitmapSource Lisa(int largura, int altura, Color cor) => Pintar(largura, altura, (_, _) => cor);

    public static BitmapSource Pintar(int largura, int altura, Func<int, int, Color> cor)
    {
        byte[] pixels = new byte[largura * altura * 4];

        for (int i = 0; i < largura * altura; i++)
        {
            Color c = cor(i % largura, i / largura);
            (pixels[i * 4], pixels[i * 4 + 1], pixels[i * 4 + 2], pixels[i * 4 + 3]) = (c.B, c.G, c.R, c.A);
        }

        return BitmapSource.Create(largura, altura, 96, 96, PixelFormats.Bgra32, null, pixels, largura * 4);
    }

    /// <param name="gravador">Null para PNG.</param>
    public static string Gravar(this PastaTeste pasta, BitmapSource imagem, BitmapEncoder? gravador = null)
    {
        gravador ??= new PngBitmapEncoder();
        gravador.Frames.Add(BitmapFrame.Create(imagem));
        string arquivo = pasta.Em(Guid.NewGuid().ToString("N") + ".png");
        using FileStream saida = File.Create(arquivo);
        gravador.Save(saida);
        return arquivo;
    }
}
