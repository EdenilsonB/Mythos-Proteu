using Mythos.Proteu.App.Avatar;

namespace Mythos.Proteu.Tests.Avatar;

public class BocaPorVolumeTests
{
    private const double Quadro = 1000.0 / 30;

    private readonly BocaPorVolume _boca = new();
    private double _agora;

    [Theory]
    [InlineData(-90)]
    [InlineData(-60)]
    [InlineData(-52)]
    public void Ruido_de_fundo_nao_abre(double decibeis)
    {
        Assert.All(Falar(60, _ => decibeis), boca => Assert.Equal(0, boca));
    }

    [Fact]
    public void Quanto_mais_alto_mais_aberta()
    {
        int[] posicoes = [.. new[] { -80, -46, -41, -36, -31, -26, -20 }.Select(decibeis => Falar(30, _ => decibeis)[^1])];

        Assert.Equal(posicoes.Distinct().Order(), posicoes);
        Assert.Equal(0, posicoes[0]);
        Assert.Equal(BocaPorVolume.MaisAberta, posicoes[^1]);
        Assert.Equal(0, Falar(30, _ => -80)[^1]);
    }

    [Fact]
    public void Abre_rapido_e_fecha_devagar()
    {
        Falar(3, _ => -80);

        int abrir = Falar(30, _ => -20).IndexOf(BocaPorVolume.MaisAberta) + 1;
        int fechar = Falar(60, _ => -80).IndexOf(0) + 1;

        Assert.InRange(abrir, 3, 6);
        Assert.InRange(fechar, 5, 10);
        Assert.True(fechar > abrir);
    }

    [Fact]
    public void Passa_pelas_posicoes_do_meio_ao_abrir_e_ao_fechar()
    {
        List<int> bocas = [.. Falar(20, _ => -10), .. Falar(40, _ => -90)];

        Assert.All(bocas.Prepend(0).Zip(bocas), par => Assert.InRange(par.Second - par.First, -2, 3));
        Assert.True(bocas.Distinct().Count() >= 6);
    }

    [Theory]
    [InlineData(-42)]
    [InlineData(-34)]
    [InlineData(-27)]
    public void Fala_constante_com_ruido_nao_faz_a_boca_tremer(double decibeis)
    {
        Falar(30, _ => decibeis);
        List<int> bocas = Falar(300, i => decibeis + (i % 2 == 0 ? 1.5 : -1.5));

        Assert.InRange(bocas.Zip(bocas.Skip(1)).Count(par => par.First != par.Second), 0, 2);
    }

    [Fact]
    public void Volume_que_varia_em_volta_do_limiar_nao_faz_a_boca_tremer()
    {
        // O volume exato em que ela abre, e dois decibéis para cada lado.
        double limiar = -62 + BocaPorVolume.Abre * 45;
        List<int> bocas = Falar(300, i => limiar + (i % 2 == 0 ? 2 : -2));

        Assert.InRange(bocas.Zip(bocas.Skip(1)).Count(par => par.First != par.Second), 0, 1);
    }

    [Fact]
    public void Fala_com_silabas_abre_e_fecha_a_boca()
    {
        // Quatro sílabas por segundo, entre -20 e -60.
        List<int> bocas = Falar(90, i => -40 + 20 * Math.Sin(i * Quadro / 1000 * 4 * Math.Tau));

        Assert.True(bocas.Distinct().Count() >= 5);

        // Já em movimento, quase fecha entre uma sílaba e outra e abre bem em cada uma.
        int[][] silabas = [.. bocas.Skip(15).Chunk(15)];
        Assert.All(silabas, duas => Assert.InRange(duas.Min(), 0, 3));
        Assert.All(silabas, duas => Assert.InRange(duas.Max(), 7, 8));
    }

    [Fact]
    public void Sensibilidade_muda_o_volume_necessario()
    {
        double baixo = Math.Pow(10, -55 / 20.0), alto = Math.Pow(10, -30 / 20.0);

        Assert.True(BocaPorVolume.Medir(baixo, 100) > BocaPorVolume.Abre);
        Assert.True(BocaPorVolume.Medir(baixo, 50) < BocaPorVolume.Abre);
        Assert.True(BocaPorVolume.Medir(alto, 50) > BocaPorVolume.Abre);
        Assert.True(BocaPorVolume.Medir(alto, 0) < BocaPorVolume.Abre);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Nivel_estranho_nao_quebra(double nivel)
    {
        Assert.InRange(BocaPorVolume.Medir(nivel, 50), 0, 1);
    }

    [Fact]
    public void Relogio_que_volta_ou_salta_nao_quebra()
    {
        _boca.Atualizar(TimeSpan.FromHours(1), 0.1, 50);
        _boca.Atualizar(TimeSpan.Zero, 0.1, 50);
        _boca.Atualizar(TimeSpan.FromDays(9), 0.1, 50);

        Assert.InRange(_boca.Volume, 0, 1);
    }

    private List<int> Falar(int quadros, Func<int, double> decibeis)
    {
        return [.. Enumerable.Range(0, quadros).Select(i =>
            _boca.Atualizar(TimeSpan.FromMilliseconds(_agora += Quadro), Math.Pow(10, decibeis(i) / 20), 50))];
    }
}
