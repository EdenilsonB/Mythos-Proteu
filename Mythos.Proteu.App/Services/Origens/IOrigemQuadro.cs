namespace Mythos.Proteu.App.Services.Origens;

/// <summary>
/// De onde vem a imagem da câmera: uma imagem parada ou o avatar. Uma origem nova não muda nada depois dela (memória comum,
/// componente e registro no Windows).
/// </summary>
public interface IOrigemQuadro
{
    /// <summary>
    /// A imagem muda sozinha: é consultada 30 vezes por segundo, enquanto alguém a estiver vendo.
    /// </summary>
    bool Animada { get; }

    /// <summary>
    /// Desenha o quadro de agora: BGRA de 1280 x 720, de cima para baixo. Chamado na thread da transmissão.
    /// </summary>
    /// <returns>False se nada mudou desde o último, e o destino ficou como estava.</returns>
    bool Desenhar(Span<uint> quadro);
}
