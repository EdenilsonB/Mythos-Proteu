using System.Windows.Media;

namespace Mythos.Proteu.App.ViewModels;

/// <summary>
/// Cor oferecida para o fundo da imagem.
/// </summary>
public sealed record CorFundo(string Nome, string Codigo)
{
    public static readonly IReadOnlyList<CorFundo> Todas =
    [
        new("Escuro", "#17171C"),
        new("Preto", "#000000"),
        new("Branco", "#FFFFFF"),
        new("Cinza", "#8A8A94"),
        new("Azul", "#27496D"),
        new("Roxo", "#5B3A8C"),
        new("Verde", "#2F6B4F")
    ];

    public Color Cor { get; } = (Color)ColorConverter.ConvertFromString(Codigo);

    public Brush Pincel => new SolidColorBrush(Cor);
}
