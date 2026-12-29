using System.Runtime.InteropServices;

namespace Mythos.Proteu.App.Interop;

/// <summary>
/// O mínimo do WASAPI para listar os microfones e ler o som em modo compartilhado.
/// </summary>
internal static class Wasapi
{
    public const int Captura = 1;
    public const int PapelPadrao = 0;
    public const int Ativo = 1;
    public const int QualquerServidor = 0x17;
    public const int BlocoMudo = 2;

    public const int AcessoNegado = unchecked((int)0x80070005);
    public const int NaoEncontrado = unchecked((int)0x80070490);
    public const int Desconectado = unchecked((int)0x88890004);
    public const int EmUsoExclusivo = unchecked((int)0x8889000A);

    // PKEY_Device_FriendlyName.
    public static readonly ChaveAudio NomeAmigavel = new() { Conjunto = new("a45c254e-df1c-4efd-8020-67d146a850e0"), Numero = 14 };

    // KSDATAFORMAT_SUBTYPE_IEEE_FLOAT.
    public static readonly Guid SubtipoDecimal = new("00000003-0000-0010-8000-00aa00389b71");

    [DllImport("ole32", ExactSpelling = true)]
    public static extern int PropVariantClear(ref ValorAudio valor);
}

[ComImport, Guid("bcde0395-e52f-467c-8e3d-c4579291692e")]
internal class DispositivosAudio;

[ComImport, Guid("a95664d2-9614-4f35-a746-de8db63617e6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDeviceEnumerator
{
    [PreserveSig]
    int EnumAudioEndpoints(int sentido, int estados, out IMMDeviceCollection dispositivos);

    [PreserveSig]
    int GetDefaultAudioEndpoint(int sentido, int papel, out IMMDevice dispositivo);

    [PreserveSig]
    int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice dispositivo);
}

[ComImport, Guid("0bd7a1be-7a1a-44db-8397-cc5392387b5e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDeviceCollection
{
    [PreserveSig]
    int GetCount(out int total);

    [PreserveSig]
    int Item(int indice, out IMMDevice dispositivo);
}

[ComImport, Guid("d666063f-1587-4e43-81f1-b948e807363f"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDevice
{
    [PreserveSig]
    int Activate(in Guid tipo, int servidor, nint parametros, [MarshalAs(UnmanagedType.IUnknown)] out object objeto);

    [PreserveSig]
    int OpenPropertyStore(int acesso, out IPropertyStore propriedades);

    [PreserveSig]
    int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);

    [PreserveSig]
    int GetState(out int estado);
}

[ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IPropertyStore
{
    [PreserveSig]
    int GetCount(out int total);

    [PreserveSig]
    int GetAt(int indice, out ChaveAudio chave);

    [PreserveSig]
    int GetValue(in ChaveAudio chave, out ValorAudio valor);
}

[ComImport, Guid("1cb9ad4c-dbfa-4c32-b178-c2f568a703b2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioClient
{
    [PreserveSig]
    int Initialize(int modo, int opcoes, long duracao, long periodo, nint formato, nint sessao);

    [PreserveSig]
    int GetBufferSize(out int quadros);

    [PreserveSig]
    int GetStreamLatency(out long atraso);

    [PreserveSig]
    int GetCurrentPadding(out int quadros);

    [PreserveSig]
    int IsFormatSupported(int modo, nint formato, out nint parecido);

    [PreserveSig]
    int GetMixFormat(out nint formato);

    [PreserveSig]
    int GetDevicePeriod(out long padrao, out long minimo);

    [PreserveSig]
    int Start();

    [PreserveSig]
    int Stop();

    [PreserveSig]
    int Reset();

    [PreserveSig]
    int SetEventHandle(nint evento);

    [PreserveSig]
    int GetService(in Guid tipo, [MarshalAs(UnmanagedType.IUnknown)] out object servico);
}

[ComImport, Guid("c8adbd64-e71e-48a0-a4de-185c395cd317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioCaptureClient
{
    [PreserveSig]
    int GetBuffer(out nint dados, out int quadros, out int sinais, out long posicao, out long tempo);

    [PreserveSig]
    int ReleaseBuffer(int quadros);

    [PreserveSig]
    int GetNextPacketSize(out int quadros);
}

[StructLayout(LayoutKind.Sequential)]
internal struct ChaveAudio
{
    public Guid Conjunto;
    public int Numero;
}

// PROPVARIANT: só interessa o texto (VT_LPWSTR).
[StructLayout(LayoutKind.Sequential)]
internal struct ValorAudio
{
    public const ushort Texto = 31;

    public ushort Tipo;
    public ushort Reservado1;
    public ushort Reservado2;
    public ushort Reservado3;
    public nint Valor;
    public nint Resto;
}

// WAVEFORMATEXTENSIBLE; os três últimos só existem quando a etiqueta é a dele.
[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal struct FormatoAudio
{
    public const ushort Decimal = 3;
    public const ushort Estendido = 0xFFFE;

    public ushort Etiqueta;
    public ushort Canais;
    public int Amostras;
    public int BytesPorSegundo;
    public ushort BytesPorQuadro;
    public ushort Bits;
    public ushort Extra;
    public ushort BitsValidos;
    public int PosicaoCanais;
    public Guid Subtipo;
}
