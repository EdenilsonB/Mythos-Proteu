namespace Mythos.Proteu.App.Avatar;

/// <summary>
/// O camadas.json de um avatar.
/// </summary>
/// <param name="Tamanho">Lado da imagem inteira, que é quadrada.</param>
/// <param name="Camadas">Por nome: x, y, largura e altura na imagem inteira.</param>
public sealed record ListaCamadas(int Tamanho, Dictionary<string, int[]> Camadas, MedidasMovimento Movimento)
{
    public const string Arquivo = "camadas.json";
}
