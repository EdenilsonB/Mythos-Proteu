namespace Mythos.Proteu.Camera.Quadros;

/// <summary>
/// O quadro que o programa desenha: BGRA, de cima para baixo, sem espaço entre as linhas.
/// </summary>
public static class FormatoQuadro
{
    public const int Largura = 1280;
    public const int Altura = 720;
    public const int Pixels = Largura * Altura;
    public const int Bytes = Pixels * 4;
    public const int QuadrosPorSegundo = 30;

    /// <summary>
    /// De um quadro, em unidades de 100 ns.
    /// </summary>
    public const long Duracao = 10_000_000 / QuadrosPorSegundo;
}
