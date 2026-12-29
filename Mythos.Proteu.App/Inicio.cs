using Mythos.Proteu.App.Services.Componente;

namespace Mythos.Proteu.App;

/// <summary>
/// Entrada do programa. Com administrador, só instala ou só remove o componente, sem abrir janela.
/// </summary>
public static class Inicio
{
    [STAThread]
    public static int Main(string[] argumentos)
    {
        if (PassoElevado.Executar(argumentos) is { } codigo)
        {
            return codigo;
        }

        App app = new();
        app.InitializeComponent();
        return app.Run();
    }
}
