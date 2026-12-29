using System.IO.MemoryMappedFiles;
using Mythos.Proteu.App.Services.Camera;
using Mythos.Proteu.App.Services.Origens;
using Mythos.Proteu.Camera.Quadros;
using static Mythos.Proteu.Tests.Apoio.QuadrosTeste;

namespace Mythos.Proteu.Tests.App;

public sealed class TransmissaoTests : IDisposable
{
    private readonly string _nome = NomeMemoria();
    private readonly Transmissao _transmissao;
    private readonly uint[] _lido = new uint[FormatoQuadro.Pixels];
    private int _ultimo;

    public TransmissaoTests()
    {
        _transmissao = new Transmissao(() => MemoriaQuadros.Abrir(_nome));
    }

    public void Dispose() => _transmissao.Dispose();

    [Fact]
    public void Desligada_so_mostra_a_previa()
    {
        using MemoriaQuadros componente = MemoriaQuadros.Criar(_nome)!;
        uint previa = 0;
        _transmissao.QuadroDesenhado += quadro => previa = quadro[0];

        _transmissao.Usar(new OrigemParada(Liso(Azul)));

        Assert.True(Ate(() => previa == Azul));
        Assert.Equal(0, componente.Pulso);
        Assert.False(componente.Copiar(ref _ultimo, _lido));
    }

    [Fact]
    public void Espera_o_componente_aparecer_e_publica()
    {
        _transmissao.Usar(new OrigemParada(Liso(Azul)));
        _transmissao.Ligar();
        Thread.Sleep(300);

        using MemoriaQuadros componente = MemoriaQuadros.Criar(_nome)!;

        Assert.True(Ate(() => componente.Copiar(ref _ultimo, _lido)));
        Assert.Equal(Azul, _lido[0]);
        Assert.True(Ate(() => componente.Pulso != 0));

        _transmissao.Usar(new OrigemParada(Liso(Verde)));
        Assert.True(Ate(() => componente.Copiar(ref _ultimo, _lido)));
        Assert.Equal(Verde, _lido[0]);

        _transmissao.Desligar();
        Assert.True(Ate(() => componente.Pulso == 0));
    }

    [Fact]
    public void Em_uso_enquanto_os_quadros_forem_entregues()
    {
        using MemoriaQuadros componente = MemoriaQuadros.Criar(_nome)!;
        componente.Contar();
        _transmissao.Usar(new OrigemParada(Liso(Azul)));
        _transmissao.Ligar();
        Assert.True(Ate(() => componente.Pulso != 0));
        Assert.Equal(UsoCamera.Livre, _transmissao.Uso);

        Assert.True(Ate(() =>
        {
            componente.Contar();
            return _transmissao.Uso == UsoCamera.EmUso;
        }));
        Assert.True(Ate(() => _transmissao.Uso == UsoCamera.Livre));
    }

    [Fact]
    public void Origem_animada_so_e_desenhada_se_alguem_estiver_vendo()
    {
        using MemoriaQuadros componente = MemoriaQuadros.Criar(_nome)!;
        Animacao animacao = new();
        _transmissao.Usar(animacao);
        _transmissao.Ligar();
        Assert.True(Ate(() => animacao.Quadros > 15));

        _transmissao.MostrarPrevia(false);
        Thread.Sleep(100);
        int parados = animacao.Quadros;
        Thread.Sleep(400);
        Assert.Equal(parados, animacao.Quadros);

        Assert.True(Ate(() =>
        {
            componente.Contar();
            return animacao.Quadros > parados + 10;
        }));
    }

    [Fact]
    public void Componente_de_outra_versao_e_percebido_e_nada_e_gravado()
    {
        using MemoryMappedFile outra = MemoryMappedFile.CreateNew(_nome, 4096 + 3L * FormatoQuadro.Bytes);
        using MemoryMappedViewAccessor vista = outra.CreateViewAccessor(0, 4096);
        vista.Write(4, 99);
        _transmissao.Usar(new OrigemParada(Liso(Azul)));
        _transmissao.Ligar();

        Assert.True(Ate(() => _transmissao.Uso == UsoCamera.OutraVersao));
        Assert.Equal(0, vista.ReadInt32(8));
        Assert.Equal(0, vista.ReadInt32(12));
    }

    private static bool Ate(Func<bool> condicao) => SpinWait.SpinUntil(() =>
    {
        Thread.Sleep(10);
        return condicao();
    }, 6000);

    private sealed class Animacao : IOrigemQuadro
    {
        private int _quadros;

        public int Quadros => Volatile.Read(ref _quadros);

        public bool Animada => true;

        public bool Desenhar(Span<uint> quadro)
        {
            quadro[0] = (uint)Interlocked.Increment(ref _quadros);
            return true;
        }
    }
}
