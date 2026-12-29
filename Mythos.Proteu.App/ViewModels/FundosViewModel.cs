using System.Collections.ObjectModel;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mythos.Proteu.App.Avatar;
using Mythos.Proteu.App.Services.Fundos;
using Mythos.Proteu.App.Services.Origens;
using Mythos.Proteu.App.Services.Sistema;

namespace Mythos.Proteu.App.ViewModels;

/// <summary>
/// As imagens de fundo do avatar. Sem nenhuma escolhida, vale a cor.
/// </summary>
public sealed partial class FundosViewModel : ObservableObject
{
    private readonly FundosService _fundos;
    private readonly IDialogos _dialogos;
    private readonly PreparadorFundo _preparador;
    private Color _cor;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TemEscolhido))]
    private FundoGuardado? _escolhido;

    /// <summary>
    /// De 0, nítida, a <see cref="Services.Fundos.Desfoque.Maximo"/>.
    /// </summary>
    [ObservableProperty]
    private int _desfoque;

    [ObservableProperty]
    private string? _aviso;

    /// <param name="escolhido">Nome guardado na configuração.</param>
    /// <param name="cor">Aparece onde a imagem é transparente.</param>
    public FundosViewModel(FundosService fundos, IDialogos dialogos, string? escolhido, int desfoque, Color cor)
    {
        (_fundos, _dialogos, _desfoque, _cor) = (fundos, dialogos, desfoque, cor);
        _preparador = new PreparadorFundo(fundos, Receber);

        foreach (string nome in fundos.Listar())
        {
            Guardados.Add(new FundoGuardado(nome, Remover));
        }

        _escolhido = Guardados.FirstOrDefault(fundo => fundo.Nome == escolhido);

        if (escolhido is not null && _escolhido is null)
        {
            _aviso = "O fundo escolhido não está mais guardado. O avatar voltou para a cor.";
        }

        Preparar();
        _ = MostrarMiniaturasAsync([.. Guardados]);
    }

    /// <summary>
    /// A escolha ou o desfoque mudou.
    /// </summary>
    public event Action? Alterado;

    /// <summary>
    /// <see cref="Pronto"/> mudou.
    /// </summary>
    public event Action? Preparado;

    public ObservableCollection<FundoGuardado> Guardados { get; } = [];

    public bool TemEscolhido => Escolhido is not null;

    /// <summary>
    /// A imagem para o avatar. Durante uma troca, continua a anterior; null antes da primeira e com a cor.
    /// </summary>
    public Fundo? Pronto { get; private set; }

    public void MudarCor(Color cor)
    {
        if (cor != _cor)
        {
            _cor = cor;
            Preparar();
        }
    }

    [RelayCommand]
    private async Task AdicionarAsync()
    {
        if (_dialogos.EscolherImagem() is not { } original)
        {
            return;
        }

        Aviso = null;

        try
        {
            string nome = await Task.Run(() => _fundos.Adicionar(original));
            FundoGuardado? fundo = Guardados.FirstOrDefault(guardado => guardado.Nome == nome);

            if (fundo is null)
            {
                fundo = new FundoGuardado(nome, Remover);
                Guardados.Add(fundo);
            }

            Escolhido = fundo;
            await MostrarMiniaturasAsync([fundo]);
        }
        catch (ImagemInvalidaException e)
        {
            Aviso = e.Message;
        }
    }

    private void Remover(FundoGuardado fundo)
    {
        if (!_dialogos.Confirmar("Remover o fundo",
            "O Proteu apaga a cópia que guardou. A imagem original continua onde está.", "Remover"))
        {
            return;
        }

        Aviso = null;

        if (!_fundos.Remover(fundo.Nome))
        {
            Aviso = "Não foi possível remover o fundo. Tente de novo.";
            return;
        }

        if (Escolhido == fundo)
        {
            Escolhido = null;
        }

        Guardados.Remove(fundo);
    }

    partial void OnEscolhidoChanged(FundoGuardado? value)
    {
        Aviso = null;
        Preparar();
        Alterado?.Invoke();
    }

    partial void OnDesfoqueChanged(int value)
    {
        Preparar();
        Alterado?.Invoke();
    }

    private void Preparar()
    {
        if (Escolhido is null)
        {
            Pronto = null;
        }

        _ = _preparador.PedirAsync(Escolhido is null ? null : new PedidoFundo(Escolhido.Nome, _cor, Desfoque));
    }

    private void Receber(Fundo? fundo)
    {
        if (fundo is null)
        {
            // Continua na lista, sem miniatura, para poder ser removido.
            Escolhido = null;
            Aviso = "O fundo escolhido não pôde ser lido. O avatar voltou para a cor.";
            return;
        }

        Pronto = fundo;
        Preparado?.Invoke();
    }

    private async Task MostrarMiniaturasAsync(FundoGuardado[] fundos)
    {
        foreach (FundoGuardado fundo in fundos)
        {
            BitmapSource? miniatura = await Task.Run(() => _fundos.Miniatura(fundo.Nome));
            fundo.Miniatura = miniatura;
        }
    }
}
