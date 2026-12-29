using System.Numerics;

namespace Mythos.Proteu.App.Services.Audio;

/// <summary>
/// Acha as duas primeiras ressonâncias da voz (F1 e F2), que mudam com a posição da boca, e por elas o formato mais próximo. Não
/// depende do volume nem da taxa de amostragem. Guarda só os últimos 30 ms, já reduzidos.
/// </summary>
/// <remarks>
/// A voz é reduzida para perto de 8 kHz e descrita por predição linear (LPC). As ressonâncias são as raízes do polinômio; a força
/// de três faixas do mesmo espectro corrige as leituras em que as raízes erram, comuns em voz aguda.
/// </remarks>
public sealed class AnaliseTom
{
    private const int TaxaAlvo = 8000;
    private const int Janela = 256;
    private const int Ordem = 10;
    private const double Realce = 0.9;

    // Acima desta parte da energia nos agudos (mais de 4 kHz), é chiado; vogal nenhuma chega perto.
    private const double ParteChiado = 0.55;

    // Quanto da voz a predição explica. Ruído não tem ressonância: sobra quase tudo.
    private const double SobraMaxima = 0.5;

    // Hz, para que uma voz em cima de um limite não fique trocando.
    private const double Folga = 40;

    private readonly int _fator;
    private readonly double _taxa;
    private readonly double _esquecer;
    private readonly float[] _filtro;

    // As últimas amostras, duas vezes: assim há sempre um trecho inteiro, sem emenda.
    private readonly float[] _chegada;
    private int _posicaoChegada;
    private int _faltam;

    private readonly float[] _reduzidas = new float[Janela];
    private int _posicao;
    private int _cheias;

    private readonly double[] _peso = new double[Janela];
    private readonly double[] _pesoAtraso = new double[Ordem + 1];
    private readonly double[] _trecho = new double[Janela];
    private readonly double[] _correlacao = new double[Ordem + 1];
    private readonly double[] _polinomio = new double[Ordem + 1];
    private readonly double[] _anterior = new double[Ordem + 1];
    private readonly Complex[] _raizes = new Complex[Ordem];
    private readonly Complex[] _graves;
    private readonly Complex[] _medios;
    private readonly Complex[] _agudos;

    // Passa-altas de 4 kHz, para o chiado.
    private readonly double _b0, _b1, _a1, _a2;
    private double _z1, _z2, _energiaAguda, _energia;

    private Tom _ultimo;

    public AnaliseTom(int taxa)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(taxa, TaxaAlvo);
        _fator = taxa / TaxaAlvo;
        _taxa = (double)taxa / _fator;
        _esquecer = 1 - Math.Exp(-1 / (0.012 * taxa));
        _filtro = CriarFiltro(_fator);
        _chegada = new float[_filtro.Length * 2];
        _faltam = _fator;

        for (int i = 0; i < Janela; i++)
        {
            _peso[i] = 0.54 - 0.46 * Math.Cos(Math.Tau * i / (Janela - 1));
        }

        // Alarga de leve as ressonâncias: em voz aguda, a predição se prenderia às harmônicas.
        for (int i = 0; i <= Ordem; i++)
        {
            _pesoAtraso[i] = Math.Exp(-0.5 * Math.Pow(Math.Tau * 40 / _taxa * i, 2));
        }

        _graves = Faixa(150, 500);
        _medios = Faixa(600, 1200);
        _agudos = Faixa(1500, 2900);

