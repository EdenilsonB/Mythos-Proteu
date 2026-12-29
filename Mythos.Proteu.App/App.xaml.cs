using System.Windows;
using Mythos.Proteu.App.Services.Configuracoes;
using Mythos.Proteu.App.Services.Sistema;
using Mythos.Proteu.App.Views;

namespace Mythos.Proteu.App;

/// <summary>
/// Abre a janela ou, se já houver uma, a traz para a frente.
/// </summary>
public partial class App : Application
{
    private InstanciaUnica? _instancia;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        string pasta;

        try
        {
            pasta = LinhaComando.LerPastaDados(e.Args) ?? ConfiguracaoService.PastaPadrao;
        }
        catch (ArgumentException erro)
        {
            MessageBox.Show(erro.Message, "Mythos Proteu", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        _instancia = new InstanciaUnica(pasta);

        if (!_instancia.Primeira)
        {
            _instancia.ChamarPrimeira();
            Shutdown();
            return;
        }

        PrincipalWindow janela = PrincipalWindow.Criar(pasta);
        MainWindow = janela;
        _instancia.Atender(() => Dispatcher.BeginInvoke(janela.TrazerParaFrente));
        janela.Show();
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        base.OnSessionEnding(e);

        // Com o Windows encerrando, ele mesmo tira a câmera: nada de pergunta no caminho.
        (MainWindow as PrincipalWindow)?.EncerrarSemPerguntar();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instancia?.Dispose();
        base.OnExit(e);
    }
}
