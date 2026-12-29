using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Mythos.Proteu.App.Services.Fundos;
using Mythos.Proteu.App.Services.Origens;
using Mythos.Proteu.Camera.Quadros;
using Mythos.Proteu.Tests.Apoio;
using static Mythos.Proteu.Tests.Apoio.QuadrosTeste;

namespace Mythos.Proteu.Tests.Fundos;

public sealed class FundosServiceTests : IDisposable
{
    private readonly PastaTeste _pasta = new();
    private readonly FundosService _fundos;

    public FundosServiceTests()
    {
        _fundos = new FundosService(_pasta.Em("dados"));
    }

    public void Dispose() => _pasta.Dispose();

    [Theory]
    [InlineData(1280, 720, 0, 0, 1280, 720)]
    [InlineData(2560, 1440, 0, 0, 2560, 1440)]
    [InlineData(1600, 800, 89, 0, 1422, 800)]
    [InlineData(720, 1280, 0, 437, 720, 405)]
    [InlineData(64, 64, 0, 14, 64, 36)]
    [InlineData(1, 5000, 0, 2499, 1, 1)]
    [InlineData(5000, 1, 2499, 0, 2, 1)]
    public void Corta_so_o_que_passa_pelo_centro(int largura, int altura, int x, int y, int l, int a)
    {
        Assert.Equal(new Int32Rect(x, y, l, a), FundosService.ParteCentral(largura, altura));
    }

    [Theory]
    [InlineData(400, 1000)]
    [InlineData(3000, 900)]
    [InlineData(80, 60)]
    public void Preenche_o_quadro_sem_deformar(int largura, int altura)
    {
        // Um quadrado verde no meio, com a borda da imagem azul: ela é cortada ou encosta na borda do quadro.
        double lado = Math.Min(largura, altura * 16 / 9.0) / 4;
        BitmapSource imagem = ImagensTeste.Pintar(largura, altura, (x, y) =>
            Math.Abs(x + 0.5 - largura / 2.0) < lado / 2 && Math.Abs(y + 0.5 - altura / 2.0) < lado / 2 ? Colors.Lime : Colors.Red);

        uint[] quadro = _fundos.Ler(_fundos.Adicionar(_pasta.Gravar(imagem)), Colors.Blue);

        Assert.All(new[] { 0, FormatoQuadro.Largura - 1, FormatoQuadro.Pixels - FormatoQuadro.Largura, FormatoQuadro.Pixels - 1 },
            canto => Assert.Equal(Vermelho, quadro[canto]));
        int deitado = Enumerable.Range(0, FormatoQuadro.Largura).Count(x => EhVerde(quadro[360 * FormatoQuadro.Largura + x]));
        int emPe = Enumerable.Range(0, FormatoQuadro.Altura).Count(y => EhVerde(quadro[y * FormatoQuadro.Largura + 640]));
        Assert.InRange(deitado, 300, 340);
        Assert.InRange(Math.Abs(deitado - emPe), 0, 16);

        static bool EhVerde(uint pixel) => (pixel >> 8 & 255) > 127;
    }

