namespace Mythos.Proteu.Camera.Quadros;

/// <summary>
/// Do BGRA do programa para os formatos da câmera. Os dois saem na mesma orientação: a primeira linha é a de cima.
/// </summary>
public static unsafe class Conversao
{
    public const int BytesNv12 = FormatoQuadro.Pixels * 3 / 2;

    private const int L = FormatoQuadro.Largura;
    private const int A = FormatoQuadro.Altura;

    public static void CopiarBgra(ReadOnlySpan<uint> quadro, byte* destino, int passo)
    {
        for (int y = 0; y < A; y++)
        {
            quadro.Slice(y * L, L).CopyTo(new Span<uint>(destino + (nint)y * passo, L));
        }
    }

    public static void CopiarNv12(ReadOnlySpan<byte> nv12, byte* destino, int passo)
    {
        // As linhas de cor vêm logo depois das de luz.
        for (int y = 0; y < A * 3 / 2; y++)
        {
            nv12.Slice(y * L, L).CopyTo(new Span<byte>(destino + (nint)y * passo, L));
        }
    }

    /// <summary>
    /// BT.709, na faixa de 16 a 235. A cor é a média de cada bloco de 2 x 2 pixels.
    /// </summary>
    public static void ParaNv12(ReadOnlySpan<uint> quadro, Span<byte> nv12)
    {
        for (int i = 0; i < quadro.Length; i++)
        {
            uint p = quadro[i];
            nv12[i] = (byte)((47 * (int)(p >> 16 & 255) + 157 * (int)(p >> 8 & 255) + 16 * (int)(p & 255) + 128 >> 8) + 16);
        }

        for (int y = 0; y < A; y += 2)
        {
            ReadOnlySpan<uint> cima = quadro.Slice(y * L, L);
            ReadOnlySpan<uint> baixo = quadro.Slice((y + 1) * L, L);
            Span<byte> cor = nv12.Slice((A + y / 2) * L, L);

            for (int x = 0; x < L; x += 2)
            {
                uint p = cima[x], q = cima[x + 1], r = baixo[x], s = baixo[x + 1];
                int vermelho = Media(p, q, r, s, 16), verde = Media(p, q, r, s, 8), azul = Media(p, q, r, s, 0);
                cor[x] = (byte)((-26 * vermelho - 86 * verde + 112 * azul + 128 >> 8) + 128);
                cor[x + 1] = (byte)((112 * vermelho - 102 * verde - 10 * azul + 128 >> 8) + 128);
            }
        }
    }

    private static int Media(uint p, uint q, uint r, uint s, int bits)
    {
        return (int)((p >> bits & 255) + (q >> bits & 255) + (r >> bits & 255) + (s >> bits & 255)) >> 2;
    }
}
