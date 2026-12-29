using System.Buffers.Binary;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Mythos.Proteu.App.Services.Origens;
using Mythos.Proteu.Camera.Quadros;
using Mythos.Proteu.Tests.Apoio;
using static Mythos.Proteu.Tests.Apoio.ImagensTeste;
using static Mythos.Proteu.Tests.Apoio.QuadrosTeste;

namespace Mythos.Proteu.Tests.App;

public sealed class ImagemParadaTests : IDisposable
{
    private readonly PastaTeste _pasta = new();

    public void Dispose() => _pasta.Dispose();

    [Theory]
    [InlineData(1280, 720, 0, 0, 1280, 720)]
    [InlineData(1920, 1080, 0, 0, 1280, 720)]
    [InlineData(100, 100, 280, 0, 720, 720)]
    [InlineData(1000, 100, 0, 296, 1280, 128)]
    [InlineData(1, 5000, 639, 0, 1, 720)]
    public void Cabe_inteira_no_meio_sem_distorcer(double largura, double altura, double x, double y, double l, double a)
    {
        Assert.Equal(new Rect(x, y, l, a), ImagemParada.Encaixar(largura, altura));
    }

    [Fact]
    public void Preenche_em_volta_com_a_cor_de_fundo()
    {
        uint[] quadro = ImagemParada.Carregar(_pasta.Gravar(Lisa(200, 200, Colors.Red)), Colors.Blue);

        Assert.Equal(Azul, Pixel(quadro, 100, 360));
        Assert.Equal(Vermelho, Pixel(quadro, 640, 360));
        Assert.Equal(Azul, Pixel(quadro, 1180, 360));
    }

    [Fact]
    public void O_transparente_mostra_a_cor_de_fundo()
    {
        uint[] quadro = ImagemParada.Carregar(_pasta.Gravar(Lisa(160, 90, Colors.Transparent)), Colors.Lime);

        Assert.All(new[] { quadro[0], Pixel(quadro, 640, 360) }, pixel => Assert.Equal(Verde, pixel));
    }

    [Fact]
    public void Foto_deitada_do_celular_fica_de_pe()
    {
        // Metade esquerda vermelha; virada 90 graus no sentido horário, ela vai para cima.
        byte[] pixels = new byte[200 * 100 * 4];

        for (int i = 0; i < pixels.Length / 4; i++)
        {
            pixels[i * 4 + (i % 200 < 100 ? 2 : 0)] = 255;
        }

        BitmapMetadata dados = new("jpg");
        dados.SetQuery("/app1/ifd/{ushort=274}", (ushort)6);
        BitmapSource imagem = BitmapSource.Create(200, 100, 96, 96, PixelFormats.Bgr32, null, pixels, 800);
        JpegBitmapEncoder gravador = new() { QualityLevel = 100 };
        gravador.Frames.Add(BitmapFrame.Create(imagem, null, dados, null));
        string arquivo = _pasta.Em("foto.jpg");

        using (FileStream saida = File.Create(arquivo))
        {
            gravador.Save(saida);
        }

        uint[] quadro = ImagemParada.Carregar(arquivo, Colors.Black);

        Assert.True((Pixel(quadro, 640, 180) >> 16 & 255) > 240, "Em cima devia ser vermelho.");
        Assert.True((Pixel(quadro, 640, 540) & 255) > 240, "Embaixo devia ser azul.");
        Assert.Equal(0xFF000000, Pixel(quadro, 300, 360));
    }

    [Fact]
    public void Apagada_invalida_ou_de_outro_tipo_vira_mensagem()
    {
        string texto = _pasta.Em("texto.png");
        File.WriteAllText(texto, "não é imagem");
        string vazio = _pasta.Em("vazio.jpg");
        File.WriteAllBytes(vazio, []);
        string bmp = _pasta.Gravar(Lisa(10, 10, Colors.Red), new BmpBitmapEncoder());
        string cortada = _pasta.Gravar(Lisa(300, 300, Colors.Red));
        File.WriteAllBytes(cortada, File.ReadAllBytes(cortada)[..60]);

        Assert.Contains("não está mais no lugar", Falhar(_pasta.Em("sumiu.png")));
        Assert.Contains("não está mais no lugar", Falhar(_pasta.Em("pasta-que-sumiu", "a.png")));
        Assert.All(new[] { texto, vazio, bmp, cortada }, arquivo => Assert.Contains("não é uma imagem", Falhar(arquivo)));
    }

    [Fact]
    public void Imagem_com_pixels_demais_e_recusada_antes_de_abrir()
    {
        // O cabeçalho de um PNG de 60.000 x 60.000, com o código de conferência refeito.
        byte[] png = File.ReadAllBytes(_pasta.Gravar(Lisa(10, 10, Colors.Red)));
        BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(16), 60_000);
        BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(20), 60_000);
        uint crc = uint.MaxValue;

        foreach (byte b in png.AsSpan(12, 17))
        {
            crc ^= b;

            for (int i = 0; i < 8; i++)
            {
                crc = crc >> 1 ^ (crc & 1) * 0xEDB88320;
            }
        }

        BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(29), ~crc);
        string arquivo = _pasta.Em("enorme.png");
        File.WriteAllBytes(arquivo, png);

        Assert.Contains("grande demais", Falhar(arquivo));
    }

    private static uint Pixel(uint[] quadro, int x, int y) => quadro[y * FormatoQuadro.Largura + x];

    private static string Falhar(string arquivo)
    {
        return Assert.Throws<ImagemInvalidaException>(() => ImagemParada.Carregar(arquivo, Colors.Black)).Message;
    }
}
