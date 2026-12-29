using Mythos.Proteu.App.Services.Sistema;
using Mythos.Proteu.Tests.Apoio;

namespace Mythos.Proteu.Tests.App;

/// <summary>
/// Linha de comando e instância única.
/// </summary>
public class AberturaTests
{
    [Fact]
    public void Linha_de_comando_so_aceita_a_pasta_de_dados()
    {
        Assert.Null(LinhaComando.LerPastaDados([]));
        Assert.Equal(@"C:\teste", LinhaComando.LerPastaDados(["--dados", @"C:\teste\"]));
        Assert.Throws<ArgumentException>(() => LinhaComando.LerPastaDados(["--dados"]));
        Assert.Throws<ArgumentException>(() => LinhaComando.LerPastaDados(["--dados", " "]));
        Assert.Throws<ArgumentException>(() => LinhaComando.LerPastaDados(["--outro"]));
        Assert.Throws<ArgumentException>(() => LinhaComando.LerPastaDados(["--instalar-componente", "x"]));
    }

    [Fact]
    public void Segunda_instancia_chama_a_primeira()
    {
        using PastaTeste pasta = new();
        using InstanciaUnica primeira = new(pasta.Caminho);
        using InstanciaUnica segunda = new(pasta.Caminho.ToUpperInvariant());
        using InstanciaUnica outraPasta = new(pasta.Em("outra"));
        using ManualResetEventSlim chamada = new();
        primeira.Atender(chamada.Set);

        Assert.True(primeira.Primeira);
        Assert.False(segunda.Primeira);
        Assert.True(outraPasta.Primeira);

        segunda.ChamarPrimeira();
        Assert.True(chamada.Wait(5000));
    }
}
