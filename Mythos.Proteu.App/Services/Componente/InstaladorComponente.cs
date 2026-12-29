using System.IO;

namespace Mythos.Proteu.App.Services.Componente;

public enum SituacaoComponente
{
    NaoInstalado,

    /// <summary>Instalado, mas de outra versão ou com arquivo faltando ou alterado.</summary>
    Diferente,

    Instalado
}

/// <summary>
/// Confere, instala e remove o componente. Cada versão fica na própria pasta: a antiga pode estar em uso pelo Windows, que só
/// passa para a nova quando o serviço de câmera recomeça.
/// </summary>
/// <param name="raiz">Pasta das versões.</param>
public sealed class InstaladorComponente(IRegistroComponente registro, string raiz)
{
    /// <summary>
    /// Em Arquivos de Programas: o serviço lê, e só administrador grava.
    /// </summary>
    public static string RaizPadrao { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Mythos Proteu", "Camera");

    public static InstaladorComponente Padrao { get; } = new(new RegistroWindows(), RaizPadrao);

    public string PastaAtual => Path.Combine(raiz, ArquivosComponente.Versao.ToString());

    private string ArquivoAtual => Path.Combine(PastaAtual, ArquivosComponente.Principal);

    /// <summary>
    /// Há pasta de alguma versão, mesmo sem registro: uma remoção com o componente em uso deixa os arquivos para depois.
    /// </summary>
    public bool TemRestos => ListarVersoes().Count > 0;

    public SituacaoComponente Conferir()
    {
        if (registro.Ler() is not { } registrado)
        {
            return SituacaoComponente.NaoInstalado;
        }

        return MesmoCaminho(registrado, ArquivoAtual) && ArquivosComponente.Nomes.All(EstaIgual)
            ? SituacaoComponente.Instalado
            : SituacaoComponente.Diferente;
    }

    /// <exception cref="IOException">A mesma versão, com outro conteúdo, está em uso.</exception>
    public void Instalar()
    {
        Directory.CreateDirectory(PastaAtual);

        foreach (string nome in ArquivosComponente.Nomes.Where(nome => !EstaIgual(nome)))
        {
            File.WriteAllBytes(Path.Combine(PastaAtual, nome), ArquivosComponente.Ler(nome));
        }

        registro.Gravar(ArquivoAtual);

        // As outras saem se ninguém as estiver usando.
        foreach (string pasta in ListarVersoes().Where(pasta => !MesmoCaminho(pasta, PastaAtual)))
        {
            ApagarVersao(pasta);
        }
    }

    /// <summary>
    /// Tira do registro e apaga os arquivos do Proteu, de todas as versões. Não toca em mais nada.
    /// </summary>
    /// <returns>False se sobrou algum em uso.</returns>
    public bool Remover()
    {
        registro.Apagar();
        bool completo = ListarVersoes().Select(ApagarVersao).ToList().TrueForAll(apagou => apagou);

        if (completo)
        {
            ApagarSeVazia(raiz);

            if (Path.GetDirectoryName(raiz) is { } programa)
            {
                ApagarSeVazia(programa);
            }
        }

        return completo;
    }

    private bool EstaIgual(string nome)
    {
        string arquivo = Path.Combine(PastaAtual, nome);
        return File.Exists(arquivo) && File.ReadAllBytes(arquivo).AsSpan().SequenceEqual(ArquivosComponente.Ler(nome));
    }

    /// <summary>
    /// Só pastas com nome de versão e com algum arquivo do componente.
    /// </summary>
    private List<string> ListarVersoes()
    {
        return !Directory.Exists(raiz) ? [] : [.. Directory.EnumerateDirectories(raiz)
            .Where(pasta => Version.TryParse(Path.GetFileName(pasta), out _) &&
                ArquivosComponente.Nomes.Any(nome => File.Exists(Path.Combine(pasta, nome))))];
    }

    private static bool ApagarVersao(string pasta)
    {
        try
        {
            // O principal por último: em uso, ele falha e mantém a pasta reconhecível para a próxima vez.
            foreach (string nome in ArquivosComponente.Nomes.Reverse())
            {
                File.Delete(Path.Combine(pasta, nome));
            }

            ApagarSeVazia(pasta);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static void ApagarSeVazia(string pasta)
    {
        if (Directory.Exists(pasta) && !Directory.EnumerateFileSystemEntries(pasta).Any())
        {
            Directory.Delete(pasta);
        }
    }

    private static bool MesmoCaminho(string a, string b)
    {
        return a.Equals(b, StringComparison.OrdinalIgnoreCase);
    }
}
