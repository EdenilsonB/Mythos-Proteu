using System.Runtime.InteropServices;
using Mythos.Proteu.App.Services.Audio;
using Mythos.Proteu.Tests.Apoio;

namespace Mythos.Proteu.Tests.Audio;

public class AnaliseTomTests
{
    /// <returns>A parte das medidas, uma a cada 20 ms, que deu cada tom.</returns>
    internal static Dictionary<Tom, double> Ouvir(float[] som, int taxa)
    {
        AnaliseTom analise = new(taxa);
        List<Tom> tons = [];

        for (int i = 0; i < som.Length; i++)
        {
            analise.Juntar(som[i]);

            if (i > taxa / 10 && i % (taxa / 50) == 0)
            {
                tons.Add(analise.Medir());
            }
        }

        return tons.GroupBy(tom => tom).ToDictionary(grupo => grupo.Key, grupo => (double)grupo.Count() / tons.Count);
    }

    public static TheoryData<string, Tom, double, int> Vogais()
    {
        TheoryData<string, Tom, double, int> casos = [];

        foreach ((string vogal, Tom tom) in new[]
            { ("A", Tom.A), ("É", Tom.E), ("Ê", Tom.E), ("I", Tom.E), ("Ó", Tom.O), ("Ô", Tom.O), ("U", Tom.U) })
        {
            foreach (int taxa in new[] { 16000, 44100, 48000 })
            {
                casos.Add(vogal, tom, 110, taxa);
                casos.Add(vogal, tom, 220, taxa);
            }
        }

        return casos;
    }

    [Theory]
    [MemberData(nameof(Vogais))]
    public void Reconhece_a_vogal_em_qualquer_taxa(string vogal, Tom tom, double altura, int taxa)
    {
        Dictionary<Tom, double> tons = Ouvir(VozSintetica.Vogal(vogal, altura, taxa), taxa);

        Assert.True(tons.GetValueOrDefault(tom) > 0.85, string.Join(", ", tons));
    }

    [Theory]
    [InlineData(0.002)]
    [InlineData(0.02)]
    [InlineData(0.3)]
    public void Volume_nao_muda_o_tom(double volume)
    {
        Assert.True(Ouvir(VozSintetica.Vogal("I", 150, 48000, volume: volume), 48000).GetValueOrDefault(Tom.E) > 0.95);
        Assert.True(Ouvir(VozSintetica.Vogal("Ô", 150, 48000, volume: volume), 48000).GetValueOrDefault(Tom.O) > 0.95);
    }

    [Theory]
    [InlineData(16000, 7800)]
    [InlineData(44100, 9000)]
    [InlineData(48000, 9000)]
    public void Chiado_e_reconhecido(int taxa, double ate)
    {
        Assert.True(Ouvir(VozSintetica.Ruido(4500, ate, taxa), taxa).GetValueOrDefault(Tom.Chiado) > 0.95);
    }

    [Fact]
    public void Silencio_e_ruido_grave_nao_tem_tom()
    {
        Assert.Equal(1, Ouvir(new float[9600], 48000)[Tom.Incerto]);
        Assert.True(Ouvir(VozSintetica.Ruido(50, 4000, 16000), 16000).GetValueOrDefault(Tom.Incerto) > 0.9);
    }

    [Fact]
    public void Amostra_invalida_nao_estraga_as_seguintes()
    {
        AnaliseTom analise = new(48000);
        analise.Juntar(float.NaN);
        analise.Juntar(float.PositiveInfinity);

        foreach (float amostra in VozSintetica.Vogal("A", 110, 48000))
        {
            analise.Juntar(amostra);
        }

        Assert.Equal(Tom.A, analise.Medir());
    }

    [Fact]
    public void Limpar_esquece_o_que_ouviu()
    {
        AnaliseTom analise = new(48000);

        foreach (float amostra in VozSintetica.Vogal("A", 110, 48000))
        {
            analise.Juntar(amostra);
        }

        Assert.Equal(Tom.A, analise.Medir());
        analise.Limpar();
        Assert.Equal(Tom.Incerto, analise.Medir());
        Assert.Equal(default, analise.Ressonancias);

        // Nenhuma amostra continua na memória.
        foreach (System.Reflection.FieldInfo campo in typeof(AnaliseTom).GetFields(
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
        {
            if (campo.Name is "_chegada" or "_reduzidas" or "_trecho")
            {
                Assert.All(((Array)campo.GetValue(analise)!).Cast<object>(), valor => Assert.Equal(0, Convert.ToDouble(valor)));
            }
        }
    }

    [Fact]
    public void Medidor_da_volume_e_tom_de_estereo_sem_alocar()
    {
        MedidorSom medidor = new(32, true, 2, 48000);
        float[] voz = VozSintetica.Vogal("I", 110, 48000);
        float[] estereo = [.. voz.SelectMany(valor => new[] { valor, valor })];
        Assert.Null(medidor.Ler());

        for (int vez = 0; vez < 3; vez++)
        {
            medidor.Juntar(MemoryMarshal.AsBytes<float>(estereo));
            _ = medidor.Ler();
        }

        long antes = GC.GetAllocatedBytesForCurrentThread();
        medidor.Juntar(MemoryMarshal.AsBytes<float>(estereo));
        Som? som = medidor.Ler();
        long alocado = GC.GetAllocatedBytesForCurrentThread() - antes;

        Assert.Equal(0, alocado);
        Assert.Equal(Tom.E, som!.Value.Tom);
        Assert.Equal(0.1, som.Value.Nivel, 0.01);
        Assert.Null(medidor.Ler());

        medidor.JuntarSilencio(480);
        Assert.Equal(new Som(0, Tom.Incerto), medidor.Ler());
    }
}
