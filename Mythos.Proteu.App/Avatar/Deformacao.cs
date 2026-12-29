using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using Mythos.Proteu.Camera.Quadros;

namespace Mythos.Proteu.App.Avatar;

/// <summary>
/// Inclina a cabeça do avatar já montado, com o cabelo um pouco atrás e o corpo parado. Cada pixel do quadro busca, na cena reta, o
/// lugar de onde veio.
/// </summary>
public sealed class Deformacao
{
    /// <summary>
    /// O mais longe que um pixel pode ir, em pixels, já com a folga do filtro.
    /// </summary>
    public const int Alcance = 24;

    // Posições entre dois pixels da cena.
    private const int Bits = 6;
    private const int Fases = 1 << Bits;

    // Os quatro pesos do filtro (Catmull-Rom) em cada fase, em 64 avos, na ordem em que Amostrar arruma os pixels.
    private static readonly Vector128<sbyte>[] Colunas = new Vector128<sbyte>[Fases];

    // Os mesmos, em 16384 avos: os das duas linhas de cima e os das duas de baixo.
    private static readonly Vector128<short>[] LinhasCima = new Vector128<short>[Fases];
    private static readonly Vector128<short>[] LinhasBaixo = new Vector128<short>[Fases];

    private readonly int _esquerda;
    private readonly int _largura;
    private readonly int _linhasCabelo;
    private readonly float _eixoX;
    private readonly float _eixoY;

    // Quanto cada linha acompanha a cabeça. Acaba na primeira que não se move.
    private readonly float[] _cabeca;

    // Quanto cada pixel acompanha o cabelo.
    private readonly float[] _cabelo;

    static Deformacao()
    {
        for (int fase = 0; fase < Fases; fase++)
        {
            double t = (double)fase / Fases;
            double[] pesos = [((-0.5 * t + 1) * t - 0.5) * t, (1.5 * t - 2.5) * t * t + 1, ((-1.5 * t + 2) * t + 0.5) * t, (0.5 * t - 0.5) * t * t];
            int[] c = Inteiros(pesos, 64), l = Inteiros(pesos, 16384);
            Colunas[fase] = Vector128.Create(Vector64.Create(Par(c[0], c[1])), Vector64.Create(Par(c[2], c[3]))).AsSByte();
            LinhasCima[fase] = Vector128.Create(Vector64.Create((short)l[0]), Vector64.Create((short)l[1]));
            LinhasBaixo[fase] = Vector128.Create(Vector64.Create((short)l[2]), Vector64.Create((short)l[3]));
        }

        static short Par(int primeiro, int segundo) => (short)(primeiro & 255 | segundo << 8);

        // A soma é sempre exata: uma cor lisa continua a mesma.
        static int[] Inteiros(double[] pesos, int total)
        {
            int[] saida = [.. pesos.Select(peso => (int)Math.Round(peso * total))];
            saida[pesos[1] > pesos[2] ? 1 : 2] += total - saida.Sum();
            return saida;
        }
    }

    /// <param name="lado">Da imagem inteira.</param>
    /// <param name="altura">Da imagem inteira, na cena.</param>
    /// <param name="cenaX">Onde a imagem inteira começa na cena.</param>
    /// <param name="cenaY">Idem, na altura.</param>
    public Deformacao(MedidasMovimento medidas, int lado, double altura, double cenaX, double cenaY)
    {
        double escala = altura / lado;
        double queixo = Y(medidas.Queixo), gola = Y(medidas.Gola);
        (_eixoX, _eixoY) = ((float)(cenaX + medidas.Eixo[0] * escala), (float)Y(medidas.Eixo[1]));

        // Sobra dos lados para o que sai da imagem; em blocos de oito.
        const int margem = Alcance;
        _esquerda = Math.Max(0, (int)cenaX - margem);
        _largura = Math.Min(FormatoQuadro.Largura - _esquerda, (int)altura + 2 * margem) & ~7;
        _cabeca = [.. Enumerable.Range(0, Math.Clamp((int)gola, 0, FormatoQuadro.Altura)).Select(y => (float)Suave((gola - y) / (gola - queixo)))];

        double centroX = cenaX + medidas.Rosto[0] * escala, centroY = Y(medidas.Rosto[1]);
        double perto = medidas.Cabelo[0] * escala, longe = medidas.Cabelo[1] * escala, some = Y(medidas.Nuca[0]), fim = Y(medidas.Nuca[1]);
        _linhasCabelo = Math.Clamp((int)fim, 0, _cabeca.Length);
        _cabelo = new float[_linhasCabelo * _largura];

        for (int i = 0; i < _cabelo.Length; i++)
        {
            double x = _esquerda + i % _largura - centroX, y = i / _largura;
            _cabelo[i] = (float)(Suave((Math.Sqrt(x * x + (y - centroY) * (y - centroY)) - perto) / (longe - perto)) *
                Suave((fim - y) / (fim - some)));
        }

        double Y(double y) => cenaY + y * escala;

        static double Suave(double t)
        {
            t = Math.Clamp(t, 0, 1);
            return t * t * (3 - 2 * t);
        }
    }

