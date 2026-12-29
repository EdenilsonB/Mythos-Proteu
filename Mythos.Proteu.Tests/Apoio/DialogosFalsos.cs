using Mythos.Proteu.App.Services.Sistema;

namespace Mythos.Proteu.Tests.Apoio;

internal sealed class DialogosFalsos : IDialogos
{
    public bool Resposta { get; set; } = true;

    public string? Imagem { get; set; }

    public string? Avatar { get; set; }

    public string? Destino { get; set; }

    public string? NomeSugerido { get; private set; }

    public int Perguntas { get; private set; }

    public string? EscolherImagem() => Imagem;

    public string? EscolherAvatar() => Avatar;

    public string? EscolherDestinoAvatar(string nome)
    {
        NomeSugerido = nome;
        return Destino;
    }

    public bool Confirmar(string titulo, string mensagem, string acao)
    {
        Perguntas++;
        return Resposta;
    }
}
