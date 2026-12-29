namespace Mythos.Proteu.Tests.Apoio;

/// <summary>
/// Uma voz inventada: pulsos, como os das cordas vocais, passando pelas ressonâncias de cada vogal, com um pouco de ruído.
/// </summary>
internal static class VozSintetica
{
    /// <summary>
    /// F1, F2 e F3 de uma voz adulta, em português.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, (double F1, double F2, double F3)> Vogais =
        new Dictionary<string, (double, double, double)>
        {
            ["A"] = (700, 1300, 2550), ["É"] = (550, 2000, 2650), ["Ê"] = (400, 2000, 2650), ["I"] = (280, 2200, 2900),
            ["Ó"] = (550, 850, 2500), ["Ô"] = (430, 850, 2500), ["U"] = (310, 760, 2400)
        };

    /// <param name="altura">Da voz, em Hz: 110 é grave; 220, aguda.</param>
    /// <param name="variacao">Desvio das ressonâncias entre uma pessoa e outra.</param>
    /// <param name="ruido">Em decibéis abaixo da voz.</param>
    public static float[] Vogal(string vogal, double altura, int taxa, double segundos = 0.5, double volume = 0.1,
        double variacao = 0, double ruido = 25, int semente = 1)
    {
        Random acaso = new(semente);
        (double f1, double f2, double f3) = Vogais[vogal];
        double[] som = new double[(int)(taxa * segundos)];
        double fase = 0;

        for (int i = 0; i < som.Length; i++)
        {
            fase += altura * (1 + 0.01 * Math.Sin(Math.Tau * 5 * i / taxa)) / taxa;

            if (fase >= 1)
            {
                // Entre duas amostras: arredondar o pulso mudaria a altura em cada taxa.
                fase--;
                double parte = fase * taxa / altura;
                som[i] += 1 - Math.Min(1, parte);
                som[Math.Max(0, i - 1)] += Math.Min(1, parte);
            }
        }

        // A queda de 12 dB por oitava das cordas vocais e o ganho de 6 dos lábios.
        Queda(som, taxa, 80);
        Queda(som, taxa, 270);

        for (int i = som.Length - 1; i > 0; i--)
        {
            som[i] -= som[i - 1];
        }

        Ressoar(som, taxa, f1 * (1 + Desvio(acaso, variacao)), 70);
        Ressoar(som, taxa, f2 * (1 + Desvio(acaso, variacao)), 100);
        Ressoar(som, taxa, f3 * (1 + Desvio(acaso, variacao)), 150);
        Ressoar(som, taxa, 3600, 250);
        return Acabar(som, volume, ruido, acaso);
    }

    /// <summary>
    /// Ruído só na faixa pedida: de 4,5 a 7,5 kHz soa como S; de zero à metade da taxa, como um ventilador.
    /// </summary>
    public static float[] Ruido(double de, double ate, int taxa, double segundos = 0.5, double volume = 0.05)
    {
        Random acaso = new(2);
        double[] som = new double[(int)(taxa * segundos)];

        for (double hz = de; hz < ate; hz += 23)
        {
            double fase = acaso.NextDouble() * Math.Tau;

            for (int i = 0; i < som.Length; i++)
            {
                som[i] += Math.Sin(fase + Math.Tau * hz * i / taxa);
            }
        }

        return Acabar(som, volume, 60, acaso);
    }

    private static double Desvio(Random acaso, double variacao)
    {
        return (acaso.NextDouble() * 2 - 1) * variacao;
    }

    private static void Queda(double[] som, int taxa, double hz)
    {
        double a = Math.Exp(-Math.Tau * hz / taxa), y = 0;

        for (int i = 0; i < som.Length; i++)
        {
            som[i] = y = som[i] + a * y;
        }
    }

    private static void Ressoar(double[] som, int taxa, double hz, double largura)
    {
        double r = Math.Exp(-Math.PI * largura / taxa), c = 2 * r * Math.Cos(Math.Tau * hz / taxa), y1 = 0, y2 = 0;

        for (int i = 0; i < som.Length; i++)
        {
            (y1, y2) = (som[i] + c * y1 - r * r * y2, y1);
            som[i] = y1;
        }
    }

    private static float[] Acabar(double[] som, double volume, double ruido, Random acaso)
    {
        double rms = Math.Sqrt(som.Average(valor => valor * valor)), sujeira = Math.Pow(10, -ruido / 20) * Math.Sqrt(3);
        return [.. som.Select(valor => (float)(volume * (valor / rms + (acaso.NextDouble() * 2 - 1) * sujeira)))];
    }
}
