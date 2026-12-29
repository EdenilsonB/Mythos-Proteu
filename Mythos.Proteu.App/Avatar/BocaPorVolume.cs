using Mythos.Proteu.App.Models;

namespace Mythos.Proteu.App.Avatar;

/// <summary>
/// Transforma o volume do microfone na abertura da boca. Sobe rápido e desce devagar, passando pelas posições do meio, e só
/// troca de posição quando o volume muda de verdade: assim a boca não treme.
/// </summary>
public sealed class BocaPorVolume
{
    /// <summary>
    /// A partir deste volume, a boca abre.
    /// </summary>
    public const double Abre = 0.32;

    /// <summary>
    /// A maior abertura. A boca fechada é a zero. Cada formato do desenho a divide pelas posições que tiver.
    /// </summary>
    public const int MaisAberta = 8;

    // Volume zero e volume um, em decibéis, com a sensibilidade no meio. Uma sala quieta fica perto de -60; a fala, de -40 a -20.
    private const double Silencio = -62;
    private const double Alto = -17;

    // A sensibilidade soma ou tira até 25 decibéis.
    private const double DecibeisPorPonto = 0.5;

    // A partir deste volume, a boca está toda aberta.
    private const double Cheio = 0.88;

    // Fecha num volume um pouco menor do que o que a abriu.
    private const double Folga = 0.07;

    // Quanto a abertura precisa se afastar da posição atual para trocá-la. Meio seria o arredondamento comum.
    private const double Desvio = 0.75;

    // Posições por segundo, para nenhuma mudança ser de uma vez.
    private const double VelocidadeSubida = 75;
    private const double VelocidadeDescida = 50;

    private static readonly TimeSpan Subida = TimeSpan.FromMilliseconds(20);
    private static readonly TimeSpan Descida = TimeSpan.FromMilliseconds(80);

    // Depois de um atraso, ou de um tempo sem ser chamada (janela minimizada), a boca continua de onde estava.
    private static readonly TimeSpan IntervaloMaximo = TimeSpan.FromMilliseconds(50);

    private TimeSpan? _ultima;
    private double _abertura;

    /// <summary>
    /// De 0 a 1, já suavizado e com a sensibilidade.
    /// </summary>
    public double Volume { get; private set; }

    /// <summary>
    /// De 0 a <see cref="MaisAberta"/>.
    /// </summary>
    public int Boca { get; private set; }

    /// <param name="nivel">Nível do som, de 0 a 1 (RMS).</param>
    /// <param name="sensibilidade">De 0 a 100.</param>
    public int Atualizar(TimeSpan agora, double nivel, int sensibilidade)
    {
        TimeSpan passou = _ultima is { } ultima ? agora - ultima : TimeSpan.Zero;
        passou = TimeSpan.FromTicks(Math.Clamp(passou.Ticks, 0, IntervaloMaximo.Ticks));
        _ultima = agora;

        double alvo = Medir(nivel, sensibilidade);
        Volume += (alvo - Volume) * (1 - Math.Exp(-(passou / (alvo > Volume ? Subida : Descida))));

        double destino = Volume < (Boca > 0 ? Abre - Folga : Abre) ? 0
            : Math.Clamp(1 + (Volume - Abre) / (Cheio - Abre) * (MaisAberta - 1), 1, MaisAberta);
        _abertura = Math.Clamp(destino, _abertura - VelocidadeDescida * passou.TotalSeconds,
            _abertura + VelocidadeSubida * passou.TotalSeconds);

        if (Math.Abs(_abertura - Boca) >= Desvio)
        {
            Boca = (int)Math.Round(_abertura);
        }

        return Boca;
    }

    public static double Medir(double nivel, int sensibilidade)
    {
        if (!(nivel > 0))
        {
            return 0;
        }

        double decibeis = 20 * Math.Log10(nivel) + (sensibilidade - ConfiguracaoProteu.SensibilidadePadrao) * DecibeisPorPonto;
        return Math.Clamp((decibeis - Silencio) / (Alto - Silencio), 0, 1);
    }
}
