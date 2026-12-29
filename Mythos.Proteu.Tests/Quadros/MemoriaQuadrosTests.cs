using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using Mythos.Proteu.Camera.Quadros;
using static Mythos.Proteu.Tests.Apoio.QuadrosTeste;

namespace Mythos.Proteu.Tests.Quadros;

public class MemoriaQuadrosTests
{
    private readonly string _nome = NomeMemoria();
    private readonly uint[] _lido = new uint[FormatoQuadro.Pixels];
    private int _ultimo;

    [Fact]
    public void Sem_o_componente_nao_abre()
    {
        Assert.Null(MemoriaQuadros.Abrir(_nome));
    }

    [Fact]
    public void Le_o_ultimo_quadro_uma_vez_so()
    {
        using MemoriaQuadros componente = MemoriaQuadros.Criar(_nome)!;
        using MemoriaQuadros programa = MemoriaQuadros.Abrir(_nome)!;

        Assert.True(programa.Compativel);
        Assert.False(componente.Copiar(ref _ultimo, _lido));

        foreach (uint cor in new[] { Vermelho, Verde, Azul, Branco, Vermelho })
        {
            programa.Publicar(Liso(Branco));
            programa.Publicar(Liso(cor));
            Assert.True(componente.Copiar(ref _ultimo, _lido));
            Assert.All(new[] { _lido[0], _lido[^1] }, pixel => Assert.Equal(cor, pixel));
            Assert.False(componente.Copiar(ref _ultimo, _lido));
        }
    }

    [Fact]
    public async Task Quadro_nunca_sai_rasgado()
    {
        using MemoriaQuadros componente = MemoriaQuadros.Criar(_nome)!;
        using MemoriaQuadros programa = MemoriaQuadros.Abrir(_nome)!;
        using CancellationTokenSource fim = new(TimeSpan.FromSeconds(2));

        // Sem pausa: muito mais rápido do que 30 por segundo.
        Task gravar = Task.Run(() =>
        {
            uint[] quadro = new uint[FormatoQuadro.Pixels];

            for (uint cor = 1; !fim.IsCancellationRequested; cor++)
            {
                Array.Fill(quadro, cor);
                programa.Publicar(quadro);
            }
        });

        int[] lidos = [.. Enumerable.Range(0, 3).AsParallel().WithDegreeOfParallelism(3).Select(_ =>
        {
            uint[] destino = new uint[FormatoQuadro.Pixels];
            int ultimo = 0, total = 0;

            while (!fim.IsCancellationRequested)
            {
                if (componente.Copiar(ref ultimo, destino))
                {
                    Assert.False(destino.AsSpan().ContainsAnyExcept(destino[0]), "Quadro rasgado.");
                    total++;
                }
            }

            return total;
        })];

        await gravar;
        Assert.All(lidos, total => Assert.True(total > 10, $"Só {total} quadros lidos."));
    }

    [Fact]
    public void Quadro_de_outro_tamanho_e_recusado()
    {
        using MemoriaQuadros memoria = MemoriaQuadros.Criar(_nome)!;

        Assert.Throws<ArgumentOutOfRangeException>(() => memoria.Publicar(new uint[10]));
    }

    [Fact]
    public void De_outra_versao_nao_e_compativel_nem_alterada()
    {
        using MemoryMappedFile outra = MemoryMappedFile.CreateNew(_nome, 4096 + 3L * FormatoQuadro.Bytes);
        using MemoryMappedViewAccessor vista = outra.CreateViewAccessor();
        vista.Write(4, 99);

        using MemoriaQuadros componente = MemoriaQuadros.Criar(_nome)!;

        Assert.False(componente.Compativel);
        Assert.Equal(99, vista.ReadInt32(4));
        Assert.Equal(0, vista.ReadInt32(0));
    }

    [Fact]
    public void Menor_do_que_o_esperado_nao_abre()
    {
        using MemoryMappedFile pequena = MemoryMappedFile.CreateNew(_nome, 4096);

        Assert.Null(MemoriaQuadros.Criar(_nome));
        Assert.Null(MemoriaQuadros.Abrir(_nome));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    [InlineData(int.MinValue + 3)]
    public void Lugar_invalido_e_ignorado_e_o_programa_se_recupera(int atual)
    {
        using MemoriaQuadros memoria = MemoriaQuadros.Criar(_nome)!;
        using MemoryMappedFile mesma = MemoryMappedFile.OpenExisting(_nome, MemoryMappedFileRights.ReadWrite);
        using MemoryMappedViewAccessor vista = mesma.CreateViewAccessor(0, 4096);
        vista.Write(8, atual);

        Assert.False(memoria.Copiar(ref _ultimo, _lido));

        memoria.Publicar(Liso(Azul));
        Assert.True(memoria.Copiar(ref _ultimo, _lido));
        Assert.Equal(Azul, _lido[0]);
    }

    [Fact]
    public void Gravacao_interrompida_nao_e_lida()
    {
        using MemoriaQuadros memoria = MemoriaQuadros.Criar(_nome)!;
        memoria.Publicar(Liso(Azul));
        using MemoryMappedFile mesma = MemoryMappedFile.OpenExisting(_nome, MemoryMappedFileRights.ReadWrite);
        using MemoryMappedViewAccessor vista = mesma.CreateViewAccessor(0, 4096);

        // Todas as contagens ímpares.
        Enumerable.Range(0, 3).ToList().ForEach(i => vista.Write(28 + i * 4, 7));
        Assert.False(memoria.Copiar(ref _ultimo, _lido));

        memoria.Publicar(Liso(Verde));
        Assert.True(memoria.Copiar(ref _ultimo, _lido));
        Assert.Equal(Verde, _lido[^1]);
    }

    [Fact]
    public void So_o_sistema_o_servico_e_quem_usa_o_computador_tem_acesso()
    {
        using MemoriaQuadros memoria = MemoriaQuadros.Criar(_nome)!;

        Assert.Equal(0, GetNamedSecurityInfoW(_nome, 6, 4, 0, 0, 0, 0, out nint descritor));
        Assert.NotEqual(0, ConvertSecurityDescriptorToStringSecurityDescriptorW(descritor, 1, 4, out nint texto, 0));
        string permissao = Marshal.PtrToStringUni(texto)!;
        Marshal.FreeHGlobal(texto);
        Marshal.FreeHGlobal(descritor);

        Assert.StartsWith("D:P", permissao);
        Assert.Equal(["IU", "LS", "SY"], permissao.Split('(').Skip(1).Select(regra => regra.TrimEnd(')').Split(';')[^1]).Order());
    }

    [DllImport("advapi32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetNamedSecurityInfoW(string nome, int tipo, int partes, nint dono, nint grupo, nint dacl, nint sacl,
        out nint descritor);

    [DllImport("advapi32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int ConvertSecurityDescriptorToStringSecurityDescriptorW(nint descritor, int versao, int partes,
        out nint texto, nint tamanho);
}
