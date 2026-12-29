using Mythos.Proteu.App.Avatar;
using Mythos.Proteu.App.Services.Audio;
using Mythos.Proteu.Tests.Apoio;

namespace Mythos.Proteu.Tests.Avatar;

/// <summary>
/// Com os passos de cada avatar do programa.
/// </summary>
public class BocaPorTomTests
{
    private const int Quadro = 33;

    // Altura de cada formato na maior abertura, em pontos do desenho.
    private static readonly Dictionary<FormatoBoca, double> Alturas = new()
    {
        [FormatoBoca.A] = 58, [FormatoBoca.E] = 24, [FormatoBoca.O] = 50, [FormatoBoca.U] = 23
    };

    private DesenhoAvatar _desenho = null!;
    private BocaPorTom _boca = null!;
    private int _agora;

    private List<PosicaoBoca> Falar(Tom tom, int abertura, int milissegundos)
    {
        List<PosicaoBoca> posicoes = [];

        for (int fim = _agora + milissegundos; _agora < fim; _agora += Quadro)
        {
            posicoes.Add(_boca.Atualizar(TimeSpan.FromMilliseconds(_agora), abertura, tom));
        }

        return posicoes;
    }

    private void Usar(string avatar)
    {
        _desenho = AvataresTeste.Embutido(avatar);
        _boca = new BocaPorTom(_desenho.Passos);
    }

    private double Altura(PosicaoBoca boca)
    {
        return Alturas[boca.Formato] * boca.Passo / _desenho.Passos(boca.Formato);
    }

    [Theory]
    [MemberData(nameof(AvataresTeste.Embutidos), MemberType = typeof(AvataresTeste))]
    public void Volume_abre_ate_a_ultima_posicao_do_formato(string avatar)
    {
        Usar(avatar);

        foreach ((Tom tom, FormatoBoca formato) in new[] { (Tom.A, FormatoBoca.A), (Tom.E, FormatoBoca.E), (Tom.O, FormatoBoca.O),
            (Tom.U, FormatoBoca.U), (Tom.Incerto, FormatoBoca.A) })
        {
            Assert.Equal(new PosicaoBoca(formato, _desenho.Passos(formato)), Falar(tom, BocaPorVolume.MaisAberta, 400)[^1]);
            Assert.Equal(default, Falar(tom, 0, 400)[^1]);
        }
    }

    [Theory]
    [MemberData(nameof(AvataresTeste.Embutidos), MemberType = typeof(AvataresTeste))]
    public void Qualquer_abertura_acima_de_zero_mostra_a_boca_aberta(string avatar)
    {
        Usar(avatar);
        foreach (Tom tom in Enum.GetValues<Tom>())
        {
            Assert.True(Falar(tom, 1, 400)[^1].Passo > 0);
        }
    }

    [Theory]
    [MemberData(nameof(AvataresTeste.Embutidos), MemberType = typeof(AvataresTeste))]
    public void Chiado_abre_so_um_pouco(string avatar)
    {
        Usar(avatar);
        PosicaoBoca boca = Falar(Tom.Chiado, BocaPorVolume.MaisAberta, 400)[^1];

        Assert.Equal(FormatoBoca.E, boca.Formato);
        Assert.InRange(boca.Passo, 1, 2);
    }

    [Theory]
    [MemberData(nameof(AvataresTeste.Embutidos), MemberType = typeof(AvataresTeste))]
    public void Tom_que_aparece_num_quadro_so_nao_muda_a_forma(string avatar)
    {
        Usar(avatar);
        _ = Falar(Tom.A, BocaPorVolume.MaisAberta, 500);
        List<PosicaoBoca> posicoes = [.. Falar(Tom.O, BocaPorVolume.MaisAberta, Quadro), .. Falar(Tom.A, 8, 300)];

        Assert.All(posicoes, boca => Assert.Equal(FormatoBoca.A, boca.Formato));
    }

    [Theory]
    [MemberData(nameof(AvataresTeste.Embutidos), MemberType = typeof(AvataresTeste))]
    public void Falta_de_certeza_curta_mantem_a_forma(string avatar)
    {
        Usar(avatar);
        _ = Falar(Tom.O, BocaPorVolume.MaisAberta, 500);
        Assert.All(Falar(Tom.Incerto, BocaPorVolume.MaisAberta, 100), boca => Assert.Equal(FormatoBoca.O, boca.Formato));
        Assert.Equal(FormatoBoca.A, Falar(Tom.Incerto, BocaPorVolume.MaisAberta, 400)[^1].Formato);
    }

    [Theory]
    [MemberData(nameof(AvataresTeste.Embutidos), MemberType = typeof(AvataresTeste))]
    public void Troca_passa_por_altura_parecida_e_nao_pisca(string avatar)
    {
        Usar(avatar);
        Random acaso = new(5);
        _ = Falar(Tom.A, BocaPorVolume.MaisAberta, 400);
        List<PosicaoBoca> posicoes = [];

        for (int i = 0; i < 400; i++)
        {
            posicoes.AddRange(Falar((Tom)acaso.Next(1, 6), BocaPorVolume.MaisAberta, acaso.Next(20, 250)));
        }

        int desde = 0;

        for (int i = 1; i < posicoes.Count; i++)
        {
            if (posicoes[i].Formato == posicoes[i - 1].Formato)
            {
                continue;
            }

            // Perto de um degrau do desenho; o pulo da mais aberta de A para a de U seria de 35.
            Assert.InRange(Math.Abs(Altura(posicoes[i]) - Altura(posicoes[i - 1])), 0, 10);
            Assert.True((i - desde) * Quadro >= 90);
            desde = i;
        }

        Assert.True(desde > 0);
        Assert.Equal(4, posicoes.Select(boca => boca.Formato).Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(AvataresTeste.Embutidos), MemberType = typeof(AvataresTeste))]
    public void Fechar_fecha_na_hora(string avatar)
    {
        Usar(avatar);
        _ = Falar(Tom.A, BocaPorVolume.MaisAberta, 400);
        _boca.Fechar();

        Assert.Equal(default, Falar(Tom.A, 0, Quadro)[0]);
    }
}
