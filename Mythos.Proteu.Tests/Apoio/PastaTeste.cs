using System.IO;

namespace Mythos.Proteu.Tests.Apoio;

/// <summary>
/// Pasta temporária de um teste, apagada no fim.
/// </summary>
public sealed class PastaTeste : IDisposable
{
    public string Caminho { get; } = Directory.CreateTempSubdirectory("proteu-teste-").FullName;

    public string Em(params string[] partes) => Path.Combine([Caminho, .. partes]);

    public void Dispose()
    {
        Directory.Delete(Caminho, recursive: true);
    }
}
