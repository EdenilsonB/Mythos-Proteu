using System.Diagnostics;
using System.Runtime.InteropServices;
using Mythos.Proteu.Camera.Interop;
using Mythos.Proteu.Camera.Quadros;

namespace Mythos.Proteu.Camera.Fonte;

/// <summary>O fluxo de vídeo. Os pedidos entram numa fila e uma thread entrega um quadro a cada 1/30 s.</summary>
[ClassInterface(ClassInterfaceType.None)]
public sealed unsafe class Fluxo : Gerador, IMFMediaStream, IMFMediaStream2
{
    public const int Parado = 0, Pausado = 1, Rodando = 2;

    private const int Amostras = 10;

    [DllImport("kernel32")] private static extern nint CreateWaitableTimerExW(nint s, nint nome, int flags, int acesso);
    [DllImport("kernel32")] private static extern int SetWaitableTimer(nint h, in long quando, int periodo, nint rotina, nint arg, int acordar);
    [DllImport("kernel32")] private static extern int WaitForSingleObject(nint h, int ms);
    [DllImport("kernel32")] private static extern int CloseHandle(nint h);

    private readonly Lock _trava = new();
    private readonly FonteCamera _fonte;
    private readonly Queue<nint> _pedidos = new();
    private readonly SaidaQuadros _saida = new(MemoriaComponente.Atual, () => Environment.TickCount64);
    private readonly nint _descritor;
    private nint _alocador;
    private bool _alocadorPronto;
    private Guid _formato;
    private int _estado;
    private int _volta;

    public Fluxo(FonteCamera fonte)
    {
        _fonte = fonte;
        Mf.Certo(Mf.SetGuid(A, Mf.StreamCategory, Mf.PinCapture));
        Mf.Certo(Mf.SetU32(A, Mf.StreamId, 0));
        Mf.Certo(Mf.SetU32(A, Mf.StreamShared, 1));
        Mf.Certo(Mf.SetU32(A, Mf.StreamSourceTypes, 1));

        nint* tipos = stackalloc nint[2];
        tipos[0] = Mf.CriarTipo(Mf.Nv12);
        tipos[1] = Mf.CriarTipo(Mf.Rgb32);
        Mf.Certo(Mf.MFCreateStreamDescriptor(0, 2, tipos, out _descritor));
        nint trata = Mf.Obter(_descritor, 34);
        Mf.Certo(Mf.Chamar(trata, 6, tipos[0]));
        Marshal.Release(trata);
        Marshal.Release(tipos[0]);
        Marshal.Release(tipos[1]);
    }

    ~Fluxo()
    {
        if (_descritor != 0)
        {
            Marshal.Release(_descritor);
        }

        Mf.Soltar(ref _alocador);
    }

    /// <summary>Sem somar referência: vale enquanto o fluxo viver.</summary>
    internal nint Descritor => _descritor;

    internal nint AtributosNativos => A;

    internal int Estado => _estado;

    internal int UsarAlocador(nint alocador)
    {
        if (alocador == 0)
        {
            return Mf.Pointer;
        }

        int hr = Marshal.QueryInterface(alocador, in Mf.IidAllocator, out nint novo);
        if (hr < 0)
        {
            return hr;
        }

        lock (_trava)
        {
            if (_estado != Parado)
            {
                Marshal.Release(novo);
                return Mf.InvalidTransition;
            }

            Mf.Soltar(ref _alocador);
            _alocador = novo;
            _alocadorPronto = false;
        }

        return Mf.Ok;
    }

    /// <param name="tipo">IMFMediaType, ou 0 para continuar no atual.</param>
    internal void Iniciar(nint tipo)
    {
        lock (_trava)
        {
            if (tipo != 0)
            {
                Guid formato = Mf.GetGuid(tipo, Mf.MtSubtype);
                if (formato != Mf.Nv12 && formato != Mf.Rgb32)
                {
                    Mf.Certo(Mf.InvalidArg);
                }

                if (_alocador == 0)
                {
                    // Só dentro do Windows alguém oferece um alocador; na leitura direta, usa o próprio.
                    Mf.Certo(Mf.MFCreateVideoSampleAllocatorEx(in Mf.IidAllocator, out _alocador));
                }

                if (_alocadorPronto)
                {
                    Mf.Chamar(_alocador, 4);
                    _alocadorPronto = false;
                }

                Mf.Certo(Mf.Chamar(_alocador, 5, Amostras, tipo));
                _alocadorPronto = true;
                _formato = formato;
            }

            if (!_alocadorPronto)
            {
                Mf.Certo(Mf.InvalidTransition);
            }

            bool ligar = _estado == Parado;
            _estado = Rodando;
            Mf.Certo(Mf.Evento(Fila, 202));
            if (ligar)
            {
                int volta = ++_volta;
                new Thread(() => Entregar(volta)) { IsBackground = true, Name = "Mythos Proteu" }.Start();
            }
        }
    }

    internal void Parar(bool avisar)
    {
        lock (_trava)
        {
            if (_estado == Parado)
            {
                return;
            }

            _estado = Parado;
            _volta++;
            while (_pedidos.TryDequeue(out nint token))
            {
                Mf.Soltar(ref token);
            }

            if (avisar)
            {
                Mf.Evento(Fila, 208);
            }
        }
    }

    internal void Encerrar()
    {
        Parar(avisar: false);
        lock (_trava)
        {
            if (_alocadorPronto)
            {
                Mf.Chamar(_alocador, 4);
                _alocadorPronto = false;
            }
        }

        EncerrarFila();
    }

