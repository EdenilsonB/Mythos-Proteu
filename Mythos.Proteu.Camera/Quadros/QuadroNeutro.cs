namespace Mythos.Proteu.Camera.Quadros;

/// <summary>
/// Fundo escuro com a silhueta de uma pessoa, como as câmeras desligadas dos programas de reunião.
/// </summary>
public static class QuadroNeutro
{
    public const uint Fundo = 0xFF1F1F26;
    public const uint Silhueta = 0xFF4A4A55;

    public static void Desenhar(Span<uint> quadro)
    {
        quadro.Fill(Fundo);
        Elipse(quadro, FormatoQuadro.Largura / 2, 290, 105, 120);
        Elipse(quadro, FormatoQuadro.Largura / 2, 660, 225, 200);
    }

    // O que passa da base do quadro é cortado.
    private static void Elipse(Span<uint> quadro, int centroX, int centroY, int raioX, int raioY)
    {
        for (int y = -raioY; y <= raioY && centroY + y < FormatoQuadro.Altura; y++)
        {
            int meia = (int)(raioX * Math.Sqrt(1 - (double)y * y / (raioY * raioY)));
            quadro.Slice((centroY + y) * FormatoQuadro.Largura + centroX - meia, meia * 2 + 1).Fill(Silhueta);
        }
    }
}
