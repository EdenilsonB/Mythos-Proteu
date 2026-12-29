using System.Runtime.InteropServices;

namespace Mythos.Proteu.App.Services.Audio;

/// <summary>
/// Mede o volume de um bloco de som. Do som em si, nada é guardado.
/// </summary>
public static class NivelSom
{
    /// <summary>
    /// Os formatos que <see cref="Somar"/> sabe ler.
    /// </summary>
    public static bool Conhece(int bits, bool numeroDecimal)
    {
        return numeroDecimal ? bits == 32 : bits is 16 or 24 or 32;
    }

    /// <summary>
    /// Soma os quadrados das amostras, por canal: há microfones que só falam em um dos lados, e a média deles mediria a metade.
    /// </summary>
    public static void Somar(ReadOnlySpan<byte> dados, int bits, bool numeroDecimal, Span<double> canais)
    {
        int bytes = bits / 8;

        for (int i = 0; (i + 1) * bytes <= dados.Length; i++)
        {
            double valor = Ler(dados.Slice(i * bytes, bytes), bits, numeroDecimal);

            if (double.IsFinite(valor))
            {
                canais[i % canais.Length] += valor * valor;
            }
        }
    }

    /// <returns>De -1 a 1.</returns>
    public static double Ler(ReadOnlySpan<byte> amostra, int bits, bool numeroDecimal)
    {
        return bits switch
        {
            16 => MemoryMarshal.Read<short>(amostra) / 32768.0,
            24 => (amostra[0] << 8 | amostra[1] << 16 | amostra[2] << 24) / 2147483648.0,
            _ when numeroDecimal => MemoryMarshal.Read<float>(amostra),
            _ => MemoryMarshal.Read<int>(amostra) / 2147483648.0
        };
    }

    /// <param name="amostras">Por canal.</param>
    public static float Nivel(ReadOnlySpan<double> canais, long amostras)
    {
        double maior = 0;

        foreach (double canal in canais)
        {
            maior = Math.Max(maior, canal);
        }

        return amostras > 0 ? (float)Math.Min(1, Math.Sqrt(maior / amostras)) : 0;
    }
}
