using Mythos.Proteu.App.Services.Audio;

namespace Mythos.Proteu.App.Avatar;

/// <summary>
/// Junta a abertura, que vem do volume, ao formato, que vem do tom da voz. Ao trocar de formato, a boca passa por uma altura que
/// os dois têm: nunca pula da mais aberta de um para a mais aberta do outro.
/// </summary>
/// <param name="passos">Quantas aberturas o desenho tem em cada formato, fora a fechada.</param>
public sealed class BocaPorTom(Func<FormatoBoca, int> passos)
{
    // Tempo mínimo em cada formato.
    private static readonly TimeSpan Minimo = TimeSpan.FromMilliseconds(90);

    // Quanto um tom novo precisa durar. A falta de certeza espera mais: entre duas vogais, a consoante passa por ela.
    private static readonly TimeSpan Confirmar = TimeSpan.FromMilliseconds(30);
    private static readonly TimeSpan ConfirmarIncerto = TimeSpan.FromMilliseconds(120);

    private static readonly TimeSpan IntervaloMaximo = TimeSpan.FromMilliseconds(50);

    // Alturas do A mais aberto por segundo. Um pouco acima do ritmo do volume, para não atrasá-lo.
    private const double Velocidade = 12;

    // Só para S, F e CH: os dentes quase juntos.
    private const double AberturaChiado = 0.4;

    private TimeSpan? _ultima;
    private TimeSpan _trocou;
    private TimeSpan _desde;
    private FormatoBoca _formato;
    private Tom _tom;
    private double _altura;

    /// <param name="abertura">De 0 a <see cref="BocaPorVolume.MaisAberta"/>.</param>
    public PosicaoBoca Atualizar(TimeSpan agora, int abertura, Tom tom)
    {
        double passou = _ultima is { } ultima ? Math.Clamp((agora - ultima).TotalSeconds, 0, IntervaloMaximo.TotalSeconds) : 0;
        _ultima = agora;

        if (tom != _tom)
        {
            (_tom, _desde) = (tom, agora);
        }

        // Fechada, o próximo formato já pode ser qualquer um.
        bool fechada = _altura == 0;
        FormatoBoca querido = Escolher(agora, fechada);

        // Altura em que os dois formatos se encontram. Só desce até ela; se já estiver abaixo, troca na hora.
        double encontro = Altura(querido);

        if (querido != _formato && (fechada || _altura <= encontro + 0.001))
        {
            (_formato, _trocou) = (querido, agora);

            // O quadro da troca mantém a altura; a boca volta a andar no seguinte.
            passou = fechada ? passou : 0;
        }

        double destino = Altura(_formato) * abertura / BocaPorVolume.MaisAberta;
        destino = tom == Tom.Chiado && _formato == FormatoBoca.E ? Math.Min(destino, Altura(_formato) * AberturaChiado) : destino;
        destino = querido != _formato ? Math.Min(destino, encontro) : destino;
        _altura = Math.Clamp(destino, _altura - Velocidade * passou, _altura + Velocidade * passou);

        int total = passos(_formato);
        int passo = Math.Clamp((int)Math.Ceiling(_altura / Altura(_formato) * total - 0.01), 0, total);
        return passo == 0 ? default : new PosicaoBoca(_formato, passo);
    }

    /// <summary>
    /// Fecha na hora.
    /// </summary>
    public void Fechar()
    {
        _altura = 0;
    }

    private FormatoBoca Escolher(TimeSpan agora, bool fechada)
    {
        FormatoBoca candidato = _tom switch
        {
            Tom.E or Tom.Chiado => FormatoBoca.E,
            Tom.O => FormatoBoca.O,
            Tom.U => FormatoBoca.U,
            _ => FormatoBoca.A
        };

        bool confirmado = agora - _desde >= (_tom == Tom.Incerto ? ConfirmarIncerto : Confirmar);
        return fechada || (confirmado && agora - _trocou >= Minimo) ? candidato : _formato;
    }

    /// <summary>
    /// Altura da abertura maior de cada formato, comparada à do A. Serve só para a troca ser suave: um desenho com outras
    /// proporções continua funcionando.
    /// </summary>
    private static double Altura(FormatoBoca formato)
    {
        return formato switch
        {
            FormatoBoca.E => 0.36,
            FormatoBoca.O => 0.86,
            FormatoBoca.U => 0.40,
            _ => 1
        };
    }
}
