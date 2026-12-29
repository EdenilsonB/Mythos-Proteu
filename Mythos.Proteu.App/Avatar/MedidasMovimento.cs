namespace Mythos.Proteu.App.Avatar;

/// <summary>
/// Onde ficam a cabeça e o cabelo de um avatar, em pixels da imagem inteira. Gravado pelo gerador das camadas.
/// </summary>
/// <param name="Queixo">Altura: daí para cima, a cabeça se move por inteiro.</param>
/// <param name="Gola">Altura: daí para baixo, o corpo não se move. Entre as duas, o pescoço acompanha aos poucos.</param>
/// <param name="Eixo">x e y do ponto em volta do qual a cabeça se inclina.</param>
/// <param name="Rosto">x e y do centro do rosto.</param>
/// <param name="Cabelo">Distâncias do centro do rosto em que o cabelo começa a balançar e em que balança por inteiro.</param>
/// <param name="Nuca">Alturas em que o balanço do cabelo começa a sumir e em que acaba.</param>
public sealed record MedidasMovimento(double Queixo, double Gola, double[] Eixo, double[] Rosto, double[] Cabelo, double[] Nuca);
