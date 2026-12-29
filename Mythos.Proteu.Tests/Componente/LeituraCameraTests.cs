using System.IO;
using System.Runtime.InteropServices;
using Mythos.Proteu.App.Services.Componente;
using Mythos.Proteu.Camera.Fonte;
using Mythos.Proteu.Camera.Interop;
using Mythos.Proteu.Camera.Quadros;
using Mythos.Proteu.Tests.Apoio;
using static Mythos.Proteu.Tests.Apoio.QuadrosTeste;

namespace Mythos.Proteu.Tests.Componente;

/// <summary>
/// Usa o componente como o Windows usa, pelo comhost dos arquivos que o programa instala, mas sem registro e neste processo.
/// </summary>
public sealed unsafe class LeituraCameraTests : IDisposable
{
    private const int PrimeiroVideo = unchecked((int)0xFFFFFFFC);

    private static readonly nint Fabrica = CriarFabrica();

    private readonly nint _ativador;
    private readonly nint _fonte;
    private readonly MemoriaQuadros _memoria;

    public LeituraCameraTests()
    {
        Guid iid = new("7fee9e9a-4a89-47a6-899c-b6a53a70fb67"), iidFonte = new("3c9b2eb9-86d5-4514-a394-f56664f9f0d8");
        nint ativador = 0, fonte = 0;
        Mf.Certo(((delegate* unmanaged<nint, nint, Guid*, nint*, int>)Mf.M(Fabrica, 3))(Fabrica, 0, &iid, &ativador));
        Mf.Certo(((delegate* unmanaged<nint, Guid*, nint*, int>)Mf.M(ativador, 33))(ativador, &iidFonte, &fonte));
        (_ativador, _fonte) = (ativador, fonte);
        _memoria = MemoriaQuadros.Abrir(MemoriaQuadros.EspacoLocal + MemoriaQuadros.NomePadrao)!;
        _memoria.Despedir();
    }

