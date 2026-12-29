namespace Mythos.Proteu.App.Models;

/// <summary>
/// O que o programa lembra entre uma abertura e outra.
/// </summary>
/// <param name="Imagem">Caminho da imagem escolhida; null para o desenho padrão.</param>
/// <param name="CorFundo">Em volta da imagem ou atrás do avatar, no formato #RRGGBB.</param>
/// <param name="Avatar">Avatar, ou imagem parada, como nas configurações de antes dele.</param>
/// <param name="Microfone">Id do microfone; null para o padrão do Windows.</param>
/// <param name="Sensibilidade">Do avatar ao microfone, de 0 a 100.</param>
/// <param name="ImagemFundo">Nome da cópia usada atrás do avatar; null para a cor.</param>
/// <param name="Desfoque">Da imagem de fundo, de 0 a 100.</param>
/// <param name="AvatarEscolhido">Nome do avatar; null para o padrão. Com um que não existe mais, o programa usa o padrão.</param>
/// <param name="Movimento">Da cabeça e do cabelo do avatar, de 0 a 100.</param>
public sealed record ConfiguracaoProteu(string? Imagem = null, string CorFundo = ConfiguracaoProteu.CorFundoPadrao,
    bool Avatar = false, string? Microfone = null, int Sensibilidade = ConfiguracaoProteu.SensibilidadePadrao,
    string? ImagemFundo = null, int Desfoque = 0, string? AvatarEscolhido = null,
    int Movimento = ConfiguracaoProteu.MovimentoPadrao)
{
    public const string CorFundoPadrao = "#17171C";
    public const int SensibilidadePadrao = 50;
    public const int MovimentoPadrao = 50;

    /// <summary>
    /// A de quem abre o programa pela primeira vez.
    /// </summary>
    public static ConfiguracaoProteu Inicial { get; } = new(Avatar: true);
}
