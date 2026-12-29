namespace Mythos.Proteu.App.Services.Origens;

/// <summary>
/// Um quadro já pronto, sempre o mesmo.
/// </summary>
public sealed class OrigemParada(uint[] pronto) : IOrigemQuadro
{
    private bool _desenhado;

    public bool Animada => false;

    public bool Desenhar(Span<uint> quadro)
    {
        if (_desenhado)
        {
            return false;
        }

        pronto.CopyTo(quadro);
        _desenhado = true;
        return true;
    }
}
