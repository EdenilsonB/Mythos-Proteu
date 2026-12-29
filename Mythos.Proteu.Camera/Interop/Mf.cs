using System.Runtime.InteropServices;
using Mythos.Proteu.Camera.Quadros;

namespace Mythos.Proteu.Camera.Interop;

/// <summary>Chamadas diretas às tabelas de métodos do Media Foundation: cada objeto é solto na hora certa, sem esperar o GC.</summary>
public static unsafe class Mf
{
    public const int Ok = 0;
    public const int NoInterface = unchecked((int)0x80004002);
    public const int Pointer = unchecked((int)0x80004003);
    public const int Fail = unchecked((int)0x80004005);
    public const int InvalidArg = unchecked((int)0x80070057);
    public const int SetNotFound = unchecked((int)0x80070492);
    public const int Shutdown = unchecked((int)0xC00D3E85);
    public const int InvalidRequest = unchecked((int)0xC00D36B2);
    public const int InvalidTransition = unchecked((int)0xC00D3E82);
    public const int InvalidStream = unchecked((int)0xC00D36B3);
    public const int AllocatorEmpty = unchecked((int)0xC00D4A3E);

    public static readonly Guid MtMajor = new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
    public static readonly Guid MtSubtype = new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
    public static readonly Guid MtFrameSize = new("1652c33d-d6b2-4012-b834-72030849a37d");
    public static readonly Guid MtFrameRate = new("c459a2e8-3d2c-4e44-b132-fee5156c7bb0");
    public static readonly Guid MtAspect = new("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6");
    public static readonly Guid MtStride = new("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
    public static readonly Guid MtInterlace = new("e2724bb8-e676-4806-b4b2-a8d6efb44ccd");
    public static readonly Guid MtIndependent = new("c9173739-5e56-461c-b713-46fb995cb95f");
    public static readonly Guid MtFixedSize = new("b8ebefaf-b718-4e04-b0a9-116775e3321b");
    public static readonly Guid MtSampleSize = new("dad3ab78-1990-408b-bce2-eba673dacc10");
    public static readonly Guid MtBitrate = new("20332624-fb0d-4d9e-bd0d-cbf6786c102e");
    public static readonly Guid MtYuvMatrix = new("3e23d450-2c75-4d25-a00e-b91670d12327");
    public static readonly Guid MtRange = new("c21b8ee5-b956-4071-8daf-325edf5cab11");
    public static readonly Guid Video = new("73646976-0000-0010-8000-00aa00389b71");
    public static readonly Guid Nv12 = new("3231564e-0000-0010-8000-00aa00389b71");
    public static readonly Guid Rgb32 = new("00000016-0000-0010-8000-00aa00389b71");
    public static readonly Guid StreamCategory = new("2939e7b8-a62e-4579-b674-d4073dfabbba");
    public static readonly Guid StreamId = new("11bd5120-d124-446b-88e6-17060257fff9");
    public static readonly Guid StreamShared = new("1cb378e9-b279-41d4-af97-34a243e68320");
    public static readonly Guid StreamSourceTypes = new("17145fd1-1b2b-423c-8001-2b6833ed3588");
    public static readonly Guid PinCapture = new("fb6c4281-0353-11d1-905f-0000c0cc16ba");
    public static readonly Guid SampleToken = new("8294da66-f328-4805-b551-00deb4c57a61");
    public static readonly Guid TransformClsid = new("6821c42b-65a4-4e82-99bc-9a88205ecd0c");
    public static readonly Guid AssociatedSources = new("f0273718-4a4d-4ac5-a15d-305eb5e90667");
    public static readonly Guid SensorProfiles = new("36ebdc44-b12c-441b-89f4-08b2f41a9cfc");
    public static readonly Guid ProfileLegacy = new("b4894d81-62b7-4eec-8740-80658c4a9d3e");
    public static readonly Guid IidAttributes = new("2cd2d921-c447-44a7-a13c-4adabfc247e3");
    public static readonly Guid IidAllocator = new("86cbc910-e533-4751-8e3b-f19b5b806a03");
    public static readonly Guid Iid2DBuffer2 = new("33ae5ea6-4316-436f-8ddd-d73d22f829ec");

    [DllImport("mfplat", ExactSpelling = true)] public static extern int MFStartup(int versao, int flags);
    [DllImport("mfplat", ExactSpelling = true)] public static extern int MFShutdown();
    [DllImport("mfplat", ExactSpelling = true)] public static extern int MFCreateAttributes(out nint a, int tamanho);
    [DllImport("mfplat", ExactSpelling = true)] public static extern int MFCreateEventQueue(out nint q);
    [DllImport("mfplat", ExactSpelling = true)] public static extern int MFCreateMediaType(out nint t);
    [DllImport("mfplat", ExactSpelling = true)] public static extern int MFCreateStreamDescriptor(int id, int n, nint* tipos, out nint d);
    [DllImport("mfplat", ExactSpelling = true)] public static extern int MFCreatePresentationDescriptor(int n, nint* fluxos, out nint d);
    [DllImport("mfplat", ExactSpelling = true)] public static extern int MFCreateVideoSampleAllocatorEx(in Guid iid, out nint a);
    [DllImport("mfplat", ExactSpelling = true)] public static extern long MFGetSystemTime();
    [DllImport("mfsensorgroup", ExactSpelling = true)] public static extern int MFCreateSensorProfile(in Guid tipo, int indice, nint restricoes, out nint p);
    [DllImport("mfsensorgroup", ExactSpelling = true)] public static extern int MFCreateSensorProfileCollection(out nint c);

    public static void Certo(int hr)
    {
        if (hr < 0)
        {
            throw new COMException(null, hr);
        }
    }

    public static nint M(nint p, int i) => (*(nint**)p)[i];

    public static void Soltar(ref nint p)
    {
        nint q = Interlocked.Exchange(ref p, 0);
        if (q != 0)
        {
            Marshal.Release(q);
        }
    }

    // IMFAttributes
    public static int SetU32(nint a, Guid k, uint v) => ((delegate* unmanaged<nint, Guid*, uint, int>)M(a, 21))(a, &k, v);
    public static int SetU64(nint a, Guid k, ulong v) => ((delegate* unmanaged<nint, Guid*, ulong, int>)M(a, 22))(a, &k, v);
    public static int SetGuid(nint a, Guid k, Guid v) => ((delegate* unmanaged<nint, Guid*, Guid*, int>)M(a, 24))(a, &k, &v);
    public static int SetUnk(nint a, Guid k, nint v) => ((delegate* unmanaged<nint, Guid*, nint, int>)M(a, 27))(a, &k, v);
    public static int CopyTo(nint a, nint destino) => ((delegate* unmanaged<nint, nint, int>)M(a, 32))(a, destino);

    public static uint GetU32(nint a, Guid k)
    {
        uint v = 0;
        Certo(((delegate* unmanaged<nint, Guid*, uint*, int>)M(a, 7))(a, &k, &v));
        return v;
    }

    public static ulong GetU64(nint a, Guid k)
    {
        ulong v = 0;
        Certo(((delegate* unmanaged<nint, Guid*, ulong*, int>)M(a, 8))(a, &k, &v));
        return v;
    }

    public static Guid GetGuid(nint a, Guid k)
    {
        Guid v = default;
        Certo(((delegate* unmanaged<nint, Guid*, Guid*, int>)M(a, 10))(a, &k, &v));
        return v;
    }

    // Formas genéricas, para os demais métodos.
    public static int Chamar(nint p, int i) => ((delegate* unmanaged<nint, int>)M(p, i))(p);
    public static int Chamar(nint p, int i, nint a) => ((delegate* unmanaged<nint, nint, int>)M(p, i))(p, a);
    public static int Chamar(nint p, int i, int a) => ((delegate* unmanaged<nint, int, int>)M(p, i))(p, a);
    public static int Chamar(nint p, int i, long a) => ((delegate* unmanaged<nint, long, int>)M(p, i))(p, a);
    public static int Chamar(nint p, int i, int a, nint b) => ((delegate* unmanaged<nint, int, nint, int>)M(p, i))(p, a, b);

    public static nint Obter(nint p, int i)
    {
        nint r = 0;
        Certo(((delegate* unmanaged<nint, nint*, int>)M(p, i))(p, &r));
        return r;
    }

    public static int ObterInt(nint p, int i)
    {
        int r = 0;
        Certo(((delegate* unmanaged<nint, int*, int>)M(p, i))(p, &r));
        return r;
    }

    /// <summary>IMFMediaEventQueue.QueueEventParamVar: <paramref name="valor"/> é um PROPVARIANT ou 0.</summary>
    public static int Evento(nint fila, int tipo, nint valor = 0, int hr = 0, nint guid = 0)
    {
        Guid vazio = default;
        return ((delegate* unmanaged<nint, int, nint, int, nint, int>)M(fila, 7))(fila, tipo, guid == 0 ? (nint)(&vazio) : guid, hr, valor);
    }

    /// <summary>IMFMediaEventQueue.QueueEventParamUnk.</summary>
    public static int EventoObjeto(nint fila, int tipo, nint objeto)
    {
        Guid vazio = default;
        return ((delegate* unmanaged<nint, int, Guid*, int, nint, int>)M(fila, 8))(fila, tipo, &vazio, 0, objeto);
    }

    public static nint CriarTipo(Guid formato)
    {
        Certo(MFCreateMediaType(out nint t));
        bool nv12 = formato == Nv12;
        int bytes = nv12 ? FormatoQuadro.Largura * FormatoQuadro.Altura * 3 / 2 : FormatoQuadro.Largura * FormatoQuadro.Altura * 4;
        Certo(SetGuid(t, MtMajor, Video));
        Certo(SetGuid(t, MtSubtype, formato));
        Certo(SetU64(t, MtFrameSize, ((ulong)FormatoQuadro.Largura << 32) | FormatoQuadro.Altura));
        Certo(SetU64(t, MtFrameRate, ((ulong)FormatoQuadro.QuadrosPorSegundo << 32) | 1));
        Certo(SetU64(t, MtAspect, (1UL << 32) | 1));
        Certo(SetU32(t, MtStride, (uint)(nv12 ? FormatoQuadro.Largura : FormatoQuadro.Largura * 4)));
        Certo(SetU32(t, MtInterlace, 2));
        Certo(SetU32(t, MtIndependent, 1));
        Certo(SetU32(t, MtFixedSize, 1));
        Certo(SetU32(t, MtSampleSize, (uint)bytes));
        Certo(SetU32(t, MtBitrate, (uint)(bytes * 8L * FormatoQuadro.QuadrosPorSegundo)));
        if (nv12)
        {
            // BT.709 com faixa de 16 a 235, como a conversão em Desenho.
            Certo(SetU32(t, MtYuvMatrix, 1));
            Certo(SetU32(t, MtRange, 2));
        }

        return t;
    }
}
