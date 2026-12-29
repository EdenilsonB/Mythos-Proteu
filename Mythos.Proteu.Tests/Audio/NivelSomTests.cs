using Mythos.Proteu.App.Services.Audio;

namespace Mythos.Proteu.Tests.Audio;

/// <summary>
/// Medida do volume com sinais sintéticos, nos formatos que o Windows usa.
/// </summary>
public class NivelSomTests
{
    private static readonly double[] Senoide = [.. Enumerable.Range(0, 4800).Select(i => 0.5 * Math.Sin(i * Math.Tau / 48))];

    [Theory]
    [InlineData(16, false)]
    [InlineData(24, false)]
    [InlineData(32, false)]
    [InlineData(32, true)]
    public void Todos_os_formatos_medem_igual(int bits, bool numeroDecimal)
    {
        Assert.True(NivelSom.Conhece(bits, numeroDecimal));
        Assert.Equal(0.5 / Math.Sqrt(2), Medir([.. Senoide.SelectMany(valor => Converter(valor, bits, numeroDecimal))], bits, numeroDecimal, 1), 3);
    }

    [Fact]
    public void Som_em_um_lado_so_nao_e_medido_pela_metade()
    {
        byte[] dados = [.. Senoide.SelectMany(valor => Converter(0, 32, true).Concat(Converter(valor, 32, true)))];

        Assert.Equal(0.5 / Math.Sqrt(2), Medir(dados, 32, true, 2), 3);
    }

    [Fact]
    public void Silencio_vazio_e_valor_invalido()
    {
        Assert.Equal(0, Medir(new byte[4800], 16, false, 1));
        Assert.Equal(0, NivelSom.Nivel([0.0], 0));
        Assert.Equal(0, Medir([.. Converter(double.NaN, 32, true), .. Converter(double.PositiveInfinity, 32, true)], 32, true, 1));
        Assert.Equal(1, Medir([.. Converter(9, 32, true)], 32, true, 1));
        Assert.False(NivelSom.Conhece(8, false));
        Assert.False(NivelSom.Conhece(64, true));
    }

    private static float Medir(byte[] dados, int bits, bool numeroDecimal, int canais)
    {
        double[] soma = new double[canais];
        NivelSom.Somar(dados, bits, numeroDecimal, soma);
        return NivelSom.Nivel(soma, dados.Length / (bits / 8) / canais);
    }

    private static byte[] Converter(double valor, int bits, bool numeroDecimal)
    {
        if (numeroDecimal)
        {
            return BitConverter.GetBytes((float)valor);
        }

        byte[] inteiro = BitConverter.GetBytes((int)(valor * int.MaxValue));
        return inteiro[(4 - bits / 8)..];
    }
}
