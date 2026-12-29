using System.Diagnostics;
using Mythos.Proteu.App.Services.Origens;
using Mythos.Proteu.Camera.Quadros;

namespace Mythos.Proteu.App.Services.Camera;

/// <summary>
/// Pede os quadros à origem e os passa para a prévia e, com a câmera ligada, para a memória do componente. Tem thread própria;
/// os eventos chegam por ela.
/// </summary>
/// <param name="abrirMemoria">Null enquanto o Windows não tiver aberto o componente.</param>
public sealed class Transmissao : IDisposable
{
    // Sem nenhum quadro entregue por este tempo, ninguém está usando a câmera.
    private static readonly TimeSpan SemUso = TimeSpan.FromSeconds(1.5);
    private static readonly TimeSpan PassoAnimada = TimeSpan.FromSeconds(1.0 / FormatoQuadro.QuadrosPorSegundo);

    // Parada, só precisa dizer que está viva e ver se a câmera está em uso.
    private static readonly TimeSpan PassoParada = TimeSpan.FromMilliseconds(200);

    private readonly Func<MemoriaQuadros?> _abrirMemoria;
    private readonly AutoResetEvent _acordar = new(false);
    private readonly Thread _thread;
    private readonly uint[] _quadro = new uint[FormatoQuadro.Pixels];
    private volatile IOrigemQuadro? _nova;
    private volatile bool _ligada;
    private volatile bool _previaVisivel = true;
    private volatile bool _sair;

    // Só da thread.
    private IOrigemQuadro? _origem;
    private MemoriaQuadros? _memoria;
    private bool _temQuadro;
    private bool _publicar;
    private long _entregues;
    private long _ultimaEntrega;

    public Transmissao(Func<MemoriaQuadros?> abrirMemoria)
    {
        _abrirMemoria = abrirMemoria;
        _thread = new Thread(Correr) { IsBackground = true, Name = "Transmissão" };
        _thread.Start();
    }

    /// <summary>
    /// Quadro novo. O vetor é reaproveitado: copie antes de voltar.
    /// </summary>
    public event Action<uint[]>? QuadroDesenhado;

    /// <summary>
    /// <see cref="Uso"/> mudou.
    /// </summary>
    public event Action? UsoAlterado;

    public UsoCamera Uso { get; private set; }

    public void Usar(IOrigemQuadro origem)
    {
        _nova = origem;
        _acordar.Set();
    }

    public void Ligar()
    {
        _ligada = true;
        _acordar.Set();
    }

    public void Desligar()
    {
        _ligada = false;
        _acordar.Set();
    }

    /// <summary>
    /// Com a janela minimizada e ninguém usando a câmera, uma origem animada não é desenhada.
    /// </summary>
    public void MostrarPrevia(bool visivel)
    {
        _previaVisivel = visivel;
        _acordar.Set();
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
                long inicio = Stopwatch.GetTimestamp();
                Passo();
                bool animando = _origem is { Animada: true } && (_previaVisivel || Uso == UsoCamera.EmUso);
                TimeSpan espera = animando ? PassoAnimada - Stopwatch.GetElapsedTime(inicio)
                    : _ligada ? PassoParada
                    : Timeout.InfiniteTimeSpan;
                _acordar.WaitOne(espera < TimeSpan.Zero && espera != Timeout.InfiniteTimeSpan ? TimeSpan.Zero : espera);
            }
        }
        finally
        {
            SoltarMemoria();
        }
    }

    private void Passo()
    {
        AcompanharMemoria();

        if (_nova is { } nova && nova != _origem)
        {
            _origem = nova;
        }

        if (_origem is { } origem && (!origem.Animada || _previaVisivel || Uso == UsoCamera.EmUso) && origem.Desenhar(_quadro))
        {
            _temQuadro = true;
            _publicar = true;
            QuadroDesenhado?.Invoke(_quadro);
        }

        if (_memoria is { Compativel: true } memoria)
        {
            if (_publicar && _temQuadro)
            {
                memoria.Publicar(_quadro);
                _publicar = false;
            }

            memoria.Pulsar();
        }
    }

    private void AcompanharMemoria()
    {
        if (!_ligada)
        {
            SoltarMemoria();
            MudarUso(UsoCamera.Livre);
            return;
        }

        if (_memoria is null)
        {
            _memoria = _abrirMemoria();

            if (_memoria is null)
            {
                return;
            }

            _entregues = _memoria.Compativel ? _memoria.Entregues : 0;
            _ultimaEntrega = 0;
            _publicar = true;
        }

        if (!_memoria.Compativel)
        {
            MudarUso(UsoCamera.OutraVersao);
            return;
        }

        long entregues = _memoria.Entregues;

        if (entregues != _entregues)
        {
            _entregues = entregues;
            _ultimaEntrega = Stopwatch.GetTimestamp();
        }

        MudarUso(_ultimaEntrega != 0 && Stopwatch.GetElapsedTime(_ultimaEntrega) < SemUso ? UsoCamera.EmUso : UsoCamera.Livre);
    }

    private void MudarUso(UsoCamera uso)
    {
        if (uso != Uso)
        {
            Uso = uso;
            UsoAlterado?.Invoke();
        }
    }

    private void SoltarMemoria()
    {
        if (_memoria is { Compativel: true } memoria)
        {
            memoria.Despedir();
        }

        _memoria?.Dispose();
        _memoria = null;
    }
}

public enum UsoCamera
{
    Livre,

    /// <summary>Algum programa está recebendo os quadros.</summary>
    EmUso,

    /// <summary>O componente instalado não entende este programa.</summary>
    OutraVersao
}