    public long Bytes => (_cabelo.LongLength + _cabeca.LongLength) * sizeof(float);

    /// <param name="cena">Já montada, na mesma pose.</param>
    /// <param name="quadro">Já com o fundo.</param>
    public void Aplicar(CenaAvatar cena, Span<uint> quadro, PoseAvatar pose)
    {
        const float radianos = MathF.PI / 180 / PoseAvatar.PassosPorGrau;
        float inclinacao = pose.Inclinacao * radianos, cabelo = pose.Cabelo * radianos;
        float subida = (float)pose.SubidaCabeca / PoseAvatar.PassosPorPixel;
        ref uint origem = ref MemoryMarshal.GetReference(cena.Pixels);
        ref Vector128<sbyte> colunas = ref MemoryMarshal.GetArrayDataReference(Colunas);
        ref Vector128<short> cima = ref MemoryMarshal.GetArrayDataReference(LinhasCima);
        ref Vector128<short> baixo = ref MemoryMarshal.GetArrayDataReference(LinhasBaixo);
        Vector256<float> oito = Vector256.Create(0f, 1, 2, 3, 4, 5, 6, 7);
        Span<int> xs = stackalloc int[8], ys = stackalloc int[8];

        for (int y = 0; y < _cabeca.Length; y++)
        {
            // Só o trecho em que há avatar por perto: longe dele, o pixel vem de um lugar transparente.
            (int inicio, int fim) = cena.Trecho(y, Alcance);
            inicio = Math.Max(inicio - _esquerda, 0) & ~7;
            fim = Math.Min(fim - _esquerda, _largura);
            float peso = _cabeca[y], dy = y - _eixoY;
            Vector256<float> angulo = Vector256.Create(inclinacao * peso);
            Span<uint> destino = quadro.Slice(y * FormatoQuadro.Largura + _esquerda, _largura);
            ReadOnlySpan<float> pesosCabelo = y < _linhasCabelo ? _cabelo.AsSpan(y * _largura, _largura) : default;

            for (int bloco = inicio; bloco < fim; bloco += 8)
            {
                Vector256<float> x = Vector256.Create((float)(_esquerda + bloco)) + oito, dx = x - Vector256.Create(_eixoX);
                Vector256<float> a = pesosCabelo.IsEmpty ? angulo : angulo + Vector256.Create(pesosCabelo.Slice(bloco, 8)) * cabelo;

                // Seno, e cosseno menos um, de ângulos pequenos.
                Vector256<float> seno = a - a * a * a * (1f / 6), cosseno = a * a * -0.5f;
                Fixar(x + dx * cosseno + seno * dy, FormatoQuadro.Largura).CopyTo(xs);
                Fixar(Vector256.Create(y + subida * peso) + cosseno * dy - dx * seno, FormatoQuadro.Altura).CopyTo(ys);

                for (int i = 0; i < 8; i++)
                {
                    uint cor = Amostrar(ref origem, xs[i], ys[i], ref colunas, ref cima, ref baixo), opacidade = cor >> 24;

                    if (opacidade == 255)
                    {
                        destino[bloco + i] = cor;
                    }
                    else if (opacidade != 0)
                    {
                        destino[bloco + i] = cor + Camada.Atenuar(destino[bloco + i], 255 - opacidade);
                    }
                }
            }
        }

        // O corpo, que não se move.
        int resto = _cabeca.Length * FormatoQuadro.Largura;
        Camada.Colar(cena.Pixels[resto..], quadro[resto..]);
    }

