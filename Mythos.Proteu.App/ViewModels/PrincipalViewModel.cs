using System.Collections.ObjectModel;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mythos.Proteu.App.Avatar;
using Mythos.Proteu.App.Models;
using Mythos.Proteu.App.Services.Audio;
using Mythos.Proteu.App.Services.Avatares;
using Mythos.Proteu.App.Services.Camera;
using Mythos.Proteu.App.Services.Componente;
using Mythos.Proteu.App.Services.Configuracoes;
using Mythos.Proteu.App.Services.Fundos;
using Mythos.Proteu.App.Services.Origens;
using Mythos.Proteu.App.Services.Sistema;
using Mythos.Proteu.Camera.Quadros;

namespace Mythos.Proteu.App.ViewModels;

public enum EstadoCamera
{
    Desligada,
    Mudando,
    Ligada,
    EmUso
}

/// <summary>
/// A janela do programa.
/// </summary>
public sealed partial class PrincipalViewModel : ObservableObject
{
    private readonly ConfiguracaoService _configuracoes;
    private readonly ICameraVirtual _camera;
    private readonly Transmissao _transmissao;
    private readonly IFonteAudio _audio;
    private readonly EscutaMicrofone _escuta;
    private readonly InstaladorComponente _instalador;
    private readonly Func<string, Task<(ResultadoElevacao Resultado, int Codigo)>> _elevar;
    private readonly IDialogos _dialogos;
    private readonly SynchronizationContext _tela;
    private readonly uint[] _quadroPrevia = new uint[FormatoQuadro.Pixels];
    private bool _previaPendente;
    private bool _previaVisivel = true;
    private bool _listando;
    private OrigemAvatar? _avatar;
    private ConfiguracaoProteu _configuracao;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoEstado), nameof(TextoBotao), nameof(Ligada))]
    [NotifyCanExecuteChangedFor(nameof(AlternarCameraCommand), nameof(InstalarCommand), nameof(RemoverCommand))]
    private EstadoCamera _estado;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PrecisaInstalar), nameof(TextoComponente), nameof(TextoInstalar), nameof(PodeRemover))]
    [NotifyCanExecuteChangedFor(nameof(AlternarCameraCommand), nameof(InstalarCommand), nameof(RemoverCommand))]
    private SituacaoComponente _componente;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AlternarCameraCommand), nameof(InstalarCommand), nameof(RemoverCommand))]
    private bool _instalando;

    /// <summary>
    /// Algo deu errado com a câmera ou com o componente.
    /// </summary>
    [ObservableProperty]
    private string? _aviso;

    [ObservableProperty]
    private string? _avisoImagem;

    [ObservableProperty]
    private string? _avisoMicrofone;

    /// <summary>
    /// O avatar, e não a imagem parada.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ModoImagem), nameof(MostraCor), nameof(TextoCor), nameof(CorEscolhida))]
    private bool _modoAvatar;

    /// <summary>
    /// A boca fica fechada e o microfone, solto. Vale até voltar a mexer ou fechar o programa.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoBoca))]
    private bool _bocaParada;

    [ObservableProperty]
    private int _sensibilidade;

    /// <summary>
    /// Da cabeça e do cabelo do avatar, de 0 a 100.
    /// </summary>
    [ObservableProperty]
    private int _movimento;

    /// <summary>
    /// De 0 a 1.
    /// </summary>
    [ObservableProperty]
    private double _volume;

    [ObservableProperty]
    private Microfone? _microfoneEscolhido;

    /// <param name="elevar">Executa um passo como administrador.</param>
    public PrincipalViewModel(ConfiguracaoService configuracoes, AvataresService avatares, FundosService fundos,
        ICameraVirtual camera, Transmissao transmissao, IFonteAudio audio, EscutaMicrofone escuta, InstaladorComponente instalador,
        Func<string, Task<(ResultadoElevacao Resultado, int Codigo)>> elevar, IDialogos dialogos)
    {
        (_configuracoes, _camera, _transmissao, _audio, _escuta) = (configuracoes, camera, transmissao, audio, escuta);
        (_instalador, _elevar, _dialogos) = (instalador, elevar, dialogos);
        _tela = SynchronizationContext.Current ?? new SynchronizationContext();
        _configuracao = configuracoes.Ler();
        Avatares = new AvataresViewModel(avatares, dialogos, _configuracao.AvatarEscolhido);
        Avatares.Alterado += MudarAvatar;
        Avatares.Renomeado += GuardarAvatar;
        Avatares.Preparado += AplicarAvatar;
        Fundos = new FundosViewModel(fundos, dialogos, _configuracao.ImagemFundo, _configuracao.Desfoque, Cor);
        Fundos.Alterado += MudarFundo;
        Fundos.Preparado += AplicarFundo;
        _modoAvatar = _configuracao.Avatar;
        _sensibilidade = _configuracao.Sensibilidade;
        _movimento = _configuracao.Movimento;
        MostrarMicrofones([]);

        transmissao.QuadroDesenhado += MostrarQuadro;
        transmissao.UsoAlterado += () => _tela.Post(_ => AtualizarUso(), null);
        escuta.EstadoAlterado += () => _tela.Post(_ => AtualizarMicrofone(), null);
        escuta.Escolher(_configuracao.Microfone);
        ConferirComponente();
        CarregarOrigem();
        PrecisarDoMicrofone();

        // A cópia sumiu: o aviso aparece uma vez só.
        if (_configuracao.ImagemFundo != Fundos.Escolhido?.Nome)
        {
            Guardar(_configuracao with { ImagemFundo = Fundos.Escolhido?.Nome });
        }
    }

    public WriteableBitmap Previa { get; } = new(FormatoQuadro.Largura, FormatoQuadro.Altura, 96, 96, PixelFormats.Bgr32, null);

    public IReadOnlyList<CorFundo> Cores => CorFundo.Todas;

    /// <summary>
    /// Null com uma imagem atrás do avatar, ou com uma cor que não está na lista.
    /// </summary>
    public CorFundo? CorEscolhida
    {
        get => ModoAvatar && Fundos.TemEscolhido ? null : CorFundo.Todas.FirstOrDefault(cor =>
            cor.Codigo.Equals(_configuracao.CorFundo, StringComparison.OrdinalIgnoreCase));
        set
        {
            // A lista devolve null ao perder a marca.
            if (value is not null && value != CorEscolhida)
            {
                EscolherCor(value);
            }
        }
    }

    public AvataresViewModel Avatares { get; }

    public FundosViewModel Fundos { get; }

    private Color Cor => (Color)ColorConverter.ConvertFromString(_configuracao.CorFundo);

    public string NomeImagem => _configuracao.Imagem is { } imagem ? System.IO.Path.GetFileName(imagem) : "Desenho padrão";

    public bool TemImagem => _configuracao.Imagem is not null;

    public bool ModoImagem
    {
        get => !ModoAvatar;
        set => ModoAvatar = !value;
    }

    public bool MostraCor => ModoAvatar || TemImagem;

    public string TextoCor => ModoAvatar ? "Fundo" : "Cor em volta da imagem";

    public string TextoBoca => BocaParada ? "Voltar a mexer" : "Parar a boca";

    /// <summary>
    /// O padrão do Windows e os conectados.
    /// </summary>
    public ObservableCollection<Microfone> Microfones { get; } = [];

    public bool Ligada => Estado is EstadoCamera.Ligada or EstadoCamera.EmUso;

    public string TextoEstado => Estado switch
    {
        EstadoCamera.Mudando => "Aguarde...",
        EstadoCamera.Ligada => "Câmera ligada",
        EstadoCamera.EmUso => "Câmera em uso",
        _ => "Câmera desligada"
    };

    public string TextoBotao => Ligada ? "Desligar câmera" : "Ligar câmera";

    public bool PrecisaInstalar => Componente != SituacaoComponente.Instalado;

    public string TextoComponente => Componente == SituacaoComponente.NaoInstalado
        ? "Para os outros programas verem esta câmera, instale o componente dela no Windows. É preciso autorizar como administrador."
        : "O componente da câmera instalado é de outra versão ou está incompleto. Atualize-o para ligar a câmera. É preciso " +
            "autorizar como administrador.";

    public string TextoInstalar => Componente == SituacaoComponente.NaoInstalado ? "Instalar" : "Atualizar";

    public bool PodeRemover => Componente != SituacaoComponente.NaoInstalado || _instalador.TemRestos;

    /// <summary>
    /// Fechar a janela desliga a câmera: quem está numa reunião confirma antes.
    /// </summary>
    public bool PodeFechar()
    {
        return Estado != EstadoCamera.EmUso || _dialogos.Confirmar("Fechar o Proteu",
            "Um programa está usando a câmera. Ao fechar o Proteu, ela é desligada.", "Fechar");
    }

    public async Task EncerrarAsync()
    {
        _escuta.Usar(false);
        _transmissao.Desligar();
        await _camera.DesligarAsync();
    }

    [RelayCommand(CanExecute = nameof(PodeAlternar))]
    private async Task AlternarCameraAsync()
    {
        Aviso = null;

        if (Ligada)
        {
            if (Estado == EstadoCamera.EmUso && !_dialogos.Confirmar("Desligar a câmera",
                "Um programa está usando a câmera. Ao desligar, ele fica sem imagem.", "Desligar"))
            {
                return;
            }

            Estado = EstadoCamera.Mudando;
            _transmissao.Desligar();
            await _camera.DesligarAsync();
            Estado = EstadoCamera.Desligada;
            return;
        }

        Estado = EstadoCamera.Mudando;

        try
        {
            await _camera.LigarAsync();
            _transmissao.Ligar();
            Estado = EstadoCamera.Ligada;
        }
        catch (CameraException e)
        {
            Aviso = e.Message;
            Estado = EstadoCamera.Desligada;
            ConferirComponente();
        }
    }

    /// <summary>
    /// Sem ninguém para ver o avatar, o microfone é solto.
    /// </summary>
    public void MostrarPrevia(bool visivel)
    {
        _previaVisivel = visivel;
        _transmissao.MostrarPrevia(visivel);
        PrecisarDoMicrofone();
    }

    /// <summary>
    /// Chamado de tempos em tempos pela janela.
    /// </summary>
    public void AtualizarVolume()
    {
        Volume = _escuta.Estado == EstadoMicrofone.Aberto ? _avatar?.Volume ?? 0 : 0;
    }

    public async Task ListarMicrofonesAsync()
    {
        IReadOnlyList<Microfone> microfones;

        try
        {
            microfones = await Task.Run(_audio.Listar);
        }
        catch (Exception e) when (e is MicrofoneException or System.Runtime.InteropServices.COMException)
        {
            microfones = [];
        }

        MostrarMicrofones(microfones);
    }

    [RelayCommand]
    private void AlternarBoca()
    {
        BocaParada = !BocaParada;
    }

    private bool PodeAlternar()
    {
        return Ligada || (Estado == EstadoCamera.Desligada && !Instalando && Componente == SituacaoComponente.Instalado);
    }

    [RelayCommand(CanExecute = nameof(PodeMexerNoComponente))]
    private Task InstalarAsync()
    {
        return ElevarAsync(PassoElevado.Instalar);
    }

    [RelayCommand(CanExecute = nameof(PodeMexerNoComponente))]
    private async Task RemoverAsync()
    {
        if (_dialogos.Confirmar("Remover o componente",
            "O Windows deixa de oferecer a câmera do Proteu até você instalar de novo. A imagem escolhida continua guardada.", "Remover"))
        {
            await ElevarAsync(PassoElevado.Remover);
        }
    }

    private bool PodeMexerNoComponente()
    {
        return Estado == EstadoCamera.Desligada && !Instalando;
    }

    private async Task ElevarAsync(string passo)
    {
        Aviso = null;
        Instalando = true;

        try
        {
            (ResultadoElevacao resultado, int codigo) = await _elevar(passo);
            Aviso = resultado switch
            {
                ResultadoElevacao.Feito => null,
                ResultadoElevacao.Cancelado => "A autorização foi cancelada. Nada mudou.",
                ResultadoElevacao.FaltaReiniciar => "O componente foi removido, mas o Windows ainda usa alguns arquivos dele. " +
                    "Reinicie o computador e clique em Remover de novo.",
                _ => $"Não deu certo (0x{codigo:X8}). Feche os programas que usam a câmera e tente de novo."
            };
        }
        finally
        {
            Instalando = false;
            ConferirComponente();
        }
    }

    [RelayCommand]
    private void EscolherImagem()
    {
        if (_dialogos.EscolherImagem() is { } imagem)
        {
            Mudar(_configuracao with { Imagem = imagem });
        }
    }

    [RelayCommand]
    private void UsarDesenhoPadrao()
    {
        Mudar(_configuracao with { Imagem = null });
    }

    private void EscolherCor(CorFundo cor)
    {
        Mudar(_configuracao with { CorFundo = cor.Codigo });

        if (ModoAvatar)
        {
            Fundos.Escolhido = null;
        }

        Fundos.MudarCor(Cor);
        OnPropertyChanged(nameof(CorEscolhida));
    }

    private void MudarAvatar()
    {
        GuardarAvatar();

        if (ModoAvatar)
        {
            Avatares.Preparar();
        }
    }

    private void GuardarAvatar()
    {
        Guardar(_configuracao with { AvatarEscolhido = Avatares.Escolhido.Nome });
    }

    /// <summary>
    /// Até o desenho ficar pronto, a câmera continua com o que mostrava: o avatar anterior ou a imagem parada.
    /// </summary>
    private void AplicarAvatar(DesenhoAvatar desenho)
    {
        if (_avatar is not null)
        {
            _avatar.Desenho = desenho;
            return;
        }

        _avatar = new OrigemAvatar(desenho, () => _escuta.Som)
        {
            Fundo = Liso(),
            Sensibilidade = Sensibilidade,
            Intensidade = Movimento,
            BocaParada = BocaParada
        };
        AplicarFundo();
        _transmissao.Usar(_avatar);
    }

    private void MudarFundo()
    {
        OnPropertyChanged(nameof(CorEscolhida));
        AplicarFundo();
        Guardar(_configuracao with { ImagemFundo = Fundos.Escolhido?.Nome, Desfoque = Fundos.Desfoque });
    }

    /// <summary>
    /// Até a imagem ficar pronta, continua o que estava.
    /// </summary>
    private void AplicarFundo()
    {
        if (_avatar is not null && (Fundos.Pronto is not null || !Fundos.TemEscolhido))
        {
            _avatar.Fundo = Fundos.Pronto ?? Liso();
        }
    }

    private Fundo Liso()
    {
        return new Fundo((uint)(Cor.R << 16 | Cor.G << 8 | Cor.B));
    }

    partial void OnModoAvatarChanged(bool value)
    {
        Mudar(_configuracao with { Avatar = value });
        PrecisarDoMicrofone();
    }

    partial void OnBocaParadaChanged(bool value)
    {
        _avatar?.BocaParada = value;
        PrecisarDoMicrofone();
    }

    partial void OnSensibilidadeChanged(int value)
    {
        _avatar?.Sensibilidade = value;
        Guardar(_configuracao with { Sensibilidade = value });
    }

    partial void OnMovimentoChanged(int value)
    {
        _avatar?.Intensidade = value;
        Guardar(_configuracao with { Movimento = value });
    }

    // Null só enquanto a lista é refeita.
    partial void OnMicrofoneEscolhidoChanged(Microfone? value)
    {
        if (value is not null && !_listando && value.Id != _configuracao.Microfone)
        {
            Guardar(_configuracao with { Microfone = value.Id });
            _escuta.Escolher(value.Id);
            AtualizarMicrofone();
        }
    }

    partial void OnEstadoChanged(EstadoCamera value)
    {
        PrecisarDoMicrofone();
    }

    private void PrecisarDoMicrofone()
    {
        _escuta.Usar(EscutaMicrofone.Precisa(ModoAvatar, BocaParada, Ligada, _previaVisivel));
    }

    private void MostrarMicrofones(IReadOnlyList<Microfone> conectados)
    {
        string? id = _configuracao.Microfone;
        List<Microfone> todos = [new Microfone(null, "Padrão do Windows"), .. conectados];

        // Continua escolhido, para voltar sozinho.
        if (id is not null && conectados.All(microfone => microfone.Id != id))
        {
            todos.Add(new Microfone(id, "Escolhido (desconectado)"));
        }

        if (MicrofoneEscolhido is not null && todos.SequenceEqual(Microfones))
        {
            return;
        }

        _listando = true;
        Microfones.Clear();
        todos.ForEach(Microfones.Add);
        MicrofoneEscolhido = todos.First(microfone => microfone.Id == id);
        _listando = false;
    }

    private void AtualizarMicrofone()
    {
        AvisoMicrofone = _escuta.Estado switch
        {
            EstadoMicrofone.Ausente when _configuracao.Microfone is null =>
                "Nenhum microfone conectado. A boca fica fechada até um aparecer.",
            EstadoMicrofone.Ausente => "O microfone escolhido está desconectado. A boca volta a mexer quando ele voltar.",
            EstadoMicrofone.AcessoNegado => "O Windows não deixou usar o microfone. Para liberar, abra Configurações > Privacidade e " +
                "segurança > Microfone e permita o acesso dos aplicativos da área de trabalho.",
            EstadoMicrofone.Ocupado => "Outro programa está usando o microfone sozinho. A boca volta a mexer quando ele o soltar.",
            EstadoMicrofone.Falhou => "O microfone não respondeu. Escolha outro ou aguarde: o Proteu continua tentando.",
            _ => null
        };
        AtualizarVolume();
        _ = ListarMicrofonesAsync();
    }

    private void Mudar(ConfiguracaoProteu nova)
    {
        _configuracao = nova;
        OnPropertyChanged(nameof(NomeImagem));
        OnPropertyChanged(nameof(TemImagem));
        OnPropertyChanged(nameof(MostraCor));
        CarregarOrigem();
        Guardar(nova);
    }

    private void Guardar(ConfiguracaoProteu nova)
    {
        _configuracao = nova;

        if (!_configuracoes.Gravar(nova))
        {
            Aviso ??= "A escolha vale agora, mas não foi possível guardá-la para a próxima vez.";
        }
    }

    /// <summary>
    /// Com a câmera ligada, só a imagem troca.
    /// </summary>
    private void CarregarOrigem()
    {
        if (!ModoAvatar)
        {
            _avatar = null;
            Avatares.Desistir();
            CarregarImagem(Cor);
            return;
        }

        AvisoImagem = null;

        if (_avatar is not null)
        {
            AplicarFundo();
            return;
        }

        Avatares.Preparar();
    }

    /// <summary>
    /// Com a imagem inválida ou apagada, usa o desenho padrão e mantém a escolha: ela pode voltar (ex.: um pen drive).
    /// </summary>
    private void CarregarImagem(Color cor)
    {
        uint[] quadro = new uint[FormatoQuadro.Pixels];
        AvisoImagem = null;

        try
        {
            if (_configuracao.Imagem is { } imagem)
            {
                quadro = ImagemParada.Carregar(imagem, cor);
            }
            else
            {
                QuadroNeutro.Desenhar(quadro);
            }
        }
        catch (ImagemInvalidaException e)
        {
            QuadroNeutro.Desenhar(quadro);
            AvisoImagem = e.Message + " A câmera mostra o desenho padrão.";
        }

        _transmissao.Usar(new OrigemParada(quadro));
    }

    private void ConferirComponente()
    {
        try
        {
            Componente = _instalador.Conferir();
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            Componente = SituacaoComponente.Diferente;
        }

        OnPropertyChanged(nameof(PodeRemover));
    }

    private void AtualizarUso()
    {
        if (!Ligada)
        {
            return;
        }

        Estado = _transmissao.Uso == UsoCamera.EmUso ? EstadoCamera.EmUso : EstadoCamera.Ligada;

        if (_transmissao.Uso == UsoCamera.OutraVersao)
        {
            Aviso = "O Windows ainda usa a versão antiga do componente. Feche os programas que usam a câmera ou reinicie o computador.";
        }
    }

    // Vem da thread da transmissão, e o vetor é reaproveitado por ela. Se a tela se atrasar, mostra só o último.
    private void MostrarQuadro(uint[] quadro)
    {
        bool avisar;

        lock (_quadroPrevia)
        {
            quadro.CopyTo(_quadroPrevia, 0);
            avisar = !_previaPendente;
            _previaPendente = true;
        }

        if (avisar)
        {
            _tela.Post(_ => AtualizarPrevia(), null);
        }
    }

    private void AtualizarPrevia()
    {
        lock (_quadroPrevia)
        {
            _previaPendente = false;
            Previa.WritePixels(new(0, 0, FormatoQuadro.Largura, FormatoQuadro.Altura), _quadroPrevia, FormatoQuadro.Largura * 4, 0);
        }
    }
}
