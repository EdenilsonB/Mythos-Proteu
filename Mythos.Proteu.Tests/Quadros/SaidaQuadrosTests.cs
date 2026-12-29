using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using Mythos.Proteu.Camera.Quadros;
using static Mythos.Proteu.Tests.Apoio.QuadrosTeste;

namespace Mythos.Proteu.Tests.Quadros;

/// <summary>
/// O que a câmera entrega conforme o programa esteja vivo, parado ou ausente.
/// </summary>
public sealed unsafe class SaidaQuadrosTests : IDisposable
{
    private readonly string _nome = NomeMemoria();
    private readonly MemoriaQuadros _memoria;
    private readonly SaidaQuadros _saida;
    private long _agora = 1_000_000;

    public SaidaQuadrosTests()
    {
        _memoria = MemoriaQuadros.Criar(_nome)!;
        _saida = new SaidaQuadros(_memoria, () => _agora);
    }

    public void Dispose() => _memoria.Dispose();

    [Fact]
    public void Sem_memoria_entrega_o_neutro()
    {
        Assert.Equal(QuadroNeutro.Fundo, Primeiro(new SaidaQuadros(null, () => 0)));
    }

    [Fact]
    public void Sem_programa_entrega_o_neutro()
    {
        _memoria.Publicar(Liso(Azul));

        Assert.Equal(QuadroNeutro.Fundo, Primeiro(_saida));
    }

    [Fact]
    public void Repete_o_ultimo_enquanto_o_programa_estiver_vivo()
    {
        _memoria.Publicar(Liso(Azul));

        for (int i = 0; i < 20; i++)
        {
            _memoria.Pulsar();
            Assert.Equal(Azul, Primeiro(_saida));
            _agora += SaidaQuadros.Tolerancia;
        }
    }

    [Fact]
    public void Programa_travado_vira_neutro_e_volta()
    {
        _memoria.Publicar(Liso(Azul));
        _memoria.Pulsar();
        Assert.Equal(Azul, Primeiro(_saida));

        _agora += SaidaQuadros.Tolerancia + 1;
        Assert.Equal(QuadroNeutro.Fundo, Primeiro(_saida));

        _memoria.Pulsar();
        Assert.Equal(Azul, Primeiro(_saida));
    }

    [Fact]
    public void Programa_que_se_despede_vira_neutro_na_hora()
    {
        _memoria.Publicar(Liso(Azul));
        _memoria.Pulsar();
        Assert.Equal(Azul, Primeiro(_saida));

        _memoria.Despedir();

        Assert.Equal(QuadroNeutro.Fundo, Primeiro(_saida));
    }

    [Fact]
    public void Programa_vivo_sem_quadro_ainda_entrega_o_neutro()
    {
        _memoria.Pulsar();
        Assert.Equal(QuadroNeutro.Fundo, Primeiro(_saida));

        _memoria.Publicar(Liso(Verde));
        Assert.Equal(Verde, Primeiro(_saida));
    }

    [Fact]
    public void Memoria_de_outra_versao_entrega_o_neutro()
    {
        _memoria.Publicar(Liso(Azul));
        _memoria.Pulsar();
        using MemoryMappedFile mesma = MemoryMappedFile.OpenExisting(_nome, MemoryMappedFileRights.ReadWrite);
        using MemoryMappedViewAccessor vista = mesma.CreateViewAccessor(0, 4096);
        vista.Write(4, 2);

        Assert.Equal(QuadroNeutro.Fundo, Primeiro(_saida));
    }

    [Theory]
    [InlineData(false, FormatoQuadro.Largura * 4)]
    [InlineData(false, FormatoQuadro.Largura * 4 + 256)]
    [InlineData(false, -FormatoQuadro.Largura * 4)]
    [InlineData(true, FormatoQuadro.Largura)]
    [InlineData(true, FormatoQuadro.Largura + 128)]
    public void Os_dois_formatos_saem_na_mesma_orientacao(bool nv12, int passo)
    {
        _memoria.Publicar(Cantos());
        _memoria.Pulsar();
        int linhas = nv12 ? FormatoQuadro.Altura * 3 / 2 : FormatoQuadro.Altura;
        byte* dados = (byte*)NativeMemory.AllocZeroed((nuint)(Math.Abs(passo) * linhas));

        try
        {
            // Com passo negativo, a primeira linha da imagem é a última da memória.
            byte* primeira = passo < 0 ? dados + (nint)(-passo) * (linhas - 1) : dados;
            _saida.Escrever(nv12, primeira, passo);

            Assert.Equal([Vermelho, Verde, Azul, Branco], LerCantos(primeira, passo, nv12));
        }
        finally
        {
            NativeMemory.Free(dados);
        }
    }

    private static uint Primeiro(SaidaQuadros saida)
    {
        uint[] quadro = new uint[FormatoQuadro.Pixels];

        fixed (uint* p = quadro)
        {
            saida.Escrever(nv12: false, (byte*)p, FormatoQuadro.Largura * 4);
        }

        return quadro[0];
    }
}
