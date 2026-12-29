using System.Runtime.InteropServices;

namespace Mythos.Proteu.App.Interop;

internal static class Nativo
{
    public const int QualquerProcesso = -1;

    [DllImport("user32.dll", ExactSpelling = true)]
    public static extern bool AllowSetForegroundWindow(int processo);

    [DllImport("dwmapi.dll", ExactSpelling = true)]
    public static extern int DwmSetWindowAttribute(nint janela, int atributo, in int valor, int tamanho);
}
