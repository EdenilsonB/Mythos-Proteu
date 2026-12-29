using System.Collections.ObjectModel;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mythos.Proteu.App.Avatar;
using Mythos.Proteu.App.Services.Avatares;
using Mythos.Proteu.App.Services.Sistema;

namespace Mythos.Proteu.App.ViewModels;

/// <summary>
/// A escolha do avatar, e importar, exportar, renomear e remover. O desenho é preparado fora da thread da interface e não fica guardado aqui.
/// </summary>
public sealed partial class AvataresViewModel : ObservableObject
{
    private readonly AvataresService _avatares;
    private readonly IDialogos _dialogos;
    private AvatarDisponivel _escolhido;
    private AvatarDisponivel? _pedido;
    private bool _fazendo;

    [ObservableProperty]
    private string? _aviso;

    /// <param name="escolhido">Nome guardado na configuração. Se for null ou não existir, vale o padrão.</param>
    public AvataresViewModel(AvataresService avatares, IDialogos dialogos, string? escolhido)
    {
        (_avatares, _dialogos) = (avatares, dialogos);
        Disponiveis = [.. avatares.Embutidos.Select(nome => new AvatarDisponivel(nome, importado: false)),
            .. avatares.Importados().Select(nome => new AvatarDisponivel(nome, importado: true))];
        _escolhido = Disponiveis.FirstOrDefault(avatar => avatar.Nome == escolhido) ?? Padrao;
        MostrarMiniaturas([.. Disponiveis]);
    }

    /// <summary>
    /// O usuário mudou a escolha. Um importado que não pôde ser lido dá lugar ao padrão sem passar por aqui: a escolha guardada
    /// continua, e volta a valer se ele for importado de novo.
    /// </summary>
    public event Action? Alterado;

    /// <summary>
    /// O escolhido é o mesmo, com outro nome.
    /// </summary>
    public event Action? Renomeado;

    /// <summary>
    /// O desenho do escolhido ficou pronto.
    /// </summary>
    public event Action<DesenhoAvatar>? Preparado;

    /// <summary>
    /// Os do programa e, depois, os importados.
    /// </summary>
    public ObservableCollection<AvatarDisponivel> Disponiveis { get; }

    public AvatarDisponivel Escolhido
    {
        get => _escolhido;
        set
        {
            // A lista da tela devolve null se o item marcado sair dela: sempre há um escolhido.
            if (value is not null && value != _escolhido)
            {
                Aviso = null;
                Marcar(value);
                Alterado?.Invoke();
            }
        }
    }

    /// <summary>
    /// Renomear e remover: só os importados.
    /// </summary>
    public bool PodeMudar => Escolhido.Importado;

    private AvatarDisponivel Padrao => Disponiveis.First(avatar => avatar.Nome == ColecaoAvatares.Padrao);

    /// <summary>
    /// Um desenho por vez. Se a escolha mudar no meio, só o da última é entregue. Um avatar do programa com camada faltando o derruba: é
    /// erro de quem o montou, e os testes conferem todos.
    /// </summary>
    public async void Preparar()
    {
        _pedido = Escolhido;

        if (_fazendo)
        {
            return;
        }

        _fazendo = true;

        try
        {
            while (_pedido is { } atual)
            {
                DesenhoAvatar? desenho = await LerAsync(atual, _avatares.Carregar);

                if (desenho is null)
                {
                    Ignorar(atual);

                    // Com outro pedido no meio, ele é o próximo.
                    _pedido = _pedido == atual ? Escolhido : _pedido;
                }
                else if (_pedido == atual)
                {
                    _pedido = null;
                    Preparado?.Invoke(desenho);
                }
            }

            _ = LimparAsync();
        }
        finally
        {
            _fazendo = false;
        }
    }

    /// <summary>
    /// O que estiver em andamento não é entregue.
    /// </summary>
    public void Desistir()
    {
        _pedido = null;
    }

    [RelayCommand]
    private async Task ImportarAsync()
    {
        if (_dialogos.EscolherAvatar() is not { } arquivo)
        {
            return;
        }

        Aviso = null;

        try
        {
            PacoteAvatar pacote = await Task.Run(() =>
            {
                PacoteAvatar lido = PacoteAvatar.Ler(arquivo);
                lido.Experimentar();
                return lido;
            });
            string? existente = _avatares.Existente(pacote.Nome);

            if (existente is not null && !_dialogos.Confirmar("Substituir o avatar",
                $"Já existe um avatar importado com o nome {existente}. Quer trocá-lo pelo do arquivo?", "Substituir"))
            {
                return;
            }

            string nome = existente ?? _avatares.NomeLivre(pacote.Nome);
            await Task.Run(() => _avatares.Guardar(pacote, nome, substituir: existente is not null));
            Incluir(nome);
        }
        catch (AvatarInvalidoException e)
        {
            Aviso = e.Message;
        }
    }

    [RelayCommand]
    private async Task ExportarAsync()
    {
        string nome = Escolhido.Nome;

        if (_dialogos.EscolherDestinoAvatar(nome) is not { } destino)
        {
            return;
        }

        Aviso = null;

        try
        {
            await Task.Run(() => _avatares.Exportar(nome, destino));
        }
        catch (AvatarInvalidoException e)
        {
            Aviso = e.Message;
        }
    }

