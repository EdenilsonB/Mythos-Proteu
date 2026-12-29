using System.Runtime.InteropServices;
using Mythos.Proteu.Camera.Interop;

namespace Mythos.Proteu.Camera.Fonte;

/// <summary>A classe registrada: o Windows a cria e pede a câmera por ela. O CLSID é definitivo.</summary>
[ComVisible(true), Guid(Clsid), ClassInterface(ClassInterfaceType.None)]
public sealed unsafe class Ativador : Atributos, IMFActivate
{
    public const string Clsid = "1729E29E-D450-4A3B-BBB1-76564DFA155E";

    private readonly Lock _trava = new();
    private FonteCamera? _fonte;

    public Ativador()
    {
        Mf.Certo(Mf.SetU32(A, Mf.AssociatedSources, 1));
        Mf.Certo(Mf.SetGuid(A, Mf.TransformClsid, new Guid(Clsid)));
    }

    public int ActivateObject(nint iid, nint p)
    {
        if (iid == 0 || p == 0)
        {
            return Mf.Pointer;
        }

        *(nint*)p = 0;
        return Seguro(() =>
        {
            lock (_trava)
            {
                if (_fonte is null or { Fechada: true })
                {
                    _fonte = new FonteCamera(A);
                }

                return Entregar(_fonte, *(Guid*)iid, p);
            }
        });
    }

    public int ShutdownObject()
    {
        return Seguro(() =>
        {
            Largar()?.Shutdown();
            return Mf.Ok;
        });
    }

    public int DetachObject()
    {
        return Seguro(() =>
        {
            Largar();
            return Mf.Ok;
        });
    }

    private FonteCamera? Largar()
    {
        lock (_trava)
        {
            FonteCamera? fonte = _fonte;
            _fonte = null;
            return fonte;
        }
    }
}
