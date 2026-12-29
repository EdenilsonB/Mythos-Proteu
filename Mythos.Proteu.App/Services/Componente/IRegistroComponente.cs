namespace Mythos.Proteu.App.Services.Componente;

/// <summary>
/// Onde o Windows procura o componente.
/// </summary>
public interface IRegistroComponente
{
    /// <returns>Caminho do arquivo registrado, ou null.</returns>
    string? Ler();

    void Gravar(string arquivo);

    void Apagar();
}