    /// <summary>
    /// Em <see cref="Fases"/> avos de pixel, com o filtro inteiro dentro da cena. As bordas dela são transparentes.
    /// </summary>
    private static Vector256<int> Fixar(Vector256<float> posicao, int limite)
    {
        Vector256<int> fixa = Vector256.ConvertToInt32(Vector256.Floor(posicao * Fases + Vector256.Create(0.5f)));
        return Vector256.Min(Vector256.Max(fixa, Vector256.Create(1 << Bits)), Vector256.Create((limite - 3) << Bits));
    }

    /// <summary>
    /// Um filtro de 4 x 4, nos quatro canais de uma vez. O programa só roda em x64, e o .NET já exige lá as instruções daqui.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint Amostrar(ref uint cena, int x, int y, ref Vector128<sbyte> pesosColunas, ref Vector128<short> pesosCima,
        ref Vector128<short> pesosBaixo)
    {
        int canto = ((y >> Bits) - 1) * FormatoQuadro.Largura + (x >> Bits) - 1;
        Vector128<byte> a = Vector128.LoadUnsafe(ref cena, (nuint)canto).AsByte();
        Vector128<byte> b = Vector128.LoadUnsafe(ref cena, (nuint)(canto + FormatoQuadro.Largura)).AsByte();
        Vector128<byte> c = Vector128.LoadUnsafe(ref cena, (nuint)(canto + 2 * FormatoQuadro.Largura)).AsByte();
        Vector128<byte> d = Vector128.LoadUnsafe(ref cena, (nuint)(canto + 3 * FormatoQuadro.Largura)).AsByte();

        if ((a | b | c | d) == Vector128<byte>.Zero)
        {
            return 0;
        }

        // Cada canal ao lado do mesmo canal do vizinho, para multiplicar e somar aos pares.
        Vector128<byte> pares = Vector128.Create((byte)0, 4, 1, 5, 2, 6, 3, 7, 8, 12, 9, 13, 10, 14, 11, 15);
        Vector128<sbyte> colunas = Unsafe.Add(ref pesosColunas, x & Fases - 1);
        Vector128<short> cima = Juntar(Linha(a, pares, colunas), Linha(b, pares, colunas));
        Vector128<short> baixo = Juntar(Linha(c, pares, colunas), Linha(d, pares, colunas));
        Vector128<short> soma = Ssse3.MultiplyHighRoundScale(cima, Unsafe.Add(ref pesosCima, y & Fases - 1)) +
            Ssse3.MultiplyHighRoundScale(baixo, Unsafe.Add(ref pesosBaixo, y & Fases - 1));
        soma = (soma + Sse2.UnpackHigh(soma.AsInt64(), soma.AsInt64()).AsInt16() + Vector128.Create((short)16)) >> 5;
        Vector128<byte> cor = Sse2.PackUnsignedSaturate(soma, soma);

        // O filtro passa um pouco dos limites junto das bordas; a cor nunca pode passar da opacidade.
        return Sse2.Min(cor, Ssse3.Shuffle(cor, Vector128.Create((byte)3))).AsUInt32().ToScalar();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<short> Linha(Vector128<byte> pixels, Vector128<byte> pares, Vector128<sbyte> pesos)
    {
        return Ssse3.MultiplyAddAdjacent(Ssse3.Shuffle(pixels, pares), pesos);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<short> Juntar(Vector128<short> uma, Vector128<short> outra)
    {
        return Sse2.UnpackLow(uma.AsInt64(), outra.AsInt64()).AsInt16() + Sse2.UnpackHigh(uma.AsInt64(), outra.AsInt64()).AsInt16();
    }
}
