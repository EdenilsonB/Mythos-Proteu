using System.Numerics;
using System.Windows;
using Mythos.Proteu.Camera.Quadros;

namespace Mythos.Proteu.App.Avatar;

/// <summary>
/// Uma parte do avatar já desenhada, só na área que ela ocupa, pronta para ser colada no quadro.
/// </summary>
public sealed class Camada
{
    /// <summary>
    /// Posições por pixel. Cada uma é um desenho à parte.
    /// </summary>
    public const int Fracoes = 4;

    // Pixels com a cor já multiplicada pela opacidade.
    private readonly uint[][] _pixels = new uint[Fracoes][];
    private readonly Int32Rect _area;

    /// <param name="escala">Da imagem para a cena.</param>
    /// <param name="cenaX">Onde a imagem inteira, e não a camada, começa na cena: assim todas encaixam no mesmo ponto.</param>
    /// <param name="cenaY">Idem, na altura.</param>
    public Camada(ImagemCamada imagem, double escala, double cenaX, double cenaY)
    {
        // Em volta, o que o filtro espalha; em cima, também a posição mais alta das frações. Embaixo, sobra o que passa do quadro:
        // ao subir, aparece.
        const int margem = 3;
        int x = Math.Max(0, (int)(cenaX + imagem.X * escala) - margem);

        // Uma camada fora da cena, o que pode haver na miniatura, fica sem largura.
        int direita = Math.Max(x, Math.Min(FormatoQuadro.Largura, (int)(cenaX + (imagem.X + imagem.Largura) * escala) + margem));
        int y = (int)Math.Floor(cenaY + imagem.Y * escala) - margem;
        int baixo = (int)Math.Ceiling(cenaY + (imagem.Y + imagem.Altura) * escala) + margem;
        _area = new Int32Rect(x, y, direita - x, baixo - y);
        Vector4[] colunas = imagem.ReduzirColunas(escala, cenaX, x, _area.Width);

        // O mesmo filtro em todas: nenhuma fica mais nítida do que a outra.
        for (int fracao = 0; fracao < Fracoes; fracao++)
        {
            _pixels[fracao] = imagem.ReduzirLinhas(colunas, _area.Width, escala, cenaY - (double)fracao / Fracoes, y, _area.Height);
        }
    }

    public long Bytes => _pixels.Sum(pixels => pixels.LongLength * sizeof(uint));

    /// <param name="subida">Em frações de pixel.</param>
    public void Colar(Span<uint> quadro, int subida)
    {
        (int linhas, int fracao) = Math.DivRem(subida, Fracoes);
        uint[] pixels = _pixels[fracao];
        int topo = _area.Y - linhas;

        for (int linha = Math.Max(0, -topo); linha < Math.Min(_area.Height, FormatoQuadro.Altura - topo); linha++)
        {
            ReadOnlySpan<uint> origem = pixels.AsSpan(linha * _area.Width, _area.Width);
            Colar(origem, quadro.Slice((topo + linha) * FormatoQuadro.Largura + _area.X, _area.Width));
        }
    }

    /// <summary>
    /// Pixel a pixel, um sobre o outro.
    /// </summary>
    public static void Colar(ReadOnlySpan<uint> origem, Span<uint> destino)
    {
        for (int i = 0; i < origem.Length; i++)
        {
            uint cor = origem[i], opacidade = cor >> 24;

            if (opacidade == 255)
            {
                destino[i] = cor;
            }
            else if (opacidade != 0)
            {
                destino[i] = cor + Atenuar(destino[i], 255 - opacidade);
            }
        }
    }

    // Divide os quatro canais por 255, arredondando, dois de cada vez.
    public static uint Atenuar(uint cor, uint fator)
    {
        uint pares = (cor & 0x00FF00FF) * fator + 0x00800080;
        uint impares = (cor >> 8 & 0x00FF00FF) * fator + 0x00800080;
        pares = pares + (pares >> 8 & 0x00FF00FF) >> 8 & 0x00FF00FF;
        impares = impares + (impares >> 8 & 0x00FF00FF) & 0xFF00FF00;
        return pares | impares;
    }
}
