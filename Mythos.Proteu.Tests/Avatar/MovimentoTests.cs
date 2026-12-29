using Mythos.Proteu.App.Avatar;

namespace Mythos.Proteu.Tests.Avatar;

public class MovimentoTests
{
    private readonly Movimento _movimento = new(new Random(5));
    private double _agora;

    [Fact]
    public void Pisca_a_cada_2_a_6_segundos_passando_por_meio_quase_e_fechado()
    {
        List<double> inicios = [];

        foreach ((Olhos Olhos, double Tempo)[] vez in Piscadas())
        {
            Assert.Equal([Olhos.Meio, Olhos.Quase, Olhos.Fechado, Olhos.Quase, Olhos.Meio, Olhos.Aberto], vez.Select(troca => troca.Olhos));
            Assert.InRange(vez[^1].Tempo - vez[0].Tempo, 0.16, 0.24);
            inicios.Add(vez[0].Tempo);
        }

        double[] intervalos = [.. inicios.Zip(inicios.Skip(1), (a, b) => b - a)];
        double[] duplas = [.. intervalos.Where(intervalo => intervalo < 1)], normais = [.. intervalos.Where(intervalo => intervalo >= 1)];

        Assert.All(normais, intervalo => Assert.InRange(intervalo, 2, 6.4));
        Assert.True(normais.Max() - normais.Min() > 2, "Os intervalos deviam variar.");

        // De vez em quando, e nunca três seguidas.
        Assert.All(duplas, intervalo => Assert.InRange(intervalo, 0.3, 0.45));
        Assert.InRange(duplas.Length / (double)intervalos.Length, 0.05, 0.3);
        Assert.All(intervalos.Zip(intervalos.Skip(1)), par => Assert.False(par.First < 1 && par.Second < 1));
    }

