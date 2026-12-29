using System.Diagnostics;

namespace Mythos.Proteu.App.Services.Audio;

/// <summary>
/// Mantém o microfone aberto só enquanto alguém precisa dele, e tenta de novo sozinho quando ele falta. Tem thread própria; o
/// evento chega por ela.
/// </summary>
public sealed class EscutaMicrofone : IDisposable
{
    private static readonly TimeSpan Leitura = TimeSpan.FromMilliseconds(20);

    // Sem chegar som nenhum por este tempo, o nível é zero.
    private static readonly TimeSpan SemSom = TimeSpan.FromMilliseconds(200);

    private readonly IFonteAudio _fonte;
    private readonly TimeSpan _tentarDeNovo;
    private readonly AutoResetEvent _acordar = new(false);
    private readonly Thread _thread;
    private volatile bool _querer;
    private volatile bool _sair;
    private volatile string? _escolhido;
    private volatile bool _conferir;
    private volatile float _nivel;
    private volatile Tom _tom;
    private volatile EstadoMicrofone _estado;

    // Só da thread.
    private IEscuta? _aberta;
    private string? _idAberto;
    private long _ultimoSom;
    private long _ultimaConferencia;

    /// <param name="tentarDeNovo">Intervalo entre as tentativas, e entre as conferências de qual é o padrão do Windows.</param>
    public EscutaMicrofone(IFonteAudio fonte, TimeSpan? tentarDeNovo = null)
    {
        _fonte = fonte;
        _tentarDeNovo = tentarDeNovo ?? TimeSpan.FromSeconds(1);
        _thread = new Thread(Correr) { IsBackground = true, Name = "Microfone" };
        _thread.Start();
    }

    /// <summary>
    /// <see cref="Estado"/> mudou.
    /// </summary>
    public event Action? EstadoAlterado;

    public EstadoMicrofone Estado => _estado;

    /// <summary>
    /// O último. Nível zero se não estiver aberto.
    /// </summary>
    public Som Som => new(_nivel, _tom);

    /// <summary>
    /// Só com o avatar, com a boca livre e com alguém para ver. Fora disso, o ícone de microfone do Windows ficaria aceso à toa.
    /// </summary>
    public static bool Precisa(bool avatar, bool bocaParada, bool cameraLigada, bool previaVisivel)
    {
        return avatar && !bocaParada && (cameraLigada || previaVisivel);
    }

    /// <param name="id">Null para o padrão do Windows.</param>
    public void Escolher(string? id)
    {
        _escolhido = id;
        _conferir = true;
        _acordar.Set();
    }

    public void Usar(bool querer)
    {
        if (_querer != querer)
        {
            _querer = querer;
            _acordar.Set();
        }
    }

    public void Dispose()
    {
        _sair = true;
        _acordar.Set();
        _thread.Join();
        _acordar.Dispose();
    }

    private void Correr()
    {
        try
        {
            while (!_sair)
            {
                _acordar.WaitOne(Passo());
            }
        }
        finally
        {
            Soltar();
        }
    }

    /// <returns>Quanto esperar até o próximo.</returns>
    private TimeSpan Passo()
    {
        if (!_querer)
        {
            Soltar();
            Mudar(EstadoMicrofone.Fechado);
            return Timeout.InfiniteTimeSpan;
        }

        try
        {
            if (_aberta is null || _conferir || Stopwatch.GetElapsedTime(_ultimaConferencia) >= _tentarDeNovo)
            {
                AbrirOCerto();
            }

            if (_aberta!.Ler() is { } som)
            {
                (_nivel, _tom) = (som.Nivel, som.Tom);
                _ultimoSom = Stopwatch.GetTimestamp();
            }
            else if (Stopwatch.GetElapsedTime(_ultimoSom) > SemSom)
            {
                (_nivel, _tom) = (0, Tom.Incerto);
            }

            Mudar(EstadoMicrofone.Aberto);
            return Leitura;
        }
        catch (Exception e)
        {
            // Nada que venha do áudio pode derrubar a câmera.
            Soltar();
            Mudar(e is MicrofoneException { Motivo: var motivo } ? motivo : EstadoMicrofone.Falhou);
            return _tentarDeNovo;
        }
    }

    /// <summary>
    /// Também troca quando o usuário muda o padrão do Windows. Um escolhido que falta não é trocado por outro.
    /// </summary>
    private void AbrirOCerto()
    {
        _conferir = false;
        _ultimaConferencia = Stopwatch.GetTimestamp();
        string certo = _escolhido ?? _fonte.IdPadrao() ?? throw new MicrofoneException(EstadoMicrofone.Ausente);

        if (_aberta is null || certo != _idAberto)
        {
            Soltar();
            _aberta = _fonte.Abrir(certo);
            _idAberto = certo;
        }
    }

    private void Soltar()
    {
        (_nivel, _tom) = (0, Tom.Incerto);
        IEscuta? aberta = _aberta;
        (_aberta, _idAberto) = (null, null);

        try
        {
            aberta?.Dispose();
        }
        catch (Exception)
        {
            // Já não funcionava.
        }
    }

    private void Mudar(EstadoMicrofone estado)
    {
        if (estado != _estado)
        {
            _estado = estado;
            EstadoAlterado?.Invoke();
        }
    }
}
