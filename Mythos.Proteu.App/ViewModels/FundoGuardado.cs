using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Mythos.Proteu.App.ViewModels;

/// <summary>
/// Uma imagem de fundo da lista.
/// </summary>
/// <param name="nome">O da cópia.</param>
public sealed partial class FundoGuardado(string nome, Action<FundoGuardado> remover) : ObservableObject
{
    /// <summary>
    /// Null até ser lida, ou se a cópia estiver estragada.
    /// </summary>
    [ObservableProperty]
    private BitmapSource? _miniatura;

    public string Nome { get; } = nome;

    [RelayCommand]
    private void Remover()
    {
        remover(this);
    }
}
