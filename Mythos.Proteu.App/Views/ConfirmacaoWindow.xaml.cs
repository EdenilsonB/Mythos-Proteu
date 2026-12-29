using System.Windows;

namespace Mythos.Proteu.App.Views;

/// <summary>
/// Pergunta com uma ação e "Cancelar".
/// </summary>
public partial class ConfirmacaoWindow : Window
{
    public ConfirmacaoWindow(string titulo, string mensagem, string acao)
    {
        InitializeComponent();
        BarraTitulo.Escurecer(this);
        Title = titulo;
        Mensagem.Text = mensagem;
        Acao.Content = acao;
    }

    private void AoConfirmar(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }
}
