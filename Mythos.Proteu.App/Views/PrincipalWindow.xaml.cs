using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Mythos.Proteu.App.Avatar;
using Mythos.Proteu.App.Services.Audio;
using Mythos.Proteu.App.Services.Avatares;
using Mythos.Proteu.App.Services.Camera;
using Mythos.Proteu.App.Services.Componente;
using Mythos.Proteu.App.Services.Configuracoes;
using Mythos.Proteu.App.Services.Fundos;
using Mythos.Proteu.App.ViewModels;
using Mythos.Proteu.Camera.Quadros;

namespace Mythos.Proteu.App.Views;

/// <summary>
/// A única janela do programa. Fechá-la desliga a câmera.
/// </summary>
public partial class PrincipalWindow : Window
{
    // O Windows remove a câmera sozinho quando o programa acaba: não vale prender o fechamento por ele.
    private static readonly TimeSpan LimiteEncerrar = TimeSpan.FromSeconds(5);

    private static readonly TimeSpan PassoMedidor = TimeSpan.FromMilliseconds(50);

    private readonly Transmissao _transmissao;
    private readonly EscutaMicrofone _escuta;
    private readonly DispatcherTimer _medidor = new() { Interval = PassoMedidor };
    private PrincipalViewModel _viewModel = null!;
    private bool _encerrando;
    private bool _encerrada;

    private PrincipalWindow(Transmissao transmissao, EscutaMicrofone escuta)
    {
        (_transmissao, _escuta) = (transmissao, escuta);
        InitializeComponent();
        BarraTitulo.Escurecer(this);
        StateChanged += (_, _) => _viewModel.MostrarPrevia(WindowState != WindowState.Minimized);
        _medidor.Tick += (_, _) => _viewModel.AtualizarVolume();
        _medidor.Start();
    }

    /// <param name="audio">Null para os microfones do Windows.</param>
    public static PrincipalWindow Criar(string pastaDados, IFonteAudio? audio = null)
    {
        // Só a do serviço: outra, na sessão do usuário, não é da câmera.
        Transmissao transmissao = new(() => MemoriaQuadros.Abrir(MemoriaQuadros.EspacoServico + MemoriaQuadros.NomePadrao));
        audio ??= new FonteWasapi();
        EscutaMicrofone escuta = new(audio);
        PrincipalWindow janela = new(transmissao, escuta);
        janela._viewModel = new PrincipalViewModel(new ConfiguracaoService(pastaDados),
            new AvataresService(pastaDados, ColecaoAvatares.Embutida), new FundosService(pastaDados), new CameraVirtual(), transmissao, audio, escuta,
            InstaladorComponente.Padrao, new PassoElevado().PedirAsync, new Dialogos(janela));
        janela.DataContext = janela._viewModel;
        return janela;
    }

    public void TrazerParaFrente()
    {
        if (_encerrando)
        {
            return;
        }

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Show();
        Activate();
    }

    public void EncerrarSemPerguntar()
    {
        _encerrada = true;
    }

    protected override async void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);

        if (_encerrada || e.Cancel)
        {
            return;
        }

        e.Cancel = true;

        if (_encerrando || !_viewModel.PodeFechar())
        {
            return;
        }

        _encerrando = true;
        IsEnabled = false;

        // Fechar de novo só é permitido depois que este fechamento, cancelado, terminar.
        await Dispatcher.Yield();
        await Task.WhenAny(_viewModel.EncerrarAsync(), Task.Delay(LimiteEncerrar));
        _encerrada = true;
        Close();
    }

    // Um microfone ligado com o programa aberto aparece quando a lista é aberta.
    private void AoAbrirMicrofones(object? sender, EventArgs e)
    {
        _ = _viewModel.ListarMicrofonesAsync();
    }

    // Com a lista fechada, a roda trocaria o avatar sem querer: a câmera pode estar ligada.
    private void AoGirarRodaNoAvatar(object sender, MouseWheelEventArgs e)
    {
        e.Handled = sender is ComboBox { IsDropDownOpen: false };
    }

    private void AoAbrirOpcoes(object sender, RoutedEventArgs e)
    {
        Button botao = (Button)sender;
        botao.ContextMenu.PlacementTarget = botao;
        botao.ContextMenu.Placement = PlacementMode.Bottom;
        botao.ContextMenu.IsOpen = true;
    }

    // Abrir o menu de um fundo não o escolhe: a câmera pode estar ligada.
    private void AoApertarBotaoDireito(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        _medidor.Stop();
        _escuta.Dispose();
        _transmissao.Dispose();
    }
}
