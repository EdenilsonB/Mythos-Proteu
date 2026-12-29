using Mythos.Proteu.App.Services.Fundos;
using Mythos.Proteu.Camera.Quadros;
using static Mythos.Proteu.Tests.Apoio.QuadrosTeste;

namespace Mythos.Proteu.Tests.Fundos;

public class DesfoqueTests
{
    private const int L = FormatoQuadro.Largura, A = FormatoQuadro.Altura;

    [Fact]
    public void Zero_devolve_a_imagem_intacta()
    {
        uint[] quadro = Cantos();

        Assert.Same(quadro, Desfoque.Aplicar(quadro, 0));
        Assert.Equal(Cantos(), quadro);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(37)]
    [InlineData(100)]
    public void Cor_lisa_continua_igual_ate_a_borda(int forca)
    {
        uint[] quadro = Liso(0xFFC87B31);

        Assert.True(Desfoque.Aplicar(quadro, forca).AsSpan().SequenceEqual(quadro));
    }

    [Fact]
    public void Suaviza_sem_deslocar_nem_virar_a_imagem()
    {
        uint[] original = Cantos(), saida = Desfoque.Aplicar(original, 100);

        // Longe da divisão, as cores são as mesmas; inclusive nos cantos, que não escurecem.
        foreach (int i in new[] { 0, L - 1, (A - 1) * L, A * L - 1, 180 * L + 320, 540 * L + 960 })
        {
            Assert.Equal(original[i], saida[i]);
        }

        // Na divisão, meio a meio dos dois lados.
        int esquerda = (int)(saida[180 * L + L / 2 - 1] >> 16 & 255), direita = (int)(saida[180 * L + L / 2] >> 16 & 255);
        Assert.InRange(esquerda + direita, 254, 256);
        Assert.InRange(esquerda, 128, 134);
        Assert.Equal(Cantos(), original);
    }

    [Fact]
    public void Cada_ponto_a_mais_desfoca_um_pouco_mais()
    {
        uint[] original = Cantos();
        int antes = 256;

        for (int forca = 5; forca <= 100; forca += 5)
        {
            // 10 pixels para dentro do vermelho.
            int vermelho = (int)(Desfoque.Aplicar(original, forca)[180 * L + L / 2 - 10] >> 16 & 255);
            Assert.InRange(vermelho, 128, antes);
            antes = vermelho;
        }

        Assert.True(antes < 190);
    }
}
