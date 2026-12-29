using System.IO;

namespace Mythos.Proteu.App.Services.Sistema;

/// <summary>
/// Só existe <c>--dados &lt;pasta&gt;</c>, que troca a pasta dos dados e isola a instância única, para testes.
/// </summary>
public static class LinhaComando
{
    public const string Dados = "--dados";

    /// <returns>Null para a pasta padrão.</returns>
    /// <exception cref="ArgumentException">Argumento desconhecido ou sem a pasta: nunca abre os dados do usuário por engano.</exception>
    public static string? LerPastaDados(string[] argumentos)
    {
        return argumentos switch
        {
            [] => null,
            [Dados, var pasta] when !string.IsNullOrWhiteSpace(pasta) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(pasta)),
            _ => throw new ArgumentException($"Argumento desconhecido. Use {Dados} <pasta>.")
        };
    }
}
