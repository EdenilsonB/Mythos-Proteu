using System.IO;
using System.Reflection;
using System.Windows.Media.Imaging;

namespace Mythos.Proteu.App.Avatar;

/// <summary>
/// Os avatares que vão dentro do programa. Não guarda nenhum desenho: cada um ocupa uns 25 MB, e quem o pede é o dono dele.
/// </summary>
/// <param name="abrir">Um arquivo de um avatar, por nome do avatar e do arquivo; null se não existir.</param>
public sealed class ColecaoAvatares(IEnumerable<string> nomes, Func<string, string, Stream?> abrir)
{
    public const string Padrao = "generico1";

    private const string Prefixo = "Avatar/";

    private static readonly Assembly Programa = typeof(ColecaoAvatares).Assembly;

    /// <summary>
    /// Os que vão dentro do programa: cada pasta de Avatar\Camadas é um.
    /// </summary>
    public static ColecaoAvatares Embutida { get; } = new(
        Programa.GetManifestResourceNames().Where(recurso => recurso.StartsWith(Prefixo, StringComparison.Ordinal))
            .Select(recurso => recurso.Split('/')).Where(partes => partes.Length == 3).Select(partes => partes[1]).Distinct(),
        (nome, arquivo) => Programa.GetManifestResourceStream($"{Prefixo}{nome}/{arquivo}"));

    /// <summary>
    /// Em ordem.
    /// </summary>
    public IReadOnlyList<string> Nomes { get; } = [.. nomes.Order(StringComparer.Ordinal)];

    /// <summary>
    /// Demora: fora da thread da interface.
    /// </summary>
    public DesenhoAvatar Carregar(string nome) => new(arquivo => Abrir(nome, arquivo));

    /// <summary>
    /// O rosto, com o fundo transparente. Demora: fora da thread da interface.
    /// </summary>
    public BitmapSource Miniatura(string nome) => DesenhoAvatar.Miniatura(arquivo => Abrir(nome, arquivo));

    public Stream Abrir(string nome, string arquivo)
    {
        return abrir(nome, arquivo) ??
            throw new FileNotFoundException($"Falta uma camada do avatar {nome}. Gere as camadas dele de novo.", arquivo);
    }
}
