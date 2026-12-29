using System.Diagnostics;
using Mythos.Proteu.App.Avatar;
using Mythos.Proteu.App.Models;
using Mythos.Proteu.App.Services.Audio;

namespace Mythos.Proteu.App.Services.Origens;

/// <summary>
/// O avatar, com a boca seguindo o volume e o tom do microfone. Cada vez que o avatar volta a ser a origem, use uma nova.
/// </summary>
public sealed class OrigemAvatar : IOrigemQuadro
{
    private readonly Func<Som> _som;
    private readonly Func<TimeSpan> _relogio;
    private readonly BocaPorVolume _volumeBoca = new();
    private readonly BocaPorTom _boca;
    private readonly Piscar _piscar;
    private readonly Movimento _movimento;
    private readonly CenaAvatar _cena = new();

    // O do quadro em andamento: a boca é escolhida e desenhada pelo mesmo, ainda que ele seja trocado no meio.
    private DesenhoAvatar _emUso;
    private (PoseAvatar Pose, Fundo Fundo, DesenhoAvatar Desenho)? _ultimo;

    // Mudam pela thread da interface e são lidos na da transmissão.
    private volatile DesenhoAvatar _desenho;
    private volatile Fundo _fundo = new(0);
    private volatile int _sensibilidade = ConfiguracaoProteu.SensibilidadePadrao;
    private volatile int _intensidade = ConfiguracaoProteu.MovimentoPadrao;
    private volatile bool _bocaParada;
    private double _volume;

    public OrigemAvatar(DesenhoAvatar desenho, Func<Som> som) : this(desenho, som, () => Stopwatch.GetElapsedTime(0), Random.Shared)
    {
    }

    /// <param name="som">O som de agora. Nível zero com o microfone fechado.</param>
    /// <param name="relogio">Tempo desde um começo qualquer.</param>
    public OrigemAvatar(DesenhoAvatar desenho, Func<Som> som, Func<TimeSpan> relogio, Random acaso)
    {
        (_desenho, _emUso, _som, _relogio) = (desenho, desenho, som, relogio);
        (_piscar, _movimento) = (new Piscar(acaso), new Movimento(acaso));
        _boca = new BocaPorTom(formato => _emUso.Passos(formato));
    }

    public bool Animada => true;

    /// <summary>
    /// Trocar não interrompe a fala: a boca continua na mesma altura, no passo mais próximo que o novo tiver, e a
    /// cabeça, na mesma inclinação.
    /// </summary>
    public DesenhoAvatar Desenho { get => _desenho; set => _desenho = value; }

    public Fundo Fundo { get => _fundo; set => _fundo = value; }

    /// <summary>
    /// De 0 a 100.
    /// </summary>
    public int Sensibilidade { get => _sensibilidade; set => _sensibilidade = value; }

    /// <summary>
    /// Do movimento da cabeça e do cabelo, de 0 a 100.
    /// </summary>
    public int Intensidade { get => _intensidade; set => _intensidade = value; }

    /// <summary>
    /// Fecha a boca na hora, sem a descida suave.
    /// </summary>
    public bool BocaParada { get => _bocaParada; set => _bocaParada = value; }

    /// <summary>
    /// De 0 a 1, para o medidor.
    /// </summary>
    public double Volume => Volatile.Read(ref _volume);

    public bool Desenhar(Span<uint> quadro)
    {
        TimeSpan agora = _relogio();
        _emUso = _desenho;
        bool parada = _bocaParada;
        Som ouvido = parada ? default : _som();
        int abertura = _volumeBoca.Atualizar(agora, ouvido.Nivel, _sensibilidade);

        if (parada)
        {
            abertura = 0;
            _boca.Fechar();
        }

        PosicaoBoca boca = _boca.Atualizar(agora, abertura, ouvido.Tom);
        Volatile.Write(ref _volume, parada ? 0 : _volumeBoca.Volume);
        PoseAvatar pose = _movimento.Em(agora, boca.Passo > 0, _intensidade) with { Boca = boca, Olhos = _piscar.Em(agora) };
        (PoseAvatar Pose, Fundo Fundo, DesenhoAvatar Desenho) novo = (pose, _fundo, _emUso);

        if (_ultimo == novo)
        {
            return false;
        }

        novo.Desenho.Compor(quadro, novo.Pose, novo.Fundo, _cena);
        _ultimo = novo;
        return true;
    }
}
