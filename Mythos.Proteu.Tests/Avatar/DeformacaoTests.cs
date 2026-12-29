using System.Windows.Media;
using Mythos.Proteu.App.Avatar;
using Mythos.Proteu.Camera.Quadros;
using Mythos.Proteu.Tests.Apoio;

namespace Mythos.Proteu.Tests.Avatar;

/// <summary>
/// A cabeça inclinada, em todos os avatares do programa.
/// </summary>
public class DeformacaoTests
{
    private const uint Branco = 0xFFFFFF;

    // O máximo do controle.
    private static readonly PoseAvatar Extremo = new(
        Inclinacao: (int)(Movimento.InclinacaoMaxima * 2 * PoseAvatar.PassosPorGrau),
        Cabelo: -(int)(Movimento.CabeloMaximo * 2 * PoseAvatar.PassosPorGrau),
        SubidaCabeca: Movimento.SubidaMaximaCabeca * 2 * PoseAvatar.PassosPorPixel);

    [Theory]
    [MemberData(nameof(AvataresTeste.Embutidos), MemberType = typeof(AvataresTeste))]
    public void O_corpo_fica_parado_e_a_cabeca_se_inclina_para_o_lado_certo(string avatar)
    {
        DesenhoAvatar desenho = AvataresTeste.Embutido(avatar);
        uint[] reto = Compor(desenho, default, 0), direita = Compor(desenho, Extremo, 0),
            esquerda = Compor(desenho, Extremo with { Inclinacao = -Extremo.Inclinacao, Cabelo = -Extremo.Cabelo }, 0);

        // Da gola, a 604, para baixo. Nas bordas, a conta passa por um arredondamento a mais.
        Assert.InRange(MaiorDiferenca(reto, direita, 606, FormatoQuadro.Altura), 0, 1);
        Assert.InRange(MaiorDiferenca(reto, esquerda, 606, FormatoQuadro.Altura), 0, 1);

        // O alto da cabeça vai uns onze pixels para cada lado; o cabelo, atrasado, fica até a metade disso.
        Assert.InRange(Meio(direita) - Meio(reto), 3, 12);
        Assert.InRange(Meio(reto) - Meio(esquerda), 3, 12);

        static double Meio(uint[] quadro) => Enumerable.Range(30 * FormatoQuadro.Largura, 60 * FormatoQuadro.Largura)
            .Where(i => (quadro[i] & 0xFFFFFF) != 0).Average(i => i % FormatoQuadro.Largura);
    }

    [Theory]
    [MemberData(nameof(AvataresTeste.Embutidos), MemberType = typeof(AvataresTeste))]
    public void Quase_reta_e_igual_a_reta(string avatar)
    {
        DesenhoAvatar desenho = AvataresTeste.Embutido(avatar);
        uint[] reto = Compor(desenho, default, 0x5B3A8C), quase = Compor(desenho, new PoseAvatar(Inclinacao: 1), 0x5B3A8C);

        // Entre a parada e o começo do movimento não há troca de nitidez nem de borda que se veja.
        double media = reto.Zip(quase).Average(par => Diferenca(par.First, par.Second));
        Assert.InRange(media, 0, 0.3);
        Assert.InRange(MaiorDiferenca(reto, quase, 0, FormatoQuadro.Altura), 0, 12);
    }

    [Theory]
    [MemberData(nameof(AvataresTeste.Embutidos), MemberType = typeof(AvataresTeste))]
    public void Bordas_se_misturam_com_qualquer_fundo_sem_halo(string avatar)
    {
        DesenhoAvatar desenho = AvataresTeste.Embutido(avatar);
        uint[] preto = Compor(desenho, Extremo, 0), branco = Compor(desenho, Extremo, Branco);
        int bordas = 0;

        for (int i = 0; i < preto.Length; i++)
        {
            // Cor + fundo * (1 - opacidade): a diferença entre os dois fundos é a mesma nos três canais, e nunca passa do branco.
            int r = Canal(branco[i], 16) - Canal(preto[i], 16), g = Canal(branco[i], 8) - Canal(preto[i], 8), b = Canal(branco[i], 0) - Canal(preto[i], 0);

            if (r < 0 || r != g || g != b || preto[i] >> 24 != 255 || branco[i] >> 24 != 255)
            {
                Assert.Fail($"Pixel {i}: {preto[i]:X8} no preto e {branco[i]:X8} no branco.");
            }

            bordas += r is > 0 and < 255 ? 1 : 0;
        }

        Assert.True(bordas > 500);
    }

