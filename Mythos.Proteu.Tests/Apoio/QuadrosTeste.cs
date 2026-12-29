using Mythos.Proteu.Camera.Quadros;

namespace Mythos.Proteu.Tests.Apoio;

public static class QuadrosTeste
{
    public const uint Vermelho = 0xFFFF0000, Verde = 0xFF00FF00, Azul = 0xFF0000FF, Branco = 0xFFFFFFFF;

    public static string NomeMemoria() => MemoriaQuadros.EspacoLocal + "ProteuTeste." + Guid.NewGuid().ToString("N");

    public static uint[] Liso(uint cor)
    {
        uint[] quadro = new uint[FormatoQuadro.Pixels];
        Array.Fill(quadro, cor);
        return quadro;
    }

    /// <summary>
    /// Vermelho em cima à esquerda, verde em cima à direita, azul embaixo à esquerda e branco embaixo à direita: nenhuma
    /// inversão passa despercebida.
    /// </summary>
    public static uint[] Cantos()
    {
        uint[] quadro = new uint[FormatoQuadro.Pixels];

        for (int i = 0; i < quadro.Length; i++)
        {
            bool cima = i / FormatoQuadro.Largura < FormatoQuadro.Altura / 2;
            bool esquerda = i % FormatoQuadro.Largura < FormatoQuadro.Largura / 2;
            quadro[i] = cima ? (esquerda ? Vermelho : Verde) : (esquerda ? Azul : Branco);
        }

        return quadro;
    }

    /// <summary>
    /// A cor no meio de cada parte de <see cref="Cantos"/>, na mesma ordem.
    /// </summary>
    public static unsafe uint[] LerCantos(byte* dados, int passo, bool nv12)
    {
        return [Ler(320, 180), Ler(960, 180), Ler(320, 540), Ler(960, 540)];

        uint Ler(int x, int y)
        {
            int r, g, b;

            if (nv12)
            {
                double luz = 1.164 * (dados[(nint)y * passo + x] - 16);
                byte* cor = dados + (nint)(FormatoQuadro.Altura + y / 2) * passo + x / 2 * 2;
                r = (int)(luz + 1.793 * (cor[1] - 128));
                g = (int)(luz - 0.213 * (cor[0] - 128) - 0.533 * (cor[1] - 128));
                b = (int)(luz + 2.112 * (cor[0] - 128));
            }
            else
            {
                byte* p = dados + (nint)y * passo + x * 4;
                (r, g, b) = (p[2], p[1], p[0]);
            }

            return 0xFF000000 | Canal(r) << 16 | Canal(g) << 8 | Canal(b);
        }

        // Longe dos extremos, a cor está errada.
        static uint Canal(int v) => v > 245 ? 255u : v < 10 ? 0u : 128u;
    }
}