    [RelayCommand(CanExecute = nameof(PodeMudar))]
    private void Renomear()
    {
        AvatarDisponivel avatar = Escolhido;

        // Com o diálogo aberto, um estragado pode sair da lista.
        if (_dialogos.PedirNome(avatar.Nome, Recusar) is not { } nome || nome == avatar.Nome || !Disponiveis.Contains(avatar))
        {
            return;
        }

        Aviso = null;

        if (!_avatares.Renomear(avatar.Nome, nome))
        {
            Aviso = "Não foi possível renomear o avatar. Tente de novo.";
            return;
        }

        avatar.Nome = nome;
        Disponiveis.Move(Disponiveis.IndexOf(avatar), Lugar(avatar));
        Renomeado?.Invoke();

        string? Recusar(string novo)
        {
            // Mudar só as maiúsculas do próprio nome pode.
            return PacoteAvatar.RecusarNome(novo) ??
                (!novo.Equals(avatar.Nome, StringComparison.OrdinalIgnoreCase) && (_avatares.EhEmbutido(novo) || _avatares.Existente(novo) is not null)
                    ? "Já existe um avatar com esse nome. Escolha outro." : null);
        }
    }

    [RelayCommand(CanExecute = nameof(PodeMudar))]
    private void Remover()
    {
        AvatarDisponivel avatar = Escolhido;

        if (!_dialogos.Confirmar("Remover o avatar",
            $"O Proteu apaga o avatar {avatar.Nome}. Para usá-lo de novo, será preciso importar o arquivo dele.", "Remover"))
        {
            return;
        }

        if (!_avatares.Remover(avatar.Nome))
        {
            Aviso = "Não foi possível remover o avatar. Tente de novo.";
            return;
        }

        Escolhido = Padrao;
        Disponiveis.Remove(avatar);
    }

    /// <summary>
    /// Põe o importado no lugar dele na lista e o escolhe. Um que já existia dá lugar a outro, com o desenho e a miniatura novos.
    /// </summary>
    private void Incluir(string nome)
    {
        AvatarDisponivel novo = new(nome, importado: true);
        AvatarDisponivel? antigo = Disponiveis.FirstOrDefault(avatar => avatar.Nome == nome);
        Disponiveis.Insert(Lugar(novo), novo);
        Escolhido = novo;

        if (antigo is not null)
        {
            Disponiveis.Remove(antigo);
        }

        MostrarMiniaturas([novo]);
    }

    /// <summary>
    /// Onde o importado fica entre os outros.
    /// </summary>
    private int Lugar(AvatarDisponivel importado)
    {
        return Disponiveis.Where(avatar => avatar != importado).TakeWhile(avatar => !avatar.Importado ||
            StringComparer.CurrentCultureIgnoreCase.Compare(avatar.Nome, importado.Nome) < 0).Count();
    }

    /// <summary>
    /// Tira da lista um importado que sumiu ou está estragado. O arquivo fica onde está.
    /// </summary>
    private void Ignorar(AvatarDisponivel avatar)
    {
        if (avatar == Escolhido)
        {
            Marcar(Padrao);
            Aviso = $"O avatar {avatar.Nome} não pôde ser lido. O Proteu usa o padrão; para tê-lo de volta, importe o arquivo dele.";
        }

        Disponiveis.Remove(avatar);
    }

    private void Marcar(AvatarDisponivel avatar)
    {
        _escolhido = avatar;
        OnPropertyChanged(nameof(Escolhido));
        OnPropertyChanged(nameof(PodeMudar));
        RenomearCommand.NotifyCanExecuteChanged();
        RemoverCommand.NotifyCanExecuteChanged();
    }

    /// <returns>Null se não pôde ser lido. Se o nome mudou no meio, o arquivo só trocou de lugar: lê de novo.</returns>
    private static async Task<T?> LerAsync<T>(AvatarDisponivel avatar, Func<string, T> ler) where T : class
    {
        while (true)
        {
            string nome = avatar.Nome;
            T? lido = await Task.Run(() => Tentar(() => ler(nome)));

            if (lido is not null || nome == avatar.Nome)
            {
                return lido;
            }
        }
    }

    private static T? Tentar<T>(Func<T> ler) where T : class
    {
        try
        {
            return ler();
        }
        catch (AvatarInvalidoException)
        {
            return null;
        }
    }

    /// <summary>
    /// O preparo deixa uns 100 MB para trás, além do desenho anterior, e depois dele o programa quase não aloca: sem pedir, a coleta
    /// demoraria a vir.
    /// </summary>
    private static async Task LimparAsync()
    {
        // O desenho anterior só é solto no próximo quadro.
        await Task.Delay(500);
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: false);
    }

    private async void MostrarMiniaturas(AvatarDisponivel[] avatares)
    {
        foreach (AvatarDisponivel avatar in avatares)
        {
            BitmapSource? miniatura = await LerAsync(avatar, _avatares.Miniatura);

            if (miniatura is null)
            {
                Ignorar(avatar);
            }

            avatar.Miniatura = miniatura;
        }
    }
}