        // Com taxa de 8 kHz não existe nada acima de 4: o filtro zera tudo.
        if (taxa > 2 * 4000)
        {
            double w = Math.Tau * 4000 / taxa, q = Math.Sin(w) / Math.Sqrt(2), a0 = 1 + q;
            (_b0, _b1, _a1, _a2) = ((1 + Math.Cos(w)) / 2 / a0, -(1 + Math.Cos(w)) / a0, -2 * Math.Cos(w) / a0, (1 - q) / a0);
        }
    }

    /// <summary>
    /// F1 e F2 da última medida, em Hz; zero se não achou.
    /// </summary>
    public (double F1, double F2) Ressonancias { get; private set; }

    public void Juntar(float amostra)
    {
        if (!float.IsFinite(amostra))
        {
            amostra = 0;
        }

        double aguda = _b0 * amostra + _z1;
        _z1 = _b1 * amostra - _a1 * aguda + _z2;
        _z2 = _b0 * amostra - _a2 * aguda;
        _energiaAguda += (aguda * aguda - _energiaAguda) * _esquecer;
        _energia += ((double)amostra * amostra - _energia) * _esquecer;

        _chegada[_posicaoChegada] = _chegada[_posicaoChegada + _filtro.Length] = amostra;
        _posicaoChegada = (_posicaoChegada + 1) % _filtro.Length;

        if (--_faltam == 0)
        {
            _faltam = _fator;
            float soma = 0;

            for (int i = 0; i < _filtro.Length; i++)
            {
                soma += _filtro[i] * _chegada[_posicaoChegada + i];
            }

            _reduzidas[_posicao] = soma;
            _posicao = (_posicao + 1) % Janela;
            _cheias = Math.Min(_cheias + 1, Janela);
        }
    }

    public Tom Medir()
    {
        Ressonancias = default;
        _ultimo = Classificar();
        return _ultimo;
    }

    /// <summary>
    /// Apaga as amostras guardadas.
    /// </summary>
    public void Limpar()
    {
        Array.Clear(_chegada);
        Array.Clear(_reduzidas);
        Array.Clear(_trecho);
        (_posicao, _cheias, _posicaoChegada, _faltam) = (0, 0, 0, _fator);
        (_z1, _z2, _energiaAguda, _energia) = (0, 0, 0, 0);
        _ultimo = Tom.Incerto;
        Ressonancias = default;
    }

    private Tom Classificar()
    {
        if (_energia > 0 && _energiaAguda > _energia * (_ultimo == Tom.Chiado ? ParteChiado - 0.1 : ParteChiado))
        {
            return Tom.Chiado;
        }

        // Precisa da janela cheia: com menos, as medidas saltam.
        if (_cheias < Janela || !Predizer())
        {
            return Tom.Incerto;
        }

        double medios = Forca(_medios);

        // Em decibéis. Na frente da boca (E, I), F2 é alto e os agudos aparecem; atrás (O, U), somem.
        double tras = 10 * Math.Log10(medios / Forca(_agudos)), grave = 10 * Math.Log10(Forca(_graves) / medios);
        (double f1, double f2) = Ressonancias = AcharRessonancias();

        if (f2 == 0 || (tras > 6.5 && f2 > 1650))
        {
            // Duas ressonâncias juntas foram lidas como uma, e a "segunda" é outra coisa: valem só as faixas.
            return tras < 5 ? Tom.E : grave < -11 ? Tom.A : grave < 7.5 ? Tom.O : Tom.U;
        }

        if (tras < 3 && f2 < 1500)
        {
            return f1 < 600 ? Tom.E : Tom.A;
        }

        // Com a boca mais aberta, F1 alto, o limite do E sobe: é o caminho entre o É e o A.
        if (f2 > 1600 + Math.Max(0, f1 - 600) * 0.6 - Preferir(Tom.E, 2))
        {
            return Tom.E;
        }

        if (f1 > 620 - Preferir(Tom.A, 1) && f2 > 1020 - Preferir(Tom.A, 1))
        {
            return Tom.A;
        }

        return f1 < 385 + Preferir(Tom.U, 0.5) || (f1 < 430 && grave > 7.5) ? Tom.U : Tom.O;
    }

    private double Preferir(Tom tom, double vezes)
    {
        return _ultimo == tom ? Folga * vezes : 0;
    }

    /// <summary>
    /// Predição linear por autocorrelação (Levinson-Durbin).
    /// </summary>
    /// <returns>False para silêncio ou ruído.</returns>
    private bool Predizer()
    {
        double antes = _reduzidas[_posicao];

        for (int i = 0; i < Janela; i++)
        {
            double valor = _reduzidas[(_posicao + i) % Janela];
            _trecho[i] = (valor - Realce * antes) * _peso[i];
            antes = valor;
        }

        for (int atraso = 0; atraso <= Ordem; atraso++)
        {
            double soma = 0;

            for (int i = atraso; i < Janela; i++)
            {
                soma += _trecho[i] * _trecho[i - atraso];
            }

            _correlacao[atraso] = soma * _pesoAtraso[atraso];
        }

        if (_correlacao[0] < 1e-12)
        {
            return false;
        }

        _correlacao[0] *= 1.001;
        double sobra = _correlacao[0];
        Array.Clear(_polinomio);
        _polinomio[0] = 1;

        for (int i = 1; i <= Ordem; i++)
        {
            double soma = 0;

            for (int j = 0; j < i; j++)
            {
                soma += _polinomio[j] * _correlacao[i - j];
            }

            double k = -soma / sobra;
            _polinomio.CopyTo(_anterior, 0);

            for (int j = 1; j < i; j++)
            {
                _polinomio[j] = _anterior[j] + k * _anterior[i - j];
            }

            _polinomio[i] = k;
            sobra *= 1 - k * k;
        }

        return sobra < _correlacao[0] * SobraMaxima;
    }

    /// <summary>
    /// Média da energia que a predição dá à faixa.
    /// </summary>
    private double Forca(Complex[] faixa)
    {
        double soma = 0;

        foreach (Complex ponto in faixa)
        {
            Complex valor = _polinomio[Ordem];

            for (int i = Ordem - 1; i >= 0; i--)
            {
                valor = valor * ponto + _polinomio[i];
            }

            soma += 1 / (valor.Real * valor.Real + valor.Imaginary * valor.Imaginary);
        }

        return soma / faixa.Length;
    }

    /// <summary>
    /// As raízes do polinômio (método de Aberth): o ângulo dá a frequência, e a distância do centro, a largura.
    /// </summary>
    private (double F1, double F2) AcharRessonancias()
    {
        for (int i = 0; i < Ordem; i++)
        {
            _raizes[i] = Complex.FromPolarCoordinates(0.9, Math.Tau * (i + 0.35) / Ordem);
        }

        for (int vez = 0; vez < 30; vez++)
        {
            double maior = 0;

            for (int i = 0; i < Ordem; i++)
            {
                Complex z = _raizes[i], valor = 1, derivada = 0;

                for (int j = 1; j <= Ordem; j++)
                {
                    derivada = derivada * z + valor;
                    valor = valor * z + _polinomio[j];
                }

                if (derivada == Complex.Zero)
                {
                    continue;
                }

                Complex razao = valor / derivada, outras = 0;

                for (int j = 0; j < Ordem; j++)
                {
                    Complex distancia = z - _raizes[j];

                    if (distancia != Complex.Zero)
                    {
                        // O inverso, sem a divisão completa, que é a parte cara.
                        double tamanho = distancia.Real * distancia.Real + distancia.Imaginary * distancia.Imaginary;
                        outras += new Complex(distancia.Real / tamanho, -distancia.Imaginary / tamanho);
                    }
                }

                Complex passo = razao / (1 - razao * outras);
                _raizes[i] = z - passo;
                maior = Math.Max(maior, Math.Abs(passo.Real) + Math.Abs(passo.Imaginary));
            }

            if (maior < 1e-4)
            {
                break;
            }
        }

        double f1 = double.MaxValue, f2 = double.MaxValue;

        foreach (Complex raiz in _raizes)
        {
            double frequencia = raiz.Phase * _taxa / Math.Tau, largura = -Math.Log(raiz.Magnitude) * _taxa / Math.PI;

            // As largas não são ressonâncias, só acompanham a inclinação do espectro.
            if (frequencia > 150 && largura < 500)
            {
                (f1, f2) = frequencia < f1 ? (frequencia, f1) : (f1, Math.Min(f2, frequencia));
            }
        }

        return f2 < double.MaxValue ? (f1, f2) : default;
    }

    private Complex[] Faixa(int de, int ate)
    {
        const int passo = 50;
        return [.. Enumerable.Range(0, (ate - de) / passo)
            .Select(i => Complex.FromPolarCoordinates(1, -Math.Tau * (de + i * passo) / _taxa))];
    }

    /// <summary>
    /// Passa-baixas para a redução: sem ele, os agudos voltariam como se fossem graves.
    /// </summary>
    private static float[] CriarFiltro(int fator)
    {
        if (fator == 1)
        {
            return [1];
        }

        int total = 10 * fator + 1;
        double[] filtro = [.. Enumerable.Range(0, total).Select(i =>
        {
            double x = (i - total / 2) * 0.9 / fator;
            double onda = x == 0 ? 1 : Math.Sin(Math.PI * x) / (Math.PI * x);
            return onda * (0.54 + 0.46 * Math.Cos(Math.PI * (i - total / 2) / (total / 2 + 1)));
        })];
        double soma = filtro.Sum();
        return [.. filtro.Select(valor => (float)(valor / soma))];
    }
}
