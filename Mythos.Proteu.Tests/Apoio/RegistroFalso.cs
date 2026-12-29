using Mythos.Proteu.App.Services.Componente;

namespace Mythos.Proteu.Tests.Apoio;

/// <summary>
/// No lugar do registro do Windows, que os testes nunca tocam.
/// </summary>
public sealed class RegistroFalso : IRegistroComponente
{
    public string? Arquivo { get; set; }

    public string? Ler() => Arquivo;

    public void Gravar(string arquivo) => Arquivo = arquivo;

    public void Apagar() => Arquivo = null;
}
