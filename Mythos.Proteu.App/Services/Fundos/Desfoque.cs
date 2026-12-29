using System.Numerics;
using Mythos.Proteu.Camera.Quadros;

namespace Mythos.Proteu.App.Services.Fundos;

/// <summary>
/// Desfoca um quadro inteiro. São três médias móveis seguidas em cada direção, quase iguais a uma gaussiana e com o mesmo custo
/// em qualquer força.
/// </summary>
public static class Desfoque
{
    public const int Maximo = 100;

    // Desvio padrão, em pixels do quadro, na força máxima.
    private const double DesvioMaximo = 28;

    // Sobra processador para a transmissão e para quem está na reunião.
    private static readonly ParallelOptions Paralelo = new()
    {
        MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2)
    };

    /// <param name="forca">De 0 a <see cref="Maximo"/>.</param>
    /// <returns>O próprio quadro na força zero; senão, um novo.</returns>
    public static uint[] Aplicar(uint[] quadro, int forca)
    {
        if (forca <= 0)
        {
            return quadro;
        }

        double desvio = DesvioMaximo * Math.Min(forca, Maximo) / Maximo;
        float raio = (float)((Math.Sqrt(4 * desvio * desvio + 1) - 1) / 2);

        // Cada passagem devolve o quadro deitado: as duas usam as linhas, e a segunda o põe de pé.
        uint[] deitado = Linhas(quadro, FormatoQuadro.Largura, FormatoQuadro.Altura, raio);
        return Linhas(deitado, FormatoQuadro.Altura, FormatoQuadro.Largura, raio);
    }

    private static uint[] Linhas(uint[] origem, int largura, int altura, float raio)
    {
        uint[] saida = new uint[origem.Length];

        Parallel.For(0, altura, Paralelo, () => (new Vector4[largura], new Vector4[largura]), (linha, _, apoio) =>
        {
            (Vector4[] a, Vector4[] b) = apoio;

            for (int i = 0; i < largura; i++)
            {
                uint cor = origem[linha * largura + i];
                a[i] = new Vector4(cor & 255, cor >> 8 & 255, cor >> 16 & 255, 255);
            }

            Media(a, b, raio);
            Media(b, a, raio);
            Media(a, b, raio);

            for (int i = 0; i < largura; i++)
            {
                Vector4 cor = b[i] + new Vector4(0.5f);
                saida[i * altura + linha] = 0xFF000000 | (uint)cor.Z << 16 | (uint)cor.Y << 8 | (uint)cor.X;
            }

            return apoio;
        }, _ => { });

        return saida;
    }

    /// <summary>
    /// Fora da linha, vale o pixel da ponta: preto ali escureceria as bordas.
    /// </summary>
    private static void Media(Vector4[] de, Vector4[] para, float raio)
    {
        int inteiro = (int)raio, ultimo = de.Length - 1;

        // As duas pontas entram só em parte, para a força mudar sem degraus.
        float parte = raio - inteiro, divisor = 1 / (2 * raio + 1);
        Vector4 soma = default;

        for (int i = -inteiro; i <= inteiro; i++)
        {
            soma += de[Math.Clamp(i, 0, ultimo)];
        }

        for (int i = 0; i <= ultimo; i++)
        {
            Vector4 antes = de[Math.Max(i - inteiro - 1, 0)], depois = de[Math.Min(i + inteiro + 1, ultimo)];
            para[i] = (soma + (antes + depois) * parte) * divisor;
            soma += depois - de[Math.Max(i - inteiro, 0)];
        }
    }
}
