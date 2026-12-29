using Mythos.Proteu.App.Services.Sistema;

namespace Mythos.Proteu.Tests.Apoio;

internal sealed class DialogosFalsos : IDialogos
{
    public bool Resposta { get; set; } = true;

    public string? Imagem { get; set; }

    public string? Avatar { get; set; }

    public string? Destino { get; set; }

    public string? NomeSugerido { get; private set; }

    /// <summary>
    /// Os nomes digitados, um por vez, até um ser aceito. Sem mais nenhum, é como cancelar.
    /// </summary>
    public Queue<string> Digitados { get; } = [];

    public List<string> Recusas { get; } = [];

    public int Perguntas { get; private set; }

    public string? EscolherImagem() => Imagem;

    public string? EscolherAvatar() => Avatar;

    public string? EscolherDestinoAvatar(string nome)
    {
        NomeSugerido = nome;
        return Destino;
    }

    public string? PedirNome(string atual, Func<string, string?> recusar)
    {
        while (Digitados.TryDequeue(out string? nome))
        {
            if (recusar(nome) is not { } motivo)
            {
                return nome;
            }

            Recusas.Add(motivo);
        }

        return null;
    }

    public bool Confirmar(string titulo, string mensagem, string acao)
    {
        Perguntas++;
        return Resposta;
    }
}
