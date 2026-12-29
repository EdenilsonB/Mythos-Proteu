using System.IO;
using System.Windows.Media.Imaging;
using Mythos.Proteu.App.Avatar;

namespace Mythos.Proteu.App.Services.Avatares;

/// <summary>
/// Os avatares do programa e os importados, que ficam na pasta de dados, um arquivo .proteu cada, com o nome do avatar.
/// </summary>
public sealed class AvataresService(string pastaDados, ColecaoAvatares embutidos)
{
    private readonly string _pasta = Path.Combine(pastaDados, "Avatares");

    // As leituras são feitas em outras threads, e o Windows não troca nem apaga um arquivo aberto.
    private readonly Lock _acesso = new();

    /// <summary>
    /// Os do programa, em ordem.
    /// </summary>
    public IReadOnlyList<string> Embutidos => embutidos.Nomes;

    /// <summary>
    /// Em ordem. Só pelos nomes, sem abrir: um estragado aparece aqui.
    /// </summary>
    public IReadOnlyList<string> Importados()
    {
        try
        {
            return [.. new DirectoryInfo(_pasta).EnumerateFiles("*" + PacoteAvatar.Extensao)
                .Select(arquivo => Path.GetFileNameWithoutExtension(arquivo.Name))
                .Where(nome => nome == PacoteAvatar.LimparNome(nome) && !EhEmbutido(nome)).Order(StringComparer.CurrentCultureIgnoreCase)];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>
    /// Demora: fora da thread da interface.
    /// </summary>
    /// <exception cref="AvatarInvalidoException">O importado sumiu ou está estragado.</exception>
    public DesenhoAvatar Carregar(string nome)
    {
        return EhEmbutido(nome) ? embutidos.Carregar(nome) : PacoteAvatar.Usar(() => new DesenhoAvatar(Ler(nome).Abrir));
    }

    /// <summary>
    /// O rosto, com o fundo transparente. Demora: fora da thread da interface.
    /// </summary>
    /// <exception cref="AvatarInvalidoException"/>
    public BitmapSource Miniatura(string nome)
    {
        return EhEmbutido(nome) ? embutidos.Miniatura(nome) : PacoteAvatar.Usar(() => DesenhoAvatar.Miniatura(Ler(nome).Abrir));
    }

    /// <returns>O nome de um importado igual a este, sem diferença de maiúsculas; null se não houver.</returns>
    public string? Existente(string nome)
    {
        return Importados().FirstOrDefault(importado => importado.Equals(nome, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// O próprio nome ou, se já houver um avatar com ele, "nome 2", "nome 3"...
    /// </summary>
    public string NomeLivre(string nome)
    {
        string livre = nome;

        for (int numero = 2; EhEmbutido(livre) || Existente(livre) is not null; numero++)
        {
            string fim = " " + numero;
            livre = PacoteAvatar.Encurtar(nome, PacoteAvatar.NomeMaximo - fim.Length) + fim;
        }

        return livre;
    }

    /// <summary>
    /// Substitui o importado que tiver o nome.
    /// </summary>
    /// <param name="substituir">False se não deveria haver um: então, se houver, falha.</param>
    /// <exception cref="AvatarInvalidoException">O Windows não deixou; o que havia continua.</exception>
    public void Guardar(PacoteAvatar pacote, string nome, bool substituir = true)
    {
        string caminho = Caminho(nome);

        lock (_acesso)
        {
            Gravar(pacote, nome, caminho, "Não foi possível guardar o avatar na pasta do Proteu.", substituir);
        }
    }

    /// <summary>
    /// Só o importado, e só o nome do arquivo, que é o que vale. Não substitui outro.
    /// </summary>
    /// <returns>False se o Windows não deixou ou se o nome já é de outro: nada muda.</returns>
    public bool Renomear(string nome, string novo)
    {
        string origem = Caminho(nome), destino = Caminho(novo);

        if (EhEmbutido(novo))
        {
            return false;
        }

        try
        {
            lock (_acesso)
            {
                File.Move(origem, destino);
            }

            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// O nome do arquivo passa a ser o do avatar dentro dele. O daqui não muda.
    /// </summary>
    /// <exception cref="AvatarInvalidoException"/>
    public void Exportar(string nome, string destino)
    {
        string arquivo = Path.GetFileName(destino);
        string semExtensao = arquivo.EndsWith(PacoteAvatar.Extensao, StringComparison.OrdinalIgnoreCase) ? arquivo[..^PacoteAvatar.Extensao.Length] : arquivo;
        PacoteAvatar pacote = EhEmbutido(nome) ? PacoteAvatar.Juntar(nome, camada => embutidos.Abrir(nome, camada)) : Ler(nome);
        Gravar(pacote, PacoteAvatar.LimparNome(semExtensao, nome), destino, "Não foi possível gravar o arquivo nesse lugar.");
    }

    /// <returns>False se o Windows não deixou.</returns>
    public bool Remover(string nome)
    {
        string caminho = Caminho(nome);

        try
        {
            lock (_acesso)
            {
                File.Delete(caminho);
            }

            return true;
        }
        catch (DirectoryNotFoundException)
        {
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private PacoteAvatar Ler(string nome)
    {
        lock (_acesso)
        {
            return PacoteAvatar.Ler(Caminho(nome));
        }
    }

    /// <summary>
    /// Sem diferença de maiúsculas.
    /// </summary>
    public bool EhEmbutido(string nome) => embutidos.Nomes.Contains(nome, StringComparer.OrdinalIgnoreCase);

    // Nunca sai da pasta dos avatares.
    private string Caminho(string nome)
    {
        return nome == PacoteAvatar.LimparNome(nome) ? Path.Combine(_pasta, nome + PacoteAvatar.Extensao)
            : throw new ArgumentException("Nome de avatar inválido.");
    }

    /// <summary>
    /// Grava ao lado e troca: uma queda no meio não deixa um arquivo pela metade.
    /// </summary>
    private static void Gravar(PacoteAvatar pacote, string nome, string destino, string falha, bool substituir = true)
    {
        string novo = Path.Combine(Path.GetDirectoryName(destino)!, Path.GetRandomFileName() + ".novo");

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destino)!);

            using (FileStream saida = new(novo, FileMode.CreateNew, FileAccess.ReadWrite))
            {
                pacote.Gravar(saida, nome);
                saida.Flush(flushToDisk: true);
            }

            File.Move(novo, destino, substituir);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Apagar(novo);
            throw new AvatarInvalidoException(falha, e);
        }
    }

    private static void Apagar(string arquivo)
    {
        try
        {
            File.Delete(arquivo);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Não aparece na lista: só ocupa espaço.
        }
    }
}
