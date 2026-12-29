using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Mythos.Proteu.App.Services.Origens;

/// <summary>
/// Abre um PNG ou JPG escolhido pelo usuário, com limites, já de pé.
/// </summary>
public static class LeitorImagem
{
    public const long BytesMaximo = 50 * 1024 * 1024;
    public const long PixelsMaximo = 100_000_000;

    private const string ConsultaOrientacao = "/app1/ifd/{ushort=274}";

    /// <summary>
    /// Os erros de ler e de desenhar uma imagem viram a mensagem para o usuário.
    /// </summary>
    /// <exception cref="ImagemInvalidaException"/>
    public static T Traduzir<T>(Func<T> usar)
    {
        try
        {
            return usar();
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new ImagemInvalidaException("A imagem escolhida não está mais no lugar.", e);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ImagemInvalidaException("Não foi possível ler a imagem.", e);
        }
        catch (Exception e) when (e is NotSupportedException or FormatException or ArgumentException or OverflowException or
            System.Runtime.InteropServices.COMException or OutOfMemoryException)
        {
            throw new ImagemInvalidaException("O arquivo não é uma imagem PNG ou JPG válida.", e);
        }
    }

    public static byte[] LerArquivo(string arquivo)
    {
        using FileStream origem = File.OpenRead(arquivo);

        if (origem.Length > BytesMaximo)
        {
            throw new ImagemInvalidaException("O arquivo é grande demais. Use um de até 50 MB.");
        }

        byte[] dados = new byte[origem.Length];
        origem.ReadExactly(dados);
        return dados;
    }

    public static BitmapSource Decodificar(byte[] dados)
    {
        // Uma imagem com poucos bytes pode ter milhões de pixels: o tamanho é conferido antes de abrir.
        BitmapFrame cabecalho = Decodificar(dados, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);

        if ((long)cabecalho.PixelWidth * cabecalho.PixelHeight > PixelsMaximo)
        {
            throw new ImagemInvalidaException("A imagem é grande demais. Use uma de até 100 megapixels.");
        }

        return Endireitar(Decodificar(dados, BitmapCreateOptions.None, BitmapCacheOption.OnLoad));
    }

    private static BitmapFrame Decodificar(byte[] dados, BitmapCreateOptions opcoes, BitmapCacheOption guardar)
    {
        BitmapDecoder leitor = BitmapDecoder.Create(new MemoryStream(dados), opcoes | BitmapCreateOptions.IgnoreColorProfile, guardar);
        return leitor is PngBitmapDecoder or JpegBitmapDecoder ? leitor.Frames[0] : throw new NotSupportedException();
    }

    /// <summary>
    /// A câmera do celular grava a foto deitada e anota como virá-la.
    /// </summary>
    private static BitmapSource Endireitar(BitmapFrame quadro)
    {
        ushort orientacao = 1;

        try
        {
            if (quadro.Metadata is BitmapMetadata dados && dados.ContainsQuery(ConsultaOrientacao))
            {
                orientacao = dados.GetQuery(ConsultaOrientacao) as ushort? ?? 1;
            }
        }
        catch (Exception e) when (e is NotSupportedException or InvalidOperationException or ArgumentException or IOException)
        {
            // Sem a anotação, fica como está.
        }

        Matrix giro = orientacao switch
        {
            2 => new Matrix(-1, 0, 0, 1, 0, 0),
            3 => new Matrix(-1, 0, 0, -1, 0, 0),
            4 => new Matrix(1, 0, 0, -1, 0, 0),
            5 => new Matrix(0, 1, 1, 0, 0, 0),
            6 => new Matrix(0, 1, -1, 0, 0, 0),
            7 => new Matrix(0, -1, -1, 0, 0, 0),
            8 => new Matrix(0, -1, 1, 0, 0, 0),
            _ => Matrix.Identity
        };

        return giro.IsIdentity ? quadro : new TransformedBitmap(quadro, new MatrixTransform(giro));
    }
}

/// <summary>
/// A mensagem é a que o usuário vê.
/// </summary>
public sealed class ImagemInvalidaException(string mensagem, Exception? causa = null) : Exception(mensagem, causa);
