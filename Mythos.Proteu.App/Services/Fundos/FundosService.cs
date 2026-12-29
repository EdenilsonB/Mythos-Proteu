using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Mythos.Proteu.App.Services.Origens;
using Mythos.Proteu.Camera.Quadros;

namespace Mythos.Proteu.App.Services.Fundos;

/// <summary>
/// As cópias das imagens de fundo, na pasta de dados, já do tamanho do quadro. O nome de cada uma vem do conteúdo do original: a
/// mesma imagem não é guardada duas vezes.
/// </summary>
public sealed partial class FundosService(string pastaDados)
{
    /// <summary>
    /// O que cabe em duas linhas da janela.
    /// </summary>
    public const int Maximo = 16;

    private const int LarguraMiniatura = 96;

    private static readonly Rect Inteiro = new(0, 0, FormatoQuadro.Largura, FormatoQuadro.Altura);

    private readonly string _pasta = Path.Combine(pastaDados, "fundos");

    /// <summary>
    /// O nome também vem da configuração, que pode ter sido editada: nunca sai da pasta dos fundos.
    /// </summary>
    public static bool NomeValido(string? nome) => nome is not null && Nome().IsMatch(nome);

    /// <returns>Os nomes, do mais antigo ao mais novo.</returns>
    public IReadOnlyList<string> Listar()
    {
        try
        {
            return [.. new DirectoryInfo(_pasta).EnumerateFiles("*.png").Where(arquivo => NomeValido(arquivo.Name))
                .OrderBy(arquivo => arquivo.CreationTimeUtc).ThenBy(arquivo => arquivo.Name).Select(arquivo => arquivo.Name)];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <returns>O nome da cópia, nova ou que já existia.</returns>
    /// <exception cref="ImagemInvalidaException">Com o texto para o usuário.</exception>
    public string Adicionar(string original)
    {
        byte[] dados = LeitorImagem.Traduzir(() => LeitorImagem.LerArquivo(original));
        string nome = Convert.ToHexStringLower(SHA256.HashData(dados))[..32] + ".png";
        IReadOnlyList<string> guardados = Listar();

        if (guardados.Contains(nome) && Miniatura(nome) is not null)
        {
            return nome;
        }

        // Uma cópia estragada é refeita no mesmo lugar.
        if (guardados.Count >= Maximo && !guardados.Contains(nome))
        {
            throw new ImagemInvalidaException($"Já há {Maximo} fundos guardados. Remova um para adicionar outro.");
        }

        RenderTargetBitmap copia = LeitorImagem.Traduzir(() =>
            ImagemParada.Renderizar(Cortar(LeitorImagem.Decodificar(dados)), Inteiro));
        Gravar(nome, copia);
        return nome;
    }

    /// <summary>
    /// Apaga só a cópia.
    /// </summary>
    /// <returns>False se o Windows não deixou.</returns>
    public bool Remover(string nome)
    {
        try
        {
            File.Delete(Caminho(nome));
            return true;
        }
        catch (DirectoryNotFoundException)
        {
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <param name="cor">Aparece onde a imagem é transparente.</param>
    /// <returns>O quadro, opaco.</returns>
    /// <exception cref="ImagemInvalidaException"/>
    public uint[] Ler(string nome, Color cor)
    {
        return LeitorImagem.Traduzir(() => ImagemParada.Pixels(ImagemParada.Renderizar(Abrir(nome), Inteiro, cor)));
    }

    /// <returns>Pode ser usada em qualquer thread. Null se a cópia não puder ser lida.</returns>
    public BitmapSource? Miniatura(string nome)
    {
        try
        {
            return LeitorImagem.Traduzir(() =>
            {
                BitmapSource inteira = Abrir(nome);
                double escala = (double)LarguraMiniatura / inteira.PixelWidth;
                FormatConvertedBitmap menor = new(new TransformedBitmap(inteira, new ScaleTransform(escala, escala)),
                    PixelFormats.Pbgra32, null, 0);
                uint[] pixels = new uint[menor.PixelWidth * menor.PixelHeight];
                menor.CopyPixels(pixels, menor.PixelWidth * 4, 0);

                // Só os pixels: a imagem inteira não fica presa à miniatura.
                BitmapSource pronta = BitmapSource.Create(menor.PixelWidth, menor.PixelHeight, 96, 96, PixelFormats.Pbgra32, null,
                    pixels, menor.PixelWidth * 4);
                pronta.Freeze();
                return pronta;
            });
        }
        catch (ImagemInvalidaException)
        {
            return null;
        }
    }

    /// <summary>
    /// A maior parte central da imagem com a proporção do quadro.
    /// </summary>
    public static Int32Rect ParteCentral(int largura, int altura)
    {
        const double proporcao = (double)FormatoQuadro.Largura / FormatoQuadro.Altura;
        int l = Math.Clamp((int)Math.Round(altura * proporcao), 1, largura);
        int a = Math.Clamp((int)Math.Round(largura / proporcao), 1, altura);
        return new Int32Rect((largura - l) / 2, (altura - a) / 2, l, a);
    }

    private static CroppedBitmap Cortar(BitmapSource imagem)
    {
        return new CroppedBitmap(imagem, ParteCentral(imagem.PixelWidth, imagem.PixelHeight));
    }

    // Cortada de novo: a cópia pode ter sido trocada por outra imagem.
    private CroppedBitmap Abrir(string nome)
    {
        return Cortar(LeitorImagem.Decodificar(LeitorImagem.LerArquivo(Caminho(nome))));
    }

    private string Caminho(string nome)
    {
        return NomeValido(nome) ? Path.Combine(_pasta, nome) : throw new ArgumentException("Nome de fundo inválido.");
    }

    private void Gravar(string nome, BitmapSource copia)
    {
        try
        {
            Directory.CreateDirectory(_pasta);
            string novo = Caminho(nome) + ".novo";
            PngBitmapEncoder gravador = new();
            gravador.Frames.Add(BitmapFrame.Create(copia));

            using (FileStream saida = File.Create(novo))
            {
                gravador.Save(saida);
            }

            File.Move(novo, Caminho(nome), overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            throw new ImagemInvalidaException("Não foi possível guardar a cópia do fundo na pasta do Proteu.", e);
        }
    }

    [GeneratedRegex(@"^[0-9a-f]{32}\.png\z")]
    private static partial Regex Nome();
}
