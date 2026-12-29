using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Mythos.Proteu.App.ViewModels;

/// <summary>
/// Um avatar da lista.
/// </summary>
/// <param name="importado">Pode ser removido. Os outros vão dentro do programa.</param>
public sealed partial class AvatarDisponivel(string nome, bool importado) : ObservableObject
{
    /// <summary>
    /// Null até ficar pronta.
    /// </summary>
    [ObservableProperty]
    private BitmapSource? _miniatura;

    public string Nome { get; } = nome;

    public bool Importado { get; } = importado;
}