    [Theory]
    [MemberData(nameof(AvataresTeste.Embutidos), MemberType = typeof(AvataresTeste))]
    public void Nada_abre_buraco_no_avatar(string avatar)
    {
        DesenhoAvatar desenho = AvataresTeste.Embutido(avatar);
        uint[] quadro = Compor(desenho, Extremo, 0x00FF00), semFundo = Compor(desenho, Extremo, 0xFF00FF);

        // No meio, do alto da cabeça ao pé do quadro, nenhum pixel deixa o fundo passar.
        for (int y = 80; y < FormatoQuadro.Altura; y++)
        {
            int inicio = y * FormatoQuadro.Largura + 580;
            Assert.Equal(quadro.AsSpan(inicio, 100), semFundo.AsSpan(inicio, 100));
        }
    }

    [Fact]
    public void Cor_lisa_continua_a_mesma_e_as_partes_andam_juntas()
    {
        DesenhoAvatar desenho = AvataresTeste.Inventar(null, ("a", Color.FromRgb(0xC1, 0x83, 0x55), [1, 1, 1, 1])).Carregar("a");
        CenaAvatar cena = new();
        uint[] quadro = new uint[FormatoQuadro.Pixels];
        double? antes = null;

        for (int passo = -4; passo <= 4; passo++)
        {
            desenho.Compor(quadro, new PoseAvatar(Inclinacao: Extremo.Inclinacao * passo / 4), new Fundo(0xFFFFFF), cena);
            Assert.Equal(0xFFC18355, quadro[AvataresTeste.PontoCorpo]);

            // Os olhos e as sobrancelhas são o único cinza, uns 300 pixels acima do eixo: andam o mesmo a cada passo, com o rosto.
            double meio = Enumerable.Range(0, quadro.Length).Where(i => quadro[i] == 0xFF808080).Average(i => i % FormatoQuadro.Largura);

            if (antes is { } outro)
            {
                Assert.InRange(meio - outro, 1, 2.4);
            }

            antes = meio;
        }
    }

    [Fact]
    public void Cena_guardada_acompanha_a_troca_de_pose_e_de_avatar()
    {
        ColecaoAvatares avatares = AvataresTeste.Inventar(null, ("a", Colors.Red, [3, 1, 1, 1]), ("b", Colors.Blue, [1, 1, 1, 1]));
        DesenhoAvatar a = avatares.Carregar("a"), b = avatares.Carregar("b");
        CenaAvatar cena = new();
        PoseAvatar inclinada = new(Inclinacao: 100, Cabelo: 20), aberta = inclinada with { Boca = new PosicaoBoca(FormatoBoca.A, 1) };

        foreach ((DesenhoAvatar desenho, PoseAvatar pose) in new[] { (a, inclinada), (a, aberta), (b, aberta), (b, inclinada), (a, inclinada) })
        {
            uint[] quadro = new uint[FormatoQuadro.Pixels];
            desenho.Compor(quadro, pose, new Fundo(Branco), cena);
            Assert.True(quadro.AsSpan().SequenceEqual(Compor(desenho, pose, Branco)));
        }
    }

    private static uint[] Compor(DesenhoAvatar desenho, PoseAvatar pose, uint fundo)
    {
        uint[] quadro = new uint[FormatoQuadro.Pixels];
        desenho.Compor(quadro, pose, new Fundo(fundo), new CenaAvatar());
        return quadro;
    }

    private static int MaiorDiferenca(uint[] a, uint[] b, int deLinha, int ateLinha)
    {
        return Enumerable.Range(deLinha * FormatoQuadro.Largura, (ateLinha - deLinha) * FormatoQuadro.Largura).Max(i => Diferenca(a[i], b[i]));
    }

    private static int Diferenca(uint a, uint b)
    {
        return Math.Max(Math.Abs(Canal(a, 16) - Canal(b, 16)), Math.Max(Math.Abs(Canal(a, 8) - Canal(b, 8)), Math.Abs(Canal(a, 0) - Canal(b, 0))));
    }

    private static int Canal(uint cor, int bits) => (int)(cor >> bits & 255);
}
