namespace Mythos.Proteu.App.Services.Audio;

/// <summary>
/// Recebe os blocos de um microfone e devolve só o volume e o tom deles. As últimas amostras, que a medida do tom precisa, ficam
/// aqui dentro e são apagadas por <see cref="Limpar"/>.
/// </summary>
/// <param name="taxa">Amostras por segundo, por canal.</param>
public sealed class MedidorSom(int bits, bool numeroDecimal, int canais, int taxa)
{
    // Abaixo disto (-66 dB) não há voz para analisar.
    private const float NivelMinimo = 0.0005f;

    private readonly double[] _somas = new double[canais];
    private readonly AnaliseTom _tom = new(taxa);
    private long _amostras;

    public void Juntar(ReadOnlySpan<byte> dados)
    {
        NivelSom.Somar(dados, bits, numeroDecimal, _somas);
        int bytes = bits / 8, quadros = dados.Length / (bytes * canais);

        for (int quadro = 0; quadro < quadros; quadro++)
        {
            double soma = 0;

            for (int canal = 0; canal < canais; canal++)
            {
                soma += NivelSom.Ler(dados.Slice((quadro * canais + canal) * bytes, bytes), bits, numeroDecimal);
            }

            _tom.Juntar((float)(soma / canais));
        }

        _amostras += quadros;
    }

    /// <summary>
    /// Um bloco que o Windows marcou como mudo.
    /// </summary>
    public void JuntarSilencio(int quadros)
    {
        _tom.Limpar();
        _amostras += quadros;
    }

    /// <returns>Desde a última leitura, ou null se nada chegou.</returns>
    public Som? Ler()
    {
        if (_amostras == 0)
        {
            return null;
        }

        float nivel = NivelSom.Nivel(_somas, _amostras);
        Array.Clear(_somas);
        _amostras = 0;
        return new Som(nivel, nivel < NivelMinimo ? Tom.Incerto : _tom.Medir());
    }

    public void Limpar()
    {
        Array.Clear(_somas);
        _amostras = 0;
        _tom.Limpar();
    }
}