    public void Dispose()
    {
        _memoria.Despedir();
        _memoria.Dispose();
        Mf.Chamar(_ativador, 34);
        Marshal.Release(_fonte);
        Marshal.Release(_ativador);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Entrega_os_quadros_do_programa_no_ritmo_e_na_orientacao_certos(bool nv12)
    {
        _memoria.Publicar(Cantos());
        _memoria.Pulsar();
        long entregues = _memoria.Entregues;
        int passo = nv12 ? FormatoQuadro.Largura : FormatoQuadro.Largura * 4;
        List<long> tempos = [];

        Ler(nv12, 45, (_, tempo, dados, tamanho) =>
        {
            _memoria.Pulsar();
            tempos.Add(tempo);
            Assert.Equal(nv12 ? Conversao.BytesNv12 : FormatoQuadro.Bytes, tamanho);
            Assert.Equal([Vermelho, Verde, Azul, Branco], LerCantos((byte*)dados, passo, nv12));
        });

        double media = (tempos[^1] - tempos[4]) / 10_000.0 / (tempos.Count - 5);
        Assert.InRange(media, 30, 37);
        Assert.All(tempos.Zip(tempos.Skip(1)), par => Assert.True(par.Second > par.First));
        Assert.InRange(_memoria.Entregues - entregues, 45, 60);
        Assert.Equal(0, _memoria.UltimoErro);
    }

    [Fact]
    public void Sem_o_programa_entrega_o_neutro()
    {
        Ler(nv12: false, 5, (_, _, dados, _) => Assert.Equal(QuadroNeutro.Fundo & 0xFFFFFF, *(uint*)dados & 0xFFFFFF));
    }

    [Fact]
    public void Imagem_trocada_durante_o_uso_chega_a_camera()
    {
        _memoria.Publicar(Liso(Azul));
        _memoria.Pulsar();
        uint ultima = 0;

        Ler(nv12: false, 30, (i, _, dados, _) =>
        {
            _memoria.Pulsar();
            ultima = *(uint*)dados;

            if (i == 15)
            {
                Assert.Equal(Azul, ultima);
                _memoria.Publicar(Liso(Verde));
            }
        });

        Assert.Equal(Verde, ultima);
    }

    [Fact]
    public void Na_memoria_do_Windows_de_baixo_para_cima_a_imagem_continua_de_pe()
    {
        // 22: X8R8G8B8, o RGB32 do Media Foundation.
        Mf.Certo(MFCreate2DMediaBuffer(FormatoQuadro.Largura, FormatoQuadro.Altura, 22, 1, out nint memoria));
        Mf.Certo(Marshal.QueryInterface(memoria, in Mf.Iid2DBuffer2, out nint plana));
        byte* linha;
        int passo;
        Mf.Certo(((delegate* unmanaged<nint, byte**, int*, int>)Mf.M(plana, 3))(plana, &linha, &passo));

        Assert.True(passo < 0);
        Conversao.CopiarBgra(Cantos(), linha, passo);
        Assert.Equal([Vermelho, Verde, Azul, Branco], LerCantos(linha, passo, nv12: false));

        Mf.Chamar(plana, 4);
        Marshal.Release(plana);
        Marshal.Release(memoria);
    }

    [Fact]
    public void Encerrada_recusa_sem_quebrar()
    {
        Assert.Equal(0, Mf.Chamar(_fonte, 12));
        Assert.Equal(Mf.Shutdown, Mf.Chamar(_fonte, 12));
        Assert.Equal(Mf.Shutdown, Mf.Chamar(_fonte, 10));
        nint descricao = 0;
        Assert.Equal(Mf.Shutdown, Mf.Chamar(_fonte, 8, (nint)(&descricao)));
    }

    private void Ler(bool nv12, int total, Action<int, long, nint, int> conferir)
    {
        Mf.Certo(MFCreateSourceReaderFromMediaSource(_fonte, 0, out nint leitor));

        try
        {
            // O NV12 é oferecido primeiro.
            nint tipo = 0;
            Mf.Certo(((delegate* unmanaged<nint, int, int, nint*, int>)Mf.M(leitor, 5))(leitor, PrimeiroVideo, nv12 ? 0 : 1, &tipo));
            Assert.Equal(nv12 ? Mf.Nv12 : Mf.Rgb32, Mf.GetGuid(tipo, Mf.MtSubtype));
            Mf.Certo(((delegate* unmanaged<nint, int, nint, nint, int>)Mf.M(leitor, 7))(leitor, PrimeiroVideo, 0, tipo));
            Marshal.Release(tipo);

            for (int i = 0; i < total;)
            {
                int fluxo = 0, sinais = 0, maximo = 0, tamanho = 0;
                long tempo = 0;
                nint amostra = 0, memoria = 0, dados = 0;
                Mf.Certo(((delegate* unmanaged<nint, int, int, int*, int*, long*, nint*, int>)Mf.M(leitor, 9))(leitor, PrimeiroVideo, 0,
                    &fluxo, &sinais, &tempo, &amostra));

                if (amostra == 0)
                {
                    Assert.Equal(0, sinais & 1);
                    continue;
                }

                try
                {
                    Mf.Certo(Mf.Chamar(amostra, 41, (nint)(&memoria)));
                    Mf.Certo(((delegate* unmanaged<nint, nint*, int*, int*, int>)Mf.M(memoria, 3))(memoria, &dados, &maximo, &tamanho));
                    conferir(i++, tempo, dados, tamanho);
                    Mf.Chamar(memoria, 4);
                }
                finally
                {
                    Mf.Soltar(ref memoria);
                    Mf.Soltar(ref amostra);
                }
            }
        }
        finally
        {
            Marshal.Release(leitor);
        }
    }

    private static nint CriarFabrica()
    {
        Mf.Certo(Mf.MFStartup(0x20070, 0));

        // Carregado, o componente prende os arquivos até o processo acabar: a pasta é reaproveitada na próxima vez.
        RegistroFalso registro = new();
        new InstaladorComponente(registro, Path.Combine(AppContext.BaseDirectory, "componente-instalado")).Instalar();
        nint obter = NativeLibrary.GetExport(NativeLibrary.Load(registro.Arquivo!), "DllGetClassObject");
        Guid clsid = new(Ativador.Clsid), iid = new("00000001-0000-0000-c000-000000000046");
        nint fabrica = 0;
        Mf.Certo(((delegate* unmanaged<Guid*, Guid*, nint*, int>)obter)(&clsid, &iid, &fabrica));
        return fabrica;
    }

    [DllImport("mfreadwrite", ExactSpelling = true)]
    private static extern int MFCreateSourceReaderFromMediaSource(nint fonte, nint atributos, out nint leitor);

    [DllImport("mfplat", ExactSpelling = true)]
    private static extern int MFCreate2DMediaBuffer(int largura, int altura, int formato, int deBaixoParaCima, out nint memoria);
}
