namespace Mythos.Proteu.App.Avatar;

/// <summary>
/// Os nomes são os das camadas do desenho.
/// </summary>
public enum FormatoBoca
{
    A,

    /// <summary>Larga, com os dentes à mostra: E e I.</summary>
    E,

    O,
    U
}

/// <param name="Passo">Zero para a fechada, que é uma só; depois, até a mais aberta que o desenho tiver no formato.</param>
public readonly record struct PosicaoBoca(FormatoBoca Formato, int Passo);

public enum Olhos
{
    Aberto,
    Meio,
    Quase,
    Fechado
}

/// <summary>
/// Um jeito do avatar. As subidas são em frações de pixel (<see cref="Camada.Fracoes"/>): em pixels inteiros, um movimento tão
/// pequeno andaria aos saltos.
/// </summary>
/// <param name="Subida">Do avatar inteiro.</param>
/// <param name="SubidaSobrancelhas">Além da <paramref name="Subida"/>.</param>
/// <param name="SubidaCabeca">Além da <paramref name="Subida"/>, em <see cref="PassosPorPixel"/>.</param>
/// <param name="Inclinacao">Da cabeça, em <see cref="PassosPorGrau"/>. Positiva para a direita de quem olha.</param>
/// <param name="Cabelo">Inclinação do cabelo, além da cabeça.</param>
public readonly record struct PoseAvatar(PosicaoBoca Boca = default, Olhos Olhos = Olhos.Aberto, int Subida = 0,
    int SubidaSobrancelhas = 0, int SubidaCabeca = 0, int Inclinacao = 0, int Cabelo = 0)
{
    /// <summary>
    /// Um passo move o alto do cabelo uns quatro centésimos de pixel: nem o balanço mais lento anda aos saltos.
    /// </summary>
    public const int PassosPorGrau = 256;

    public const int PassosPorPixel = 16;

    /// <summary>
    /// A mesma, com a cabeça no lugar.
    /// </summary>
    public PoseAvatar Reta() => this with { SubidaCabeca = 0, Inclinacao = 0, Cabelo = 0 };
}
