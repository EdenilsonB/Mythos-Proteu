using Mythos.Proteu.Camera.Quadros;

namespace Mythos.Proteu.App.Avatar;

/// <summary>
/// O avatar montado, reto e sem fundo, para ser deformado. Fica de um quadro para o outro: enquanto só a cabeça se inclina, não é
/// montado de novo. Uma por thread.
/// </summary>
public sealed class CenaAvatar
{
    private readonly uint[] _pixels = new uint[FormatoQuadro.Pixels];
    private readonly (int Inicio, int Fim)[] _trechos = new (int, int)[FormatoQuadro.Altura];
    private (DesenhoAvatar Desenho, PoseAvatar Pose)? _montada;

    public ReadOnlySpan<uint> Pixels => _pixels;

    public void Montar(DesenhoAvatar desenho, PoseAvatar pose)
    {
        (DesenhoAvatar, PoseAvatar) nova = (desenho, pose.Reta());

        if (_montada != nova)
        {
            Array.Clear(_pixels);
            desenho.Colar(_pixels, pose);
            _montada = nova;
            Medir();
        }
    }

    /// <summary>
    /// De onde até onde há avatar perto da linha.
    /// </summary>
    /// <param name="alcance">Pixels para cada lado, e linhas para cima e para baixo.</param>
    public (int Inicio, int Fim) Trecho(int linha, int alcance)
    {
        (int inicio, int fim) = (FormatoQuadro.Largura, 0);

        foreach ((int de, int ate) in _trechos.AsSpan(Math.Max(0, linha - alcance)..Math.Min(FormatoQuadro.Altura, linha + alcance + 1)))
        {
            (inicio, fim) = (Math.Min(inicio, de), Math.Max(fim, ate));
        }

        return (Math.Max(0, inicio - alcance), Math.Min(FormatoQuadro.Largura, fim + alcance));
    }

    private void Medir()
    {
        for (int y = 0; y < FormatoQuadro.Altura; y++)
        {
            ReadOnlySpan<uint> linha = _pixels.AsSpan(y * FormatoQuadro.Largura, FormatoQuadro.Largura);
            int inicio = linha.IndexOfAnyExcept(0u);
            _trechos[y] = inicio < 0 ? (FormatoQuadro.Largura, 0) : (inicio, linha.LastIndexOfAnyExcept(0u) + 1);
        }
    }
}
