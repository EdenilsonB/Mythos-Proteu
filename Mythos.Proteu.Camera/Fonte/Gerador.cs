using System.Runtime.InteropServices;
using Mythos.Proteu.Camera.Interop;

namespace Mythos.Proteu.Camera.Fonte;

/// <summary>Atributos e fila de eventos, comuns à fonte e ao fluxo.</summary>
[ClassInterface(ClassInterfaceType.None)]
public unsafe abstract class Gerador : Atributos, IMFMediaEventGenerator, IKsControl
{
    protected readonly nint Fila;
    private int _encerrado;

    protected Gerador()
    {
        Mf.Certo(Mf.MFCreateEventQueue(out Fila));
    }

    ~Gerador()
    {
        if (Fila != 0)
        {
            Marshal.Release(Fila);
        }
    }

    protected bool Encerrado => Volatile.Read(ref _encerrado) != 0;

    protected bool EncerrarFila()
    {
        if (Interlocked.Exchange(ref _encerrado, 1) != 0)
        {
            return false;
        }

        Mf.Chamar(Fila, 9);
        return true;
    }

    // Depois de encerrada, a própria fila responde MF_E_SHUTDOWN.
    public int GetEvent(int flags, nint ev) => Fim(((delegate* unmanaged<nint, int, nint, int>)Mf.M(Fila, 3))(Fila, flags, ev));
    public int BeginGetEvent(nint retorno, nint estado) => Fim(((delegate* unmanaged<nint, nint, nint, int>)Mf.M(Fila, 4))(Fila, retorno, estado));
    public int EndGetEvent(nint resultado, nint ev) => Fim(((delegate* unmanaged<nint, nint, nint, int>)Mf.M(Fila, 5))(Fila, resultado, ev));
    public int QueueEvent(int tipo, nint guid, int hr, nint valor) => Fim(Mf.Evento(Fila, tipo, valor, hr, guid));

    // Sem controles de câmera: é a resposta que o Windows espera.
    public int KsProperty(nint p, int tam, nint dados, int tamDados, nint devolvidos) => SemControle(devolvidos);
    public int KsMethod(nint p, int tam, nint dados, int tamDados, nint devolvidos) => SemControle(devolvidos);
    public int KsEvent(nint p, int tam, nint dados, int tamDados, nint devolvidos) => SemControle(devolvidos);

    private static int SemControle(nint devolvidos)
    {
        if (devolvidos != 0)
        {
            *(int*)devolvidos = 0;
        }

        return Mf.SetNotFound;
    }

    private int Fim(int hr)
    {
        GC.KeepAlive(this);
        return hr;
    }
}
