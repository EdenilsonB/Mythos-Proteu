using System.Numerics;
using System.Windows.Media.Imaging;

namespace Mythos.Proteu.App.Avatar;

/// <summary>
/// Os pixels de uma camada, como o gerador a gravou, e onde ela entra na imagem inteira.
/// </summary>
/// <param name="Pixels">Com a cor já multiplicada pela opacidade.</param>
public sealed record ImagemCamada(uint[] Pixels, int X, int Y, int Largura, int Altura)
{
    // Pixels de origem que um pixel da cena enxerga para cada lado, na escala 1 (Catmull-Rom).
    private const double Alcance = 2;

    public static ImagemCamada Ler(BitmapSource imagem, int x, int y)
    {
        FormatConvertedBitmap convertida = new(imagem, System.Windows.Media.PixelFormats.Pbgra32, null, 0);
        uint[] pixels = new uint[convertida.PixelWidth * convertida.PixelHeight];
        convertida.CopyPixels(pixels, convertida.PixelWidth * sizeof(uint), 0);
        return new ImagemCamada(pixels, x, y, convertida.PixelWidth, convertida.PixelHeight);
    }

    /// <summary>
    /// Reduz as colunas para a escala da cena. O resultado serve para todas as posições verticais.
    /// </summary>
    /// <param name="cenaX">Onde a imagem inteira começa na cena.</param>
    /// <param name="inicio">Primeira coluna da cena.</param>
    public Vector4[] ReduzirColunas(double escala, double cenaX, int inicio, int largura)
    {
        (int De, float[] Pesos)[] pesos = Pesar(escala, cenaX, inicio, largura, X, Largura);
        Vector4[] saida = new Vector4[largura * Altura];

        Parallel.For(0, Altura, linha =>
        {
            for (int coluna = 0; coluna < largura; coluna++)
            {
                (int de, float[] p) = pesos[coluna];
                Vector4 soma = default;

                for (int i = 0; i < p.Length; i++)
                {
                    uint cor = Pixels[linha * Largura + de + i];
                    soma += new Vector4(cor & 255, cor >> 8 & 255, cor >> 16 & 255, cor >> 24) * p[i];
                }

                saida[linha * largura + coluna] = soma;
            }
        });

        return saida;
    }

    /// <summary>
    /// Reduz as linhas do que saiu de <see cref="ReduzirColunas"/>.
    /// </summary>
    public uint[] ReduzirLinhas(Vector4[] colunas, int largura, double escala, double cenaY, int inicio, int altura)
    {
        (int De, float[] Pesos)[] pesos = Pesar(escala, cenaY, inicio, altura, Y, Altura);
        uint[] saida = new uint[largura * altura];

        Parallel.For(0, altura, linha =>
        {
            (int de, float[] p) = pesos[linha];

            for (int coluna = 0; coluna < largura; coluna++)
            {
                Vector4 soma = default;

                for (int i = 0; i < p.Length; i++)
                {
                    soma += colunas[(de + i) * largura + coluna] * p[i];
                }

                // O filtro passa um pouco dos limites junto das bordas; a cor nunca pode passar da opacidade.
                float opacidade = MathF.Round(Math.Clamp(soma.W, 0, 255));
                soma = Vector4.Clamp(soma + new Vector4(0.5f), Vector4.Zero, new Vector4(opacidade));
                saida[linha * largura + coluna] = (uint)opacidade << 24 | (uint)soma.Z << 16 | (uint)soma.Y << 8 | (uint)soma.X;
            }
        });

        return saida;
    }

    /// <summary>
    /// Quanto cada pixel de origem conta em cada pixel da cena. Fora da camada é transparente: conta como zero, e a borda dela
    /// continua suave.
    /// </summary>
    private static (int De, float[] Pesos)[] Pesar(double escala, double cena, int inicio, int total, int camada, int tamanho)
    {
        double alcance = Alcance / escala;

        return [.. Enumerable.Range(inicio, total).Select(posicao =>
        {
            double centro = (posicao + 0.5 - cena) / escala - 0.5 - camada;
            int primeiro = (int)Math.Ceiling(centro - alcance), ultimo = (int)Math.Floor(centro + alcance);
            double[] todos = [.. Enumerable.Range(primeiro, ultimo - primeiro + 1).Select(i => Filtro((i - centro) * escala))];
            double soma = todos.Sum();
            int de = Math.Clamp(primeiro, 0, tamanho), ate = Math.Clamp(ultimo + 1, de, tamanho);
            return (de, (float[])[.. todos.Skip(de - primeiro).Take(ate - de).Select(peso => (float)(peso / soma))]);
        })];
    }

    private static double Filtro(double distancia)
    {
        double x = Math.Abs(distancia);
        return x < 1 ? (1.5 * x - 2.5) * x * x + 1 : x < 2 ? ((-0.5 * x + 2.5) * x - 4) * x + 2 : 0;
    }
}
