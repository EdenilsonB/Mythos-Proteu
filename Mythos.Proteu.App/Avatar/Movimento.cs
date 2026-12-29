using Mythos.Proteu.App.Models;

namespace Mythos.Proteu.App.Avatar;

/// <summary>
/// A respiração, sempre; a sobrancelha que sobe enquanto o avatar fala; e a cabeça, que se inclina de leve para os lados e leva o
/// cabelo atrás, com atraso. Falando, a inclinação muda de lado de tempos em tempos; calado, é um balanço quase parado.
/// </summary>
public sealed class Movimento(Random acaso)
{
    /// <summary>
    /// O mais alto que o corpo vai, em pixels.
    /// </summary>
    public const int SubidaMaxima = 1;

    /// <summary>
    /// O mais alto que as sobrancelhas vão, além do corpo, em pixels.
    /// </summary>
    public const int SubidaMaximaSobrancelhas = 4;

    /// <summary>
    /// O mais alto que a cabeça vai na fala, além do corpo, em pixels e na intensidade padrão.
    /// </summary>
    public const int SubidaMaximaCabeca = 1;

    /// <summary>
    /// Em graus, na intensidade padrão.
    /// </summary>
    public const double InclinacaoMaxima = 2.6 * ForcaCabeca;

    /// <summary>
    /// Em graus, além da cabeça, na intensidade padrão.
    /// </summary>
    public const double CabeloMaximo = 2.5 * ForcaCabeca * ForcaCabelo;

    // Para o avatar se mexer mais ou menos, mude estas. A da cabeça vale também para o cabelo.
    private const double ForcaCabeca = 0.25;
    private const double ForcaCabelo = 0.5;

    // Os alvos da inclinação, em graus, antes das forças.
    private const double InclinacaoCalado = 0.5;
    private const double MenorInclinacao = 0.8;
    private const double MaiorInclinacao = 2.2;

    private const double Passo = 1.0 / 120;

    private static readonly TimeSpan CicloRespiracao = TimeSpan.FromSeconds(4.2);
    private static readonly TimeSpan CicloBalanco = TimeSpan.FromSeconds(1.8);
    private static readonly TimeSpan CicloCalado = TimeSpan.FromSeconds(5.7);
    private static readonly TimeSpan Suavidade = TimeSpan.FromMilliseconds(180);

    // Depois de um atraso, ou do computador suspenso, o movimento continua de onde estava.
    private static readonly TimeSpan IntervaloMaximo = TimeSpan.FromMilliseconds(200);

    // As pausas entre as palavras não param o movimento.
    private static readonly TimeSpan Pausa = TimeSpan.FromMilliseconds(600);

    private TimeSpan? _ultima;
    private TimeSpan? _ultimaFala;

    // A soma dos intervalos, já limitados.
    private TimeSpan _tempo;
    private TimeSpan _trocar;
    private double _fala;
    private double? _intensidade;
    private double _alvo;
    private double _sobra;
    private Molas _antes;
    private Molas _depois;

    /// <param name="intensidade">Da cabeça e do cabelo, de 0 a 100. Com 0, eles não se mexem.</param>
    /// <returns>Só o movimento: a boca e os olhos são de quem chama.</returns>
    public PoseAvatar Em(TimeSpan agora, bool bocaAberta, int intensidade = ConfiguracaoProteu.MovimentoPadrao)
    {
        TimeSpan passou = _ultima is { } ultima ? agora - ultima : TimeSpan.Zero;
        passou = TimeSpan.FromTicks(Math.Clamp(passou.Ticks, 0, IntervaloMaximo.Ticks));
        _ultima = agora;
        _tempo += passou;
        _ultimaFala = bocaAberta ? agora : _ultimaFala;

        bool falando = _ultimaFala is { } fala && agora - fala < Pausa;
        double suave = 1 - Math.Exp(-(passou / Suavidade));
        _fala += ((falando ? 1 : 0) - _fala) * suave;

        // Mexer no controle com a cabeça inclinada não a faz pular.
        double querida = (double)intensidade / ConfiguracaoProteu.MovimentoPadrao;
        double vezes = _intensidade is { } atual ? atual + (querida - atual) * suave : querida;
        _intensidade = vezes;

        Mirar(falando);
        Molas molas = Andar(passou.TotalSeconds);
        double inclinacao = Math.Clamp(molas.Cabeca * ForcaCabeca, -InclinacaoMaxima, InclinacaoMaxima);
        double cabelo = Math.Clamp(molas.Cabelo * ForcaCabeca * ForcaCabelo, -CabeloMaximo, CabeloMaximo);

        return new PoseAvatar(
            Subida: Arredondar(Onda(CicloRespiracao) * SubidaMaxima, Camada.Fracoes),
            SubidaSobrancelhas: Arredondar(SubidaMaximaSobrancelhas * _fala, Camada.Fracoes),
            SubidaCabeca: Arredondar(Onda(CicloBalanco) * SubidaMaximaCabeca * _fala * vezes, PoseAvatar.PassosPorPixel),
            Inclinacao: Arredondar(inclinacao * vezes, PoseAvatar.PassosPorGrau),
            Cabelo: Arredondar(cabelo * vezes, PoseAvatar.PassosPorGrau));

        double Onda(TimeSpan ciclo) => (1 - Math.Cos(_tempo / ciclo * Math.Tau)) / 2;

        static int Arredondar(double valor, int passos) => (int)Math.Round(valor * passos);
    }

    private void Mirar(bool falando)
    {
        if (!falando)
        {
            _alvo = InclinacaoCalado * Math.Sin(_tempo / CicloCalado * Math.Tau);
            _trocar = _tempo;
        }
        else if (_tempo >= _trocar)
        {
            _alvo = (MenorInclinacao + acaso.NextDouble() * (MaiorInclinacao - MenorInclinacao)) * (_alvo > 0 ? -1 : 1);
            _trocar = _tempo + TimeSpan.FromSeconds(0.55 + acaso.NextDouble() * 0.3);
        }
    }

    /// <summary>
    /// Em passos iguais, seja qual for o ritmo dos quadros. O que sobra é a posição entre os dois últimos: sem isso, o movimento tremeria.
    /// </summary>
    private Molas Andar(double segundos)
    {
        for (_sobra += segundos; _sobra >= Passo; _sobra -= Passo)
        {
            _antes = _depois;
            _depois = _depois.Andar(_alvo);
        }

        double parte = _sobra / Passo;
        return new Molas(_antes.Cabeca + (_depois.Cabeca - _antes.Cabeca) * parte, 0,
            _antes.Cabelo + (_depois.Cabelo - _antes.Cabelo) * parte, 0);
    }

    /// <summary>
    /// A da cabeça vai até o alvo; a do cabelo é empurrada para trás pela velocidade dela, e balança mais antes de assentar.
    /// </summary>
    private readonly record struct Molas(double Cabeca, double VelocidadeCabeca, double Cabelo, double VelocidadeCabelo)
    {
        public Molas Andar(double alvo)
        {
            double velocidade = VelocidadeCabeca + ((alvo - Cabeca) * 38 - VelocidadeCabeca * 10.5) * Passo;
            double cabelo = VelocidadeCabelo + ((-velocidade * 0.16 - Cabelo) * 150 - VelocidadeCabelo * 8) * Passo;
            return new Molas(Cabeca + velocidade * Passo, velocidade, Cabelo + cabelo * Passo, cabelo);
        }
    }
}
