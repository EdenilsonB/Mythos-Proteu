using System.IO;
using System.Reflection;
using Mythos.Proteu.Camera.Fonte;

namespace Mythos.Proteu.App.Services.Componente;

/// <summary>
/// O componente que vai dentro deste programa.
/// </summary>
public static class ArquivosComponente
{
    public const string Principal = "Mythos.Proteu.Camera.comhost.dll";

    /// <summary>
    /// Todos os que a instalação grava e os únicos que a remoção apaga.
    /// </summary>
    public static readonly IReadOnlyList<string> Nomes =
    [
        Principal,
        "Mythos.Proteu.Camera.dll",
        "Mythos.Proteu.Camera.deps.json",
        "Mythos.Proteu.Camera.runtimeconfig.json"
    ];

    public static Version Versao { get; } = LerVersao();

    public static byte[] Ler(string nome)
    {
        using Stream origem = Assembly.GetExecutingAssembly().GetManifestResourceStream("Componente/" + nome) ??
            throw new InvalidOperationException($"O programa está incompleto: falta {nome}.");
        byte[] dados = new byte[origem.Length];
        origem.ReadExactly(dados);
        return dados;
    }

    private static Version LerVersao()
    {
        Version versao = typeof(Ativador).Assembly.GetName().Version!;
        return new Version(versao.Major, versao.Minor, versao.Build);
    }
}
