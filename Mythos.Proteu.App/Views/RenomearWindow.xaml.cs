using System.Windows;
using System.Windows.Controls;
using Mythos.Proteu.App.Services.Avatares;

namespace Mythos.Proteu.App.Views;

/// <summary>
/// Pede um nome, e só fecha com um que sirva ou se o usuário cancelar.
/// </summary>
public partial class RenomearWindow : Window
{
    private readonly Func<string, string?> _recusar;

    /// <param name="recusar">Diz por que o nome não serve; null se servir.</param>
    public RenomearWindow(string atual, Func<string, string?> recusar)
    {
        InitializeComponent();
        BarraTitulo.Escurecer(this);
        _recusar = recusar;
        Campo.MaxLength = PacoteAvatar.NomeMaximo;
        Campo.Text = atual;
        Campo.SelectAll();
    }

    /// <summary>
    /// Sem os espaços das pontas.
    /// </summary>
    public string Nome => Campo.Text.Trim();

    private void AoDigitar(object sender, TextChangedEventArgs e)
    {
        Recusa.Content = null;
    }

    private void AoConfirmar(object sender, RoutedEventArgs e)
    {
        if (_recusar(Nome) is { } motivo)
        {
            Recusa.Content = motivo;
            Campo.Focus();
            return;
        }

        DialogResult = true;
    }
}