    [Fact]
    public void Guarda_uma_copia_do_tamanho_do_quadro_que_nao_depende_do_original()
    {
        string original = _pasta.Gravar(ImagensTeste.Lisa(3000, 2000, Colors.Lime));
        string nome = _fundos.Adicionar(original);
        File.Delete(original);

        Assert.Equal([nome], _fundos.Listar());
        Assert.Equal(Liso(Verde), _fundos.Ler(nome, Colors.Black));
        BitmapSource miniatura = _fundos.Miniatura(nome)!;
        Assert.True(miniatura.IsFrozen);
        Assert.Equal((96, 54), (miniatura.PixelWidth, miniatura.PixelHeight));

        using FileStream copia = File.OpenRead(Assert.Single(Directory.GetFiles(_pasta.Em("dados", "fundos"))));
        BitmapFrame quadro = BitmapFrame.Create(copia, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        Assert.Equal((FormatoQuadro.Largura, FormatoQuadro.Altura), (quadro.PixelWidth, quadro.PixelHeight));
    }

    [Fact]
    public void Transparente_mostra_a_cor()
    {
        string nome = _fundos.Adicionar(_pasta.Gravar(ImagensTeste.Lisa(160, 90, Colors.Transparent)));

        Assert.Equal(Liso(Azul), _fundos.Ler(nome, Colors.Blue));
        Assert.Equal(Liso(Verde), _fundos.Ler(nome, Colors.Lime));
    }

    [Fact]
    public void Mesma_imagem_nao_e_guardada_duas_vezes_e_a_copia_estragada_e_refeita()
    {
        string original = _pasta.Gravar(ImagensTeste.Lisa(50, 50, Colors.Red)), igual = _pasta.Em("outro nome.png");
        File.Copy(original, igual);
        string nome = _fundos.Adicionar(original);

        Assert.Equal(nome, _fundos.Adicionar(igual));
        Assert.Single(_fundos.Listar());

        File.WriteAllText(_pasta.Em("dados", "fundos", nome), "estragada");
        Assert.Null(_fundos.Miniatura(nome));
        Assert.Throws<ImagemInvalidaException>(() => _fundos.Ler(nome, Colors.Black));
        Assert.Equal(nome, _fundos.Adicionar(original));
        Assert.Equal(Liso(Vermelho), _fundos.Ler(nome, Colors.Black));
    }

    [Fact]
    public void Remover_apaga_so_a_copia()
    {
        string original = _pasta.Gravar(ImagensTeste.Lisa(50, 50, Colors.Red));
        byte[] antes = File.ReadAllBytes(original);
        string nome = _fundos.Adicionar(original), outro = _fundos.Adicionar(_pasta.Gravar(ImagensTeste.Lisa(50, 50, Colors.Blue)));

        Assert.True(_fundos.Remover(nome));
        Assert.True(_fundos.Remover(nome));

        Assert.Equal([outro], _fundos.Listar());
        Assert.Equal(antes, File.ReadAllBytes(original));
    }

    [Fact]
    public void Passou_do_limite_avisa_mas_as_repetidas_continuam_valendo()
    {
        string pasta = Directory.CreateDirectory(_pasta.Em("dados", "fundos")).FullName;
        string original = _pasta.Gravar(ImagensTeste.Lisa(9, 9, Colors.Red));
        string nome = _fundos.Adicionar(original);

        for (int i = 1; i < FundosService.Maximo; i++)
        {
            File.WriteAllText(Path.Combine(pasta, i.ToString("x32") + ".png"), "");
        }

        string mensagem = Assert.Throws<ImagemInvalidaException>(() =>
            _fundos.Adicionar(_pasta.Gravar(ImagensTeste.Lisa(9, 9, Colors.Blue)))).Message;
        Assert.Contains("Remova um", mensagem);
        Assert.Equal(FundosService.Maximo, _fundos.Listar().Count);
        Assert.Equal(nome, _fundos.Adicionar(original));
    }

    [Fact]
    public void Arquivo_que_nao_e_imagem_vira_mensagem_e_nada_e_guardado()
    {
        string texto = _pasta.Em("texto.png");
        File.WriteAllText(texto, "não é imagem");

        Assert.Contains("não é uma imagem", Assert.Throws<ImagemInvalidaException>(() => _fundos.Adicionar(texto)).Message);
        Assert.Contains("não está mais", Assert.Throws<ImagemInvalidaException>(() => _fundos.Adicionar(texto + "x")).Message);
        Assert.Empty(_fundos.Listar());
    }

    [Fact]
    public void Sem_poder_gravar_vira_mensagem()
    {
        File.WriteAllText(_pasta.Em("dados"), "um arquivo no lugar da pasta");

        string mensagem = Assert.Throws<ImagemInvalidaException>(() =>
            _fundos.Adicionar(_pasta.Gravar(ImagensTeste.Lisa(9, 9, Colors.Red)))).Message;
        Assert.Contains("guardar a cópia", mensagem);
    }

    [Theory]
    [InlineData("..\\config.json")]
    [InlineData("C:\\foto.png")]
    [InlineData("0123456789abcdef0123456789abcdef.png\n")]
    [InlineData("..\\0123456789abcdef0123456789abcdef.png")]
    public void Nome_de_fora_da_pasta_e_recusado(string nome)
    {
        Assert.False(FundosService.NomeValido(nome));
        Assert.Throws<ArgumentException>(() => _fundos.Remover(nome));
    }
}
