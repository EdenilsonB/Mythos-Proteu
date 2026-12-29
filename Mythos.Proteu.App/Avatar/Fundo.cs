namespace Mythos.Proteu.App.Avatar;

/// <summary>
/// O que fica atrás do avatar: uma cor ou um quadro pronto. Não muda depois de criado: para trocar, publique outro.
/// </summary>
public sealed class Fundo
{
    private readonly uint _cor;
    private readonly uint[]? _quadro;

    /// <param name="cor">0xRRGGBB.</param>
    public Fundo(uint cor)
    {
        _cor = cor | 0xFF000000;
    }

    /// <param name="quadro">BGRA opaco, do tamanho do quadro da câmera. Não o altere depois.</param>
    public Fundo(uint[] quadro)
    {
        _quadro = quadro;
    }

    public void Preencher(Span<uint> destino)
    {
        if (_quadro is null)
        {
            destino.Fill(_cor);
        }
        else
        {
            _quadro.CopyTo(destino);
        }
    }
}
