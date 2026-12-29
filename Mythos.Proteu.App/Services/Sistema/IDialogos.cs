namespace Mythos.Proteu.App.Services.Sistema;

public interface IDialogos
{
    /// <returns>Null se o usuário cancelou.</returns>
    string? EscolherImagem();

    /// <returns>O arquivo .proteu; null se o usuário cancelou.</returns>
    string? EscolherAvatar();

    /// <param name="nome">Do avatar, sugerido para o arquivo.</param>
    /// <returns>Null se o usuário cancelou.</returns>
    string? EscolherDestinoAvatar(string nome);

    /// <param name="recusar">Diz por que o nome não serve; null se servir. Até lá, o diálogo continua aberto.</param>
    /// <returns>Null se o usuário cancelou.</returns>
    string? PedirNome(string atual, Func<string, string?> recusar);

    bool Confirmar(string titulo, string mensagem, string acao);
}
