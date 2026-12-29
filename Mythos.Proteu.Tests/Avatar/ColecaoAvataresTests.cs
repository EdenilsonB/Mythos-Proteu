using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Mythos.Proteu.App.Avatar;
using Mythos.Proteu.Camera.Quadros;
using Mythos.Proteu.Tests.Apoio;

namespace Mythos.Proteu.Tests.Avatar;

public class ColecaoAvataresTests
{
    [Fact]
    public void Os_do_programa_saem_das_pastas_em_ordem_com_o_padrao()
    {
        IReadOnlyList<string> nomes = ColecaoAvatares.Embutida.Nomes;

        Assert.Contains(ColecaoAvatares.Padrao, nomes);
        Assert.Equal(nomes.Distinct().Order(StringComparer.Ordinal), nomes);

        // Nenhum recurso ficou fora de uma pasta, onde não seria encontrado.
        Assert.All(typeof(ColecaoAvatares).Assembly.GetManifestResourceNames().Where(nome => nome.StartsWith("Avatar")),
            nome => Assert.Matches(@"^Avatar/[^/\\]+/[^/\\]+\.(png|json)$", nome));
    }

    [Theory]
    [MemberData(nameof(AvataresTeste.Embutidos), MemberType = typeof(AvataresTeste))]
    public void Todos_os_do_programa_estao_completos(string avatar)
    {
        DesenhoAvatar desenho = AvataresTeste.Embutido(avatar);

        Assert.All(Enum.GetValues<FormatoBoca>(), formato => Assert.True(desenho.Passos(formato) > 0, $"Falta a boca {formato}."));
        Assert.InRange(desenho.Bytes, 1, 40 << 20);
    }

    [Theory]
    [MemberData(nameof(AvataresTeste.Embutidos), MemberType = typeof(AvataresTeste))]
    public void Miniatura_mostra_o_rosto_com_o_fundo_transparente(string avatar)
    {
        BitmapSource miniatura = ColecaoAvatares.Embutida.Miniatura(avatar);
        uint[] pixels = new uint[miniatura.PixelWidth * miniatura.PixelHeight];
        miniatura.CopyPixels(pixels, miniatura.PixelWidth * sizeof(uint), 0);

        Assert.True(miniatura.IsFrozen);
        Assert.Equal(miniatura.PixelWidth, miniatura.PixelHeight);
        Assert.Equal(0u, pixels[0]);
        Assert.Equal(255u, pixels[pixels.Length / 2 + miniatura.PixelWidth / 2] >> 24);
    }

    [Fact]
    public void Cada_avatar_tem_o_seu_desenho_e_o_seu_numero_de_passos()
    {
        ColecaoAvatares avatares = AvataresTeste.Inventar(null, ("b", Colors.Blue, [8, 5, 6, 4]), ("a", Colors.Red, [1, 2, 3, 0]));
        Assert.Equal(["a", "b"], avatares.Nomes);
        DesenhoAvatar a = avatares.Carregar("a"), b = avatares.Carregar("b");

        Assert.Equal([1, 2, 3, 0], Enum.GetValues<FormatoBoca>().Select(a.Passos));
        Assert.Equal([8, 5, 6, 4], Enum.GetValues<FormatoBoca>().Select(b.Passos));
        Assert.Equal((QuadrosTeste.Vermelho, QuadrosTeste.Azul), (Corpo(a), Corpo(b)));
    }

    [Fact]
    public void Camada_que_falta_diz_o_avatar_e_o_arquivo()
    {
        ColecaoAvatares avatares = new(["vazio"], (_, _) => null);

        FileNotFoundException erro = Assert.Throws<FileNotFoundException>(() => avatares.Carregar("vazio"));

        Assert.Contains("vazio", erro.Message);
        Assert.Equal("camadas.json", erro.FileName);
    }

    private static uint Corpo(DesenhoAvatar desenho)
    {
        uint[] quadro = new uint[FormatoQuadro.Pixels];
        desenho.Compor(quadro, default, new Fundo(0), new CenaAvatar());
        return quadro[AvataresTeste.PontoCorpo];
    }
}