    [Fact]
    public void Depois_de_um_tempo_sem_ser_visto_nao_abre_os_olhos_piscando()
    {
        Piscar piscar = new(new Random(7));
        piscar.Em(TimeSpan.Zero);

        Assert.Equal(Olhos.Aberto, piscar.Em(TimeSpan.FromMinutes(5)));
        Assert.Equal(Olhos.Aberto, piscar.Em(TimeSpan.FromMinutes(5) + TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public void Respira_sempre_e_a_sobrancelha_sobe_so_na_fala()
    {
        List<PoseAvatar> calado = Passar(150, false), falando = Passar(300, true), depois = Passar(90, false);

        Assert.All([.. calado, .. falando, .. depois], pose => Assert.InRange(pose.Subida, 0, Movimento.SubidaMaxima * Camada.Fracoes));
        Assert.Equal(0, calado.Min(pose => pose.Subida));
        Assert.Equal(Camada.Fracoes, calado.Max(pose => pose.Subida));

        Assert.All(calado, pose => Assert.Equal((0, 0), (pose.SubidaSobrancelhas, pose.SubidaCabeca)));
        Assert.Equal(Movimento.SubidaMaximaSobrancelhas * Camada.Fracoes, falando.Max(pose => pose.SubidaSobrancelhas));
        Assert.Equal(Movimento.SubidaMaximaCabeca * PoseAvatar.PassosPorPixel, falando.Max(pose => pose.SubidaCabeca));
        Assert.Equal((0, 0), (depois[^1].SubidaSobrancelhas, depois[^1].SubidaCabeca));
    }

    [Theory]
    [InlineData(50)]
    [InlineData(100)]
    public void Cabeca_muda_de_lado_na_fala_quase_para_no_silencio_e_nunca_pula(int intensidade)
    {
        List<PoseAvatar> calado = Passar(400, false, intensidade), falando = Passar(1800, true, intensidade);
        double vezes = intensidade / 50.0;

        Assert.InRange(calado.Max(pose => Math.Abs(Graus(pose.Inclinacao))), 0.1 * vezes, 0.14 * vezes);
        Assert.InRange(falando.Max(pose => Graus(pose.Inclinacao)), 0.4 * vezes, Movimento.InclinacaoMaxima * vezes + 0.01);
        Assert.InRange(falando.Min(pose => Graus(pose.Inclinacao)), -Movimento.InclinacaoMaxima * vezes - 0.01, -0.4 * vezes);
        Assert.InRange(falando.Max(pose => Math.Abs(Graus(pose.Cabelo))), 0.05 * vezes, Movimento.CabeloMaximo * vezes + 0.01);

        // Muda de lado perto de uma vez a cada 0,7 segundo.
        Assert.InRange(falando.Zip(falando.Skip(1)).Count(par => par.First.Inclinacao < 0 != par.Second.Inclinacao < 0), 60, 110);

        // No alto do cabelo, a 560 pixels do eixo. Calado, nenhum degrau que se veja, nem do arredondamento.
        Assert.InRange(MaiorSalto(calado), 0, 0.12 * vezes);
        Assert.InRange(MaiorSalto(falando), 0, 1.2 * vezes);

        static double MaiorSalto(List<PoseAvatar> poses) => poses.Zip(poses.Skip(1))
            .Max(par => Math.Abs(Graus(par.Second.Inclinacao + par.Second.Cabelo - par.First.Inclinacao - par.First.Cabelo))) * Math.PI / 180 * 560;
    }

    [Fact]
    public void Movimento_lento_anda_a_cada_quadro_ou_quase()
    {
        List<PoseAvatar> calado = Passar(171, false);

        // Um ciclo inteiro: parado, só nas pontas.
        Assert.InRange(calado.Zip(calado.Skip(1)).Count(par => par.First.Inclinacao != par.Second.Inclinacao), 100, 171);
        Assert.All(calado.Zip(calado.Skip(1)), par => Assert.InRange(par.Second.Inclinacao - par.First.Inclinacao, -2, 2));
    }

    [Fact]
    public void Com_zero_a_cabeca_volta_ao_centro_sem_pular_e_fica()
    {
        Assert.All(Passar(300, true, 0), pose => Assert.Equal(pose.Reta(), pose));
        List<PoseAvatar> antes = Passar(100, true, 100);

        while (Math.Abs(antes[^1].Inclinacao) < 0.7 * PoseAvatar.PassosPorGrau)
        {
            antes.AddRange(Passar(1, true, 100));
        }

        List<PoseAvatar> depois = Passar(90, true, 0);

        Assert.InRange(Math.Abs(depois[0].Inclinacao - antes[^1].Inclinacao), 0, 0.35 * PoseAvatar.PassosPorGrau);
        Assert.NotEqual(0, depois[0].Inclinacao);
        Assert.All(depois[60..], pose => Assert.Equal(pose.Reta(), pose));
    }

    [Theory]
    [InlineData(0.2)]
    [InlineData(5)]
    [InlineData(86400 * 30)]
    [InlineData(-3600)]
    public void Depois_de_um_intervalo_grande_continua_de_onde_estava(double segundos)
    {
        PoseAvatar antes = Passar(200, true, 100)[^1];
        _agora += segundos;
        PoseAvatar depois = Passar(1, true, 100)[0];

        // Como num atraso de 0,2 segundo, por maior que seja.
        Assert.InRange(Math.Abs(depois.Inclinacao - antes.Inclinacao), 0, 1.0 * PoseAvatar.PassosPorGrau);
        Assert.All(Passar(300, true, 100), pose =>
            Assert.InRange(Math.Abs(Graus(pose.Inclinacao)), 0, Movimento.InclinacaoMaxima * 2 + 0.01));
    }

    [Fact]
    public void O_ritmo_dos_quadros_nao_muda_o_movimento()
    {
        Movimento lento = new(new Random(3)), rapido = new(new Random(3));

        // Calado, para o acaso não depender de em que quadro a troca de lado cai.
        for (int i = 0; i < 300; i++)
        {
            PoseAvatar um = lento.Em(TimeSpan.FromSeconds(i / 20.0), false), outro = default;

            for (int j = i == 0 ? 0 : -2; j <= 0; j++)
            {
                outro = rapido.Em(TimeSpan.FromSeconds((i * 3 + j) / 60.0), false);
            }

            Assert.InRange(um.Inclinacao - outro.Inclinacao, -2, 2);
        }
    }

    [Fact]
    public void Nenhum_pixel_vai_mais_longe_do_que_a_deformacao_procura()
    {
        double graus = (Movimento.InclinacaoMaxima + Movimento.CabeloMaximo) * 2;

        // Do eixo ao canto do cabelo, a subida e o filtro.
        Assert.InRange(graus * Math.PI / 180 * 570 + Movimento.SubidaMaximaCabeca * 2 + 2, 0, Deformacao.Alcance);
    }

    private List<PoseAvatar> Passar(int quadros, bool boca, int intensidade = 50)
    {
        return [.. Enumerable.Range(0, quadros).Select(_ => _movimento.Em(TimeSpan.FromSeconds(_agora += 1 / 30.0), boca, intensidade))];
    }

    private static double Graus(int passos) => (double)passos / PoseAvatar.PassosPorGrau;

    /// <summary>
    /// As trocas de dez minutos, seis por piscada.
    /// </summary>
    private static IEnumerable<(Olhos Olhos, double Tempo)[]> Piscadas()
    {
        Piscar piscar = new(new Random(7));
        List<(Olhos Olhos, double Tempo)> trocas = [];
        Olhos antes = Olhos.Aberto;

        for (int i = 0; i < 30 * 600; i++)
        {
            Olhos olhos = piscar.Em(TimeSpan.FromSeconds(i / 30.0));

            if (olhos != antes)
            {
                trocas.Add((antes = olhos, i / 30.0));
            }
        }

        return trocas.Chunk(6).Where(vez => vez.Length == 6);
    }
}
