using System.Runtime.InteropServices;
using Mythos.Proteu.Camera.Interop;
using Mythos.Proteu.Camera.Quadros;

namespace Mythos.Proteu.Camera.Fonte;

/// <summary>A fonte de mídia: uma câmera com um fluxo.</summary>
[ClassInterface(ClassInterfaceType.None)]
public sealed unsafe class FonteCamera : Gerador, IMFMediaSource, IMFMediaSourceEx, IMFGetService, IMFSampleAllocatorControl
{
    private readonly Lock _trava = new();
    private readonly Fluxo _fluxo;
    private readonly nint _apresentacao;

    /// <param name="ativador">IMFAttributes com o que o Windows informou à câmera.</param>
    public FonteCamera(nint ativador)
    {
        Mf.Certo(Mf.CopyTo(ativador, A));
        _fluxo = new Fluxo(this);

        // Cria a memória já, para o programa poder achá-la antes do primeiro quadro.
        MemoriaComponente.Atual?.Anotar(0);

        nint perfil = 0, perfis = 0;
        try
        {
            Mf.Certo(Mf.MFCreateSensorProfile(in Mf.ProfileLegacy, 0, 0, out perfil));
            fixed (char* filtro = "((RES==;FRT<=30,1;SUT==))")
            {
                Mf.Certo(Mf.Chamar(perfil, 4, 0, (nint)filtro));
            }

            Mf.Certo(Mf.MFCreateSensorProfileCollection(out perfis));
            Mf.Certo(Mf.Chamar(perfis, 5, perfil));
            Mf.Certo(Mf.SetUnk(A, Mf.SensorProfiles, perfis));
        }
        finally
        {
            Mf.Soltar(ref perfil);
            Mf.Soltar(ref perfis);
        }

        nint descritor = _fluxo.Descritor;
        Mf.Certo(Mf.MFCreatePresentationDescriptor(1, &descritor, out _apresentacao));
        Mf.Certo(Mf.Chamar(_apresentacao, 35, 0));
    }

    ~FonteCamera()
    {
        if (_apresentacao != 0)
        {
            Marshal.Release(_apresentacao);
        }
    }

    internal bool Fechada => Encerrado;

    public int GetCharacteristics(nint c)
    {
        if (c == 0)
        {
            return Mf.Pointer;
        }

        // Ao vivo.
        *(int*)c = 1;
        return Encerrado ? Mf.Shutdown : Mf.Ok;
    }

    public int CreatePresentationDescriptor(nint d)
    {
        return d == 0 ? Mf.Pointer : Encerrado ? Mf.Shutdown : Seguro(() =>
        {
            *(nint*)d = 0;
            return Mf.Chamar(_apresentacao, 37, d);
        });
    }

    public int Start(nint d, nint formato, nint posicao)
    {
        if (d == 0 || posicao == 0)
        {
            return Mf.InvalidArg;
        }

        if (formato != 0 && *(Guid*)formato != default)
        {
            return Mf.InvalidArg;
        }

        return Encerrado ? Mf.Shutdown : Seguro(() =>
        {
            lock (_trava)
            {
                if (Mf.ObterInt(d, 33) != 1)
                {
                    return Mf.InvalidArg;
                }

                nint descritor = 0, trata = 0, tipo = 0, objeto = 0;
                int escolhido = 0;
                try
                {
                    Mf.Certo(((delegate* unmanaged<nint, int, int*, nint*, int>)Mf.M(d, 34))(d, 0, &escolhido, &descritor));
                    if (escolhido != 0)
                    {
                        trata = Mf.Obter(descritor, 34);
                        tipo = Mf.Obter(trata, 7);
                        bool novo = _fluxo.Estado == Fluxo.Parado;
                        Mf.Certo(Entregar(_fluxo, typeof(IMFMediaStream).GUID, (nint)(&objeto)));

                        // 205: fluxo novo; 206: o mesmo, talvez em outro formato.
                        Mf.Certo(Mf.EventoObjeto(Fila, novo ? 205 : 206, objeto));
                        _fluxo.Iniciar(tipo);
                    }
                    else
                    {
                        _fluxo.Parar(avisar: true);
                    }

                    return Mf.Evento(Fila, 201, posicao);
                }
                finally
                {
                    Mf.Soltar(ref objeto);
                    Mf.Soltar(ref tipo);
                    Mf.Soltar(ref trata);
                    Mf.Soltar(ref descritor);
                }
            }
        });
    }

    public int Stop()
    {
        return Encerrado ? Mf.Shutdown : Seguro(() =>
        {
            lock (_trava)
            {
                _fluxo.Parar(avisar: true);
                return Mf.Evento(Fila, 207);
            }
        });
    }

    // Câmera ao vivo não pausa.
    public int Pause() => Encerrado ? Mf.Shutdown : Mf.InvalidTransition;

    public int Shutdown()
    {
        return Seguro(() =>
        {
            if (!EncerrarFila())
            {
                return Mf.Shutdown;
            }

            _fluxo.Encerrar();
            return Mf.Ok;
        });
    }

    public int GetSourceAttributes(nint a) => EntregarAtributos(A, a);

    public int GetStreamAttributes(int id, nint a) => id != 0 ? Mf.InvalidStream : EntregarAtributos(_fluxo.AtributosNativos, a);

    // Tudo é feito na CPU: aceita e não usa a placa de vídeo.
    public int SetD3DManager(nint g) => Encerrado ? Mf.Shutdown : Mf.Ok;

    public int GetService(nint servico, nint iid, nint p)
    {
        if (p != 0)
        {
            *(nint*)p = 0;
        }

        return Mf.NoInterface;
    }

    public int SetDefaultAllocator(int fluxo, nint alocador)
    {
        return fluxo != 0 ? Mf.InvalidStream : Encerrado ? Mf.Shutdown : Seguro(() => _fluxo.UsarAlocador(alocador));
    }

    public int GetAllocatorUsage(int fluxo, nint entrada, nint uso)
    {
        if (entrada == 0 || uso == 0)
        {
            return Mf.Pointer;
        }

        // Usa o alocador oferecido.
        *(int*)entrada = fluxo;
        *(int*)uso = 0;
        return fluxo != 0 ? Mf.InvalidStream : Encerrado ? Mf.Shutdown : Mf.Ok;
    }

    private int EntregarAtributos(nint nativo, nint saida)
    {
        if (saida == 0)
        {
            return Mf.Pointer;
        }

        *(nint*)saida = 0;
        if (Encerrado)
        {
            return Mf.Shutdown;
        }

        Marshal.AddRef(nativo);
        *(nint*)saida = nativo;
        GC.KeepAlive(this);
        return Mf.Ok;
    }
}
