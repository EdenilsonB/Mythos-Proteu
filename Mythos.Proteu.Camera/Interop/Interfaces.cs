using System.Runtime.InteropServices;

namespace Mythos.Proteu.Camera.Interop;

// Todo ponteiro é nint: nada é convertido pelo runtime. Cada interface repete os métodos da mãe, como o COM do .NET exige.

[ComImport, Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IMFAttributes
{
    [PreserveSig] int GetItem(nint k, nint v);
    [PreserveSig] int GetItemType(nint k, nint t);
    [PreserveSig] int CompareItem(nint k, nint v, nint r);
    [PreserveSig] int Compare(nint outro, int tipo, nint r);
    [PreserveSig] int GetUINT32(nint k, nint v);
    [PreserveSig] int GetUINT64(nint k, nint v);
    [PreserveSig] int GetDouble(nint k, nint v);
    [PreserveSig] int GetGUID(nint k, nint v);
    [PreserveSig] int GetStringLength(nint k, nint n);
    [PreserveSig] int GetString(nint k, nint s, int tam, nint n);
    [PreserveSig] int GetAllocatedString(nint k, nint s, nint n);
    [PreserveSig] int GetBlobSize(nint k, nint n);
    [PreserveSig] int GetBlob(nint k, nint b, int tam, nint n);
    [PreserveSig] int GetAllocatedBlob(nint k, nint b, nint n);
    [PreserveSig] int GetUnknown(nint k, nint iid, nint p);
    [PreserveSig] int SetItem(nint k, nint v);
    [PreserveSig] int DeleteItem(nint k);
    [PreserveSig] int DeleteAllItems();
    [PreserveSig] int SetUINT32(nint k, int v);
    [PreserveSig] int SetUINT64(nint k, long v);
    [PreserveSig] int SetDouble(nint k, double v);
    [PreserveSig] int SetGUID(nint k, nint v);
    [PreserveSig] int SetString(nint k, nint s);
    [PreserveSig] int SetBlob(nint k, nint b, int tam);
    [PreserveSig] int SetUnknown(nint k, nint p);
    [PreserveSig] int LockStore();
    [PreserveSig] int UnlockStore();
    [PreserveSig] int GetCount(nint n);
    [PreserveSig] int GetItemByIndex(int i, nint k, nint v);
    [PreserveSig] int CopyAllItems(nint destino);
}

[ComImport, Guid("7fee9e9a-4a89-47a6-899c-b6a53a70fb67"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IMFActivate
{
    [PreserveSig] int GetItem(nint k, nint v);
    [PreserveSig] int GetItemType(nint k, nint t);
    [PreserveSig] int CompareItem(nint k, nint v, nint r);
    [PreserveSig] int Compare(nint outro, int tipo, nint r);
    [PreserveSig] int GetUINT32(nint k, nint v);
    [PreserveSig] int GetUINT64(nint k, nint v);
    [PreserveSig] int GetDouble(nint k, nint v);
    [PreserveSig] int GetGUID(nint k, nint v);
    [PreserveSig] int GetStringLength(nint k, nint n);
    [PreserveSig] int GetString(nint k, nint s, int tam, nint n);
    [PreserveSig] int GetAllocatedString(nint k, nint s, nint n);
    [PreserveSig] int GetBlobSize(nint k, nint n);
    [PreserveSig] int GetBlob(nint k, nint b, int tam, nint n);
    [PreserveSig] int GetAllocatedBlob(nint k, nint b, nint n);
    [PreserveSig] int GetUnknown(nint k, nint iid, nint p);
    [PreserveSig] int SetItem(nint k, nint v);
    [PreserveSig] int DeleteItem(nint k);
    [PreserveSig] int DeleteAllItems();
    [PreserveSig] int SetUINT32(nint k, int v);
    [PreserveSig] int SetUINT64(nint k, long v);
    [PreserveSig] int SetDouble(nint k, double v);
    [PreserveSig] int SetGUID(nint k, nint v);
    [PreserveSig] int SetString(nint k, nint s);
    [PreserveSig] int SetBlob(nint k, nint b, int tam);
    [PreserveSig] int SetUnknown(nint k, nint p);
    [PreserveSig] int LockStore();
    [PreserveSig] int UnlockStore();
    [PreserveSig] int GetCount(nint n);
    [PreserveSig] int GetItemByIndex(int i, nint k, nint v);
    [PreserveSig] int CopyAllItems(nint destino);
    [PreserveSig] int ActivateObject(nint iid, nint p);
    [PreserveSig] int ShutdownObject();
    [PreserveSig] int DetachObject();
}

[ComImport, Guid("2cd0bd52-bcd5-4b89-b62c-eadc0c031e7d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IMFMediaEventGenerator
{
    [PreserveSig] int GetEvent(int flags, nint ev);
    [PreserveSig] int BeginGetEvent(nint retorno, nint estado);
    [PreserveSig] int EndGetEvent(nint resultado, nint ev);
    [PreserveSig] int QueueEvent(int tipo, nint guid, int hr, nint valor);
}

[ComImport, Guid("279a808d-aec7-40c8-9c6b-a6b492c78a66"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IMFMediaSource
{
    [PreserveSig] int GetEvent(int flags, nint ev);
    [PreserveSig] int BeginGetEvent(nint retorno, nint estado);
    [PreserveSig] int EndGetEvent(nint resultado, nint ev);
    [PreserveSig] int QueueEvent(int tipo, nint guid, int hr, nint valor);
    [PreserveSig] int GetCharacteristics(nint c);
    [PreserveSig] int CreatePresentationDescriptor(nint d);
    [PreserveSig] int Start(nint d, nint formato, nint posicao);
    [PreserveSig] int Stop();
    [PreserveSig] int Pause();
    [PreserveSig] int Shutdown();
}

[ComImport, Guid("3c9b2eb9-86d5-4514-a394-f56664f9f0d8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IMFMediaSourceEx
{
    [PreserveSig] int GetEvent(int flags, nint ev);
    [PreserveSig] int BeginGetEvent(nint retorno, nint estado);
    [PreserveSig] int EndGetEvent(nint resultado, nint ev);
    [PreserveSig] int QueueEvent(int tipo, nint guid, int hr, nint valor);
    [PreserveSig] int GetCharacteristics(nint c);
    [PreserveSig] int CreatePresentationDescriptor(nint d);
    [PreserveSig] int Start(nint d, nint formato, nint posicao);
    [PreserveSig] int Stop();
    [PreserveSig] int Pause();
    [PreserveSig] int Shutdown();
    [PreserveSig] int GetSourceAttributes(nint a);
    [PreserveSig] int GetStreamAttributes(int id, nint a);
    [PreserveSig] int SetD3DManager(nint g);
}

[ComImport, Guid("d182108f-4ec6-443f-aa42-a71106ec825f"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IMFMediaStream
{
    [PreserveSig] int GetEvent(int flags, nint ev);
    [PreserveSig] int BeginGetEvent(nint retorno, nint estado);
    [PreserveSig] int EndGetEvent(nint resultado, nint ev);
    [PreserveSig] int QueueEvent(int tipo, nint guid, int hr, nint valor);
    [PreserveSig] int GetMediaSource(nint f);
    [PreserveSig] int GetStreamDescriptor(nint d);
    [PreserveSig] int RequestSample(nint token);
}

[ComImport, Guid("c5bc37d6-75c7-46a1-a132-81b5f723c20f"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IMFMediaStream2
{
    [PreserveSig] int GetEvent(int flags, nint ev);
    [PreserveSig] int BeginGetEvent(nint retorno, nint estado);
    [PreserveSig] int EndGetEvent(nint resultado, nint ev);
    [PreserveSig] int QueueEvent(int tipo, nint guid, int hr, nint valor);
    [PreserveSig] int GetMediaSource(nint f);
    [PreserveSig] int GetStreamDescriptor(nint d);
    [PreserveSig] int RequestSample(nint token);
    [PreserveSig] int SetStreamState(int estado);
    [PreserveSig] int GetStreamState(nint estado);
}

[ComImport, Guid("28f54685-06fd-11d2-b27a-00a0c9223196"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IKsControl
{
    [PreserveSig] int KsProperty(nint p, int tam, nint dados, int tamDados, nint devolvidos);
    [PreserveSig] int KsMethod(nint p, int tam, nint dados, int tamDados, nint devolvidos);
    [PreserveSig] int KsEvent(nint p, int tam, nint dados, int tamDados, nint devolvidos);
}

[ComImport, Guid("fa993888-4383-415a-a930-dd472a8cf6f7"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IMFGetService
{
    [PreserveSig] int GetService(nint servico, nint iid, nint p);
}

[ComImport, Guid("da62b958-3a38-4a97-bd27-149c640c0771"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IMFSampleAllocatorControl
{
    [PreserveSig] int SetDefaultAllocator(int fluxo, nint alocador);
    [PreserveSig] int GetAllocatorUsage(int fluxo, nint entrada, nint uso);
}
