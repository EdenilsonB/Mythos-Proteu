using System.Windows;
using Microsoft.Win32;
using Mythos.Proteu.App.Services.Avatares;
using Mythos.Proteu.App.Services.Sistema;

namespace Mythos.Proteu.App.Views;

/// <summary>
/// Os diálogos da janela principal.
/// </summary>
public sealed class Dialogos(Window dona) : IDialogos
{
    private const string FiltroAvatar = "Avatar do Proteu (*" + PacoteAvatar.Extensao + ")|*" + PacoteAvatar.Extensao;

    public string? EscolherImagem()
    {
        OpenFileDialog dialogo = new()
        {
            Title = "Escolher imagem",
            Filter = "Imagens (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg"
        };

        return dialogo.ShowDialog(dona) == true ? dialogo.FileName : null;
    }

    public string? EscolherAvatar()
    {
        OpenFileDialog dialogo = new() { Title = "Importar avatar", Filter = FiltroAvatar };
        return dialogo.ShowDialog(dona) == true ? dialogo.FileName : null;
    }

    public string? EscolherDestinoAvatar(string nome)
    {
        SaveFileDialog dialogo = new()
        {
            Title = "Exportar avatar",
            Filter = FiltroAvatar,
            DefaultExt = PacoteAvatar.Extensao,
            FileName = nome + PacoteAvatar.Extensao
        };

        return dialogo.ShowDialog(dona) == true ? dialogo.FileName : null;
    }

    public string? PedirNome(string atual, Func<string, string?> recusar)
    {
        RenomearWindow janela = new(atual, recusar) { Owner = dona };
        return janela.ShowDialog() == true ? janela.Nome : null;
    }

    public bool Confirmar(string titulo, string mensagem, string acao)
    {
        return new ConfirmacaoWindow(titulo, mensagem, acao) { Owner = dona }.ShowDialog() == true;
    }
}
