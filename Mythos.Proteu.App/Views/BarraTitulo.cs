using System.Windows;
using System.Windows.Interop;
using Mythos.Proteu.App.Interop;

namespace Mythos.Proteu.App.Views;

/// <summary>
/// Barra de título do Windows na cor escura, como o resto da janela.
/// </summary>
internal static class BarraTitulo
{
    private const int ModoEscuro = 20;

    public static void Escurecer(Window janela)
    {
        janela.SourceInitialized += (_, _) =>
            _ = Nativo.DwmSetWindowAttribute(new WindowInteropHelper(janela).Handle, ModoEscuro, 1, sizeof(int));
    }
}
