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

    bool Confirmar(string titulo, string mensagem, string acao);
}
