using System.IO;
using System.Windows.Media;
using Mythos.Proteu.App.Avatar;
using Mythos.Proteu.App.Services.Fundos;
using Mythos.Proteu.App.ViewModels;
using Mythos.Proteu.Camera.Quadros;
using Mythos.Proteu.Tests.Apoio;
using static Mythos.Proteu.Tests.Apoio.QuadrosTeste;

namespace Mythos.Proteu.Tests.Fundos;

public sealed class FundosViewModelTests : IDisposable
{
    private readonly PastaTeste _pasta = new();
    private readonly FilaTela _tela = new();
    private readonly DialogosFalsos _dialogos = new();
    private readonly FundosService _servico;
    private int _preparados;

    public FundosViewModelTests()
    {
        _servico = new FundosService(_pasta.Em("dados"));
    }

    public void Dispose() => _pasta.Dispose();

    [Fact]
    public void Adicionar_escolhe_mostra_a_miniatura_e_repetida_nao_duplica()
    {
        FundosViewModel fundos = Abrir();
        Assert.False(fundos.TemEscolhido);

        Adicionar(fundos, Colors.Red);
        Assert.Equal(Vermelho, Cor(fundos));
        Adicionar(fundos, Colors.Blue);
        Assert.Equal(Azul, Cor(fundos));
        Assert.Equal(2, fundos.Guardados.Count);

        Adicionar(fundos, Colors.Red);
        Assert.Equal(2, fundos.Guardados.Count);
        Assert.Same(fundos.Guardados[0], fundos.Escolhido);
        _tela.Ate(() => fundos.Guardados.All(fundo => fundo.Miniatura is not null));

        _dialogos.Imagem = null;
        _tela.Fazer(() => fundos.AdicionarCommand.Execute(null));
        Assert.Null(fundos.Aviso);
    }

    [Fact]
    public void Imagem_ruim_vira_aviso_e_o_fundo_continua()
    {
        FundosViewModel fundos = Abrir();
        Adicionar(fundos, Colors.Red);
        _dialogos.Imagem = _pasta.Em("texto.png");
        File.WriteAllText(_dialogos.Imagem, "não é imagem");

        _tela.Fazer(() => fundos.AdicionarCommand.Execute(null));
        _tela.Ate(() => fundos.Aviso is not null);

        Assert.Contains("não é uma imagem", fundos.Aviso);
        Assert.Equal(Vermelho, Cor(fundos));
    }

    [Fact]
    public void Arrastando_o_desfoque_so_o_ultimo_valor_conta()
    {
        FundosViewModel fundos = Abrir();
        Adicionar(fundos, Colors.Red, Colors.Blue);
        Fundo nitido = fundos.Pronto!;
        _preparados = 0;

        _tela.Fazer(() =>
        {
            for (int i = 1; i <= 100; i++)
            {
                fundos.Desfoque = i;
            }
        });
        Assert.Same(nitido, fundos.Pronto);
        _tela.Ate(() => _preparados > 0);
        Thread.Sleep(200);
        _tela.Executar();

        Assert.Equal(1, _preparados);
        Assert.Equal(Desfoque.Aplicar(Quadro(nitido), 100), Quadro(fundos.Pronto!));
    }

    [Fact]
    public void Escolher_a_cor_durante_o_preparo_vale_mais()
    {
        FundosViewModel fundos = Abrir();
        Adicionar(fundos, Colors.Red);
        FundoGuardado imagem = fundos.Escolhido!;
        _preparados = 0;

        _tela.Fazer(() =>
        {
            fundos.Desfoque = 50;
            fundos.Escolhido = null;
        });
        Thread.Sleep(300);
        _tela.Executar();
        Assert.Null(fundos.Pronto);
        Assert.Equal(0, _preparados);

        _tela.Fazer(() => fundos.Escolhido = imagem);
        _tela.Ate(() => fundos.Pronto is not null);
    }

    [Fact]
    public void Remover_pergunta_antes_e_o_que_esta_em_uso_volta_para_a_cor()
    {
        FundosViewModel fundos = Abrir();
        Adicionar(fundos, Colors.Red);
        Adicionar(fundos, Colors.Blue);
        FundoGuardado vermelho = fundos.Guardados[0], azul = fundos.Guardados[1];

        _dialogos.Resposta = false;
        _tela.Fazer(() => azul.RemoverCommand.Execute(null));
        Assert.Equal(2, _servico.Listar().Count);

        _dialogos.Resposta = true;
        _tela.Fazer(() => vermelho.RemoverCommand.Execute(null));
        Assert.Same(azul, fundos.Escolhido);
        Assert.Equal([azul.Nome], _servico.Listar());

        _tela.Fazer(() => azul.RemoverCommand.Execute(null));
        Assert.Null(fundos.Escolhido);
        Assert.Null(fundos.Pronto);
        Assert.Empty(fundos.Guardados);
        Assert.Empty(_servico.Listar());
    }

    [Fact]
    public void Copia_ausente_ou_estragada_volta_para_a_cor_com_aviso()
    {
        FundosViewModel antes = Abrir();
        Adicionar(antes, Colors.Red);
        string nome = antes.Escolhido!.Nome, copia = _pasta.Em("dados", "fundos", nome);

        File.WriteAllText(copia, "estragada");
        FundosViewModel fundos = Abrir(nome);
        _tela.Ate(() => fundos.Aviso is not null);
        Assert.Null(fundos.Escolhido);
        Assert.Contains("voltou para a cor", fundos.Aviso);

        // Continua na lista, para poder ser removida.
        _tela.Fazer(() => Assert.Single(fundos.Guardados).RemoverCommand.Execute(null));
        Assert.False(File.Exists(copia));

        fundos = Abrir(nome);
        Assert.Null(fundos.Escolhido);
        Assert.Contains("voltou para a cor", fundos.Aviso);
    }

    private FundosViewModel Abrir(string? escolhido = null)
    {
        FundosViewModel? fundos = null;
        _tela.Fazer(() => fundos = new FundosViewModel(_servico, _dialogos, escolhido, 0, Colors.Black));
        fundos!.Preparado += () => _preparados++;
        return fundos;
    }

    private void Adicionar(FundosViewModel fundos, Color esquerda, Color? direita = null)
    {
        _dialogos.Imagem = _pasta.Gravar(ImagensTeste.Pintar(32, 18, (x, _) => x < 16 ? esquerda : direita ?? esquerda));
        int antes = _preparados;
        _tela.Fazer(() => fundos.AdicionarCommand.Execute(null));
        _tela.Ate(() => _preparados > antes && !fundos.AdicionarCommand.IsRunning);
    }

    private static uint Cor(FundosViewModel fundos) => Quadro(fundos.Pronto!)[0];

    private static uint[] Quadro(Fundo fundo)
    {
        uint[] quadro = new uint[FormatoQuadro.Pixels];
        fundo.Preencher(quadro);
        return quadro;
    }
}