    /// <summary>Thread própria: uma exceção aqui derrubaria o serviço do Windows, então nenhuma passa.</summary>
    private void Entregar(int volta)
    {
        nint relogio = 0;
        try
        {
            // O de alta precisão; sem ele, o passo comum do Windows é de até 15 ms.
            relogio = CreateWaitableTimerExW(0, 0, 2, 0x1F0003);
            long inicio = Stopwatch.GetTimestamp();
            for (long passo = 1; ; passo++)
            {
                long falta = passo * FormatoQuadro.Duracao - Stopwatch.GetElapsedTime(inicio).Ticks;
                if (falta < -FormatoQuadro.Duracao)
                {
                    // Atrasou mais de um quadro: segue daqui, sem correr atrás.
                    inicio = Stopwatch.GetTimestamp();
                    passo = 0;
                }
                else if (falta > 0)
                {
                    if (relogio == 0 || SetWaitableTimer(relogio, -falta, 0, 0, 0, 0) == 0)
                    {
                        Thread.Sleep((int)(falta / 10_000));
                    }
                    else
                    {
                        WaitForSingleObject(relogio, 1000);
                    }
                }

                lock (_trava)
                {
                    if (_volta != volta)
                    {
                        return;
                    }

                    if (_estado == Rodando && _pedidos.TryPeek(out nint token))
                    {
                        int hr = Mandar(token);

                        // Todas as amostras estão com quem lê: o pedido espera a próxima vez.
                        if (hr != Mf.AllocatorEmpty)
                        {
                            _pedidos.Dequeue();
                            Mf.Soltar(ref token);
                            Mf.Certo(hr);
                        }
                    }
                }
            }
        }
        catch (Exception e)
        {
            MemoriaComponente.Atual?.Anotar(e.HResult);
            Mf.Evento(Fila, 1, 0, e.HResult < 0 ? e.HResult : Mf.Fail);
        }
        finally
        {
            if (relogio != 0)
            {
                CloseHandle(relogio);
            }
        }
    }

    private int Mandar(nint token)
    {
        nint amostra = 0, memoria = 0, plana = 0;
        int hr = Mf.Chamar(_alocador, 6, (nint)(&amostra));
        if (hr < 0)
        {
            return hr;
        }

        try
        {
            Mf.Certo(Mf.Chamar(amostra, 40, 0, (nint)(&memoria)));
            Mf.Certo(Marshal.QueryInterface(memoria, in Mf.Iid2DBuffer2, out plana));
            byte* linha, inicio;
            int passo, tamanho;
            Mf.Certo(((delegate* unmanaged<nint, int, byte**, int*, byte**, int*, int>)Mf.M(plana, 10))(plana, 2, &linha, &passo, &inicio, &tamanho));
            bool nv12 = _formato == Mf.Nv12;
            try
            {
                int linhas = nv12 ? FormatoQuadro.Altura * 3 / 2 : FormatoQuadro.Altura;
                int bytes = nv12 ? FormatoQuadro.Largura : FormatoQuadro.Largura * 4;
                if (Math.Abs(passo) < bytes || (long)Math.Abs(passo) * (linhas - 1) + bytes > tamanho || (nv12 && passo < 0))
                {
                    return Mf.InvalidArg;
                }

                _saida.Escrever(nv12, linha, passo);
            }
            finally
            {
                Mf.Chamar(plana, 4);
            }

            // O alocador não preenche o tamanho usado.
            Mf.Certo(Mf.Chamar(memoria, 6, Mf.ObterInt(plana, 7)));
            Mf.Certo(Mf.Chamar(amostra, 36, Mf.MFGetSystemTime()));
            Mf.Certo(Mf.Chamar(amostra, 38, FormatoQuadro.Duracao));
            if (token != 0)
            {
                Mf.Certo(Mf.SetUnk(amostra, Mf.SampleToken, token));
            }

            Mf.Certo(Mf.EventoObjeto(Fila, 213, amostra));
            MemoriaComponente.Atual?.Contar();
            return Mf.Ok;
        }
        finally
        {
            Mf.Soltar(ref plana);
            Mf.Soltar(ref memoria);
            Mf.Soltar(ref amostra);
        }
    }

    public int GetMediaSource(nint f)
    {
        return f == 0 ? Mf.Pointer : Encerrado ? Mf.Shutdown : Seguro(() => Atributos.Entregar(_fonte, typeof(IMFMediaSource).GUID, f));
    }

    public int GetStreamDescriptor(nint d)
    {
        if (d == 0)
        {
            return Mf.Pointer;
        }

        *(nint*)d = 0;
        if (Encerrado)
        {
            return Mf.Shutdown;
        }

        Marshal.AddRef(_descritor);
        *(nint*)d = _descritor;
        return Mf.Ok;
    }

    public int RequestSample(nint token)
    {
        return Encerrado ? Mf.Shutdown : Seguro(() =>
        {
            lock (_trava)
            {
                if (_estado != Rodando)
                {
                    return Mf.InvalidRequest;
                }

                if (token != 0)
                {
                    Marshal.AddRef(token);
                }

                _pedidos.Enqueue(token);
                return Mf.Ok;
            }
        });
    }

    public int SetStreamState(int estado)
    {
        return Encerrado ? Mf.Shutdown : Seguro(() =>
        {
            lock (_trava)
            {
                if (estado == _estado)
                {
                    return Mf.Ok;
                }

                switch (estado)
                {
                    case Parado:
                        Parar(avisar: true);
                        return Mf.Ok;
                    case Rodando:
                        Iniciar(0);
                        return Mf.Ok;
                    case Pausado when _estado == Rodando:
                        _estado = Pausado;
                        return Mf.Ok;
                    default:
                        return Mf.InvalidTransition;
                }
            }
        });
    }

    public int GetStreamState(nint estado)
    {
        if (estado == 0)
        {
            return Mf.Pointer;
        }

        *(int*)estado = _estado;
        return Encerrado ? Mf.Shutdown : Mf.Ok;
    }
}
