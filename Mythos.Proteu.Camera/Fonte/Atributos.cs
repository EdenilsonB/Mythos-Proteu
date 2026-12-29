using System.Runtime.InteropServices;
using Mythos.Proteu.Camera.Interop;
using Mythos.Proteu.Camera.Quadros;

namespace Mythos.Proteu.Camera.Fonte;

/// <summary>Repassa os atributos para um objeto do próprio Media Foundation.</summary>
[ClassInterface(ClassInterfaceType.None)]
public unsafe abstract class Atributos : IMFAttributes
{
    protected readonly nint A;

    protected Atributos()
    {
        Mf.Certo(Mf.MFCreateAttributes(out A, 8));
    }

    ~Atributos()
    {
        if (A != 0)
        {
            Marshal.Release(A);
        }
    }

    private int R(int i, nint a) => Fim(Mf.Chamar(A, i, a));
    private int R(int i, nint a, nint b) => Fim(((delegate* unmanaged<nint, nint, nint, int>)Mf.M(A, i))(A, a, b));
    private int R(int i, nint a, nint b, nint c) => Fim(((delegate* unmanaged<nint, nint, nint, nint, int>)Mf.M(A, i))(A, a, b, c));

    // O coletor não pode soltar o objeto nativo no meio de uma chamada.
    private int Fim(int hr)
    {
        GC.KeepAlive(this);
        return hr;
    }

    public int GetItem(nint k, nint v) => R(3, k, v);
    public int GetItemType(nint k, nint t) => R(4, k, t);
    public int CompareItem(nint k, nint v, nint r) => R(5, k, v, r);
    public int Compare(nint outro, int tipo, nint r) => R(6, outro, tipo, r);
    public int GetUINT32(nint k, nint v) => R(7, k, v);
    public int GetUINT64(nint k, nint v) => R(8, k, v);
    public int GetDouble(nint k, nint v) => R(9, k, v);
    public int GetGUID(nint k, nint v) => R(10, k, v);
    public int GetStringLength(nint k, nint n) => R(11, k, n);
    public int GetString(nint k, nint s, int tam, nint n) => Fim(((delegate* unmanaged<nint, nint, nint, int, nint, int>)Mf.M(A, 12))(A, k, s, tam, n));
    public int GetAllocatedString(nint k, nint s, nint n) => R(13, k, s, n);
    public int GetBlobSize(nint k, nint n) => R(14, k, n);
    public int GetBlob(nint k, nint b, int tam, nint n) => Fim(((delegate* unmanaged<nint, nint, nint, int, nint, int>)Mf.M(A, 15))(A, k, b, tam, n));
    public int GetAllocatedBlob(nint k, nint b, nint n) => R(16, k, b, n);
    public int GetUnknown(nint k, nint iid, nint p) => R(17, k, iid, p);
    public int SetItem(nint k, nint v) => R(18, k, v);
    public int DeleteItem(nint k) => R(19, k);
    public int DeleteAllItems() => Fim(Mf.Chamar(A, 20));
    public int SetUINT32(nint k, int v) => R(21, k, v);
    public int SetUINT64(nint k, long v) => R(22, k, (nint)v);
    public int SetDouble(nint k, double v) => Fim(((delegate* unmanaged<nint, nint, double, int>)Mf.M(A, 23))(A, k, v));
    public int SetGUID(nint k, nint v) => R(24, k, v);
    public int SetString(nint k, nint s) => R(25, k, s);
    public int SetBlob(nint k, nint b, int tam) => R(26, k, b, tam);
    public int SetUnknown(nint k, nint p) => R(27, k, p);
    public int LockStore() => Fim(Mf.Chamar(A, 28));
    public int UnlockStore() => Fim(Mf.Chamar(A, 29));
    public int GetCount(nint n) => R(30, n);
    public int GetItemByIndex(int i, nint k, nint v) => Fim(((delegate* unmanaged<nint, int, nint, nint, int>)Mf.M(A, 31))(A, i, k, v));
    public int CopyAllItems(nint destino) => R(32, destino);

    /// <summary>Nenhuma exceção sai para o Frame Server.</summary>
    protected static int Seguro(Func<int> acao)
    {
        try
        {
            return acao();
        }
        catch (Exception e)
        {
            MemoriaComponente.Atual?.Anotar(e.HResult);
            return e.HResult < 0 ? e.HResult : Mf.Fail;
        }
    }

    /// <summary>Entrega em *saida uma referência nova deste objeto na interface pedida.</summary>
    protected static int Entregar(object objeto, Guid iid, nint saida)
    {
        nint u = Marshal.GetIUnknownForObject(objeto);
        int hr = Marshal.QueryInterface(u, in iid, out nint p);
        Marshal.Release(u);
        *(nint*)saida = p;
        return hr;
    }
}
