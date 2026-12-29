using System.IO;
using Mythos.Proteu.App.Models;
using Mythos.Proteu.App.Services.Configuracoes;
using Mythos.Proteu.Tests.Apoio;

namespace Mythos.Proteu.Tests.App;

public sealed class ConfiguracaoServiceTests : IDisposable
{
    private readonly PastaTeste _pasta = new();
    private readonly ConfiguracaoService _servico;

    public ConfiguracaoServiceTests()
    {
        _servico = new ConfiguracaoService(_pasta.Em("dados"));
    }

    public void Dispose() => _pasta.Dispose();

    [Fact]
    public void Sem_arquivo_comeca_no_avatar_e_nao_cria_nada()
    {
        Assert.Equal(new ConfiguracaoProteu(Avatar: true), _servico.Ler());
        Assert.False(Directory.Exists(_pasta.Em("dados")));
    }

    [Fact]
    public void Guarda_e_le_de_volta()
    {
        ConfiguracaoProteu escolhida = new(@"C:\Imagens\praça & sol.png", "#FFFFFF", true, "{0.0.1}.{id}", 73,
            "0123456789abcdef0123456789abcdef.png", 35, "ana", 80);

        Assert.True(_servico.Gravar(new()));
        Assert.True(_servico.Gravar(escolhida));

        Assert.Equal(escolhida, _servico.Ler());
        Assert.Equal([_servico.Arquivo], Directory.GetFiles(_pasta.Em("dados")));
    }

    [Theory]
    [InlineData("{ \"imagem\": ")]
    [InlineData("")]
    [InlineData("[1, 2]")]
    public void Arquivo_estragado_fica_guardado_ao_lado(string conteudo)
    {
        Directory.CreateDirectory(_pasta.Em("dados"));
        File.WriteAllText(_servico.Arquivo, conteudo);

        Assert.Equal(new ConfiguracaoProteu(), _servico.Ler());
        Assert.Equal(conteudo, File.ReadAllText(_pasta.Em("dados", "config.invalido.json")));
    }

    [Theory]
    [InlineData("{ \"corFundo\": \"azul\", \"imagem\": \"  \" }")]
    [InlineData("{ \"corFundo\": null }")]
    [InlineData("null")]
    [InlineData("{ \"imagemFundo\": \"..\\\\foto.png\", \"desfoque\": -3 }")]
    [InlineData("{ \"avatarEscolhido\": \" \" }")]
    public void Valor_invalido_volta_ao_padrao(string conteudo)
    {
        Directory.CreateDirectory(_pasta.Em("dados"));
        File.WriteAllText(_servico.Arquivo, conteudo);

        Assert.Equal(new ConfiguracaoProteu(), _servico.Ler());
    }

    [Fact]
    public void De_antes_do_avatar_continua_na_imagem_parada()
    {
        Directory.CreateDirectory(_pasta.Em("dados"));
        File.WriteAllText(_servico.Arquivo, """{ "imagem": "C:\\foto.png", "corFundo": "#FFFFFF" }""");

        Assert.Equal(new ConfiguracaoProteu(@"C:\foto.png", "#FFFFFF", Avatar: false, Microfone: null, Sensibilidade: 50), _servico.Ler());
    }

    [Fact]
    public void De_antes_das_imagens_de_fundo_continua_com_a_cor()
    {
        Directory.CreateDirectory(_pasta.Em("dados"));
        File.WriteAllText(_servico.Arquivo, """{ "corFundo": "#5B3A8C", "avatar": true, "sensibilidade": 60 }""");

        Assert.Equal(new ConfiguracaoProteu(null, "#5B3A8C", true, null, 60, ImagemFundo: null, Desfoque: 0), _servico.Ler());
    }

    [Fact]
    public void De_antes_da_escolha_do_avatar_continua_no_padrao()
    {
        Directory.CreateDirectory(_pasta.Em("dados"));
        File.WriteAllText(_servico.Arquivo, """
            { "imagem": null, "corFundo": "#5B3A8C", "avatar": true, "microfone": null, "sensibilidade": 60, "imagemFundo": null, "desfoque": 20 }
            """);

        Assert.Equal(new ConfiguracaoProteu(null, "#5B3A8C", true, null, 60, null, 20, AvatarEscolhido: null, Movimento: 50), _servico.Ler());
    }

    [Theory]
    [InlineData(-5, 0)]
    [InlineData(900, 100)]
    public void Sensibilidade_fora_da_faixa_vai_para_o_limite(int gravada, int lida)
    {
        _servico.Gravar(new ConfiguracaoProteu(Sensibilidade: gravada));

        Assert.Equal(lida, _servico.Ler().Sensibilidade);
    }

    [Theory]
    [InlineData(-5, 0)]
    [InlineData(0, 0)]
    [InlineData(900, 100)]
    public void Movimento_fora_da_faixa_vai_para_o_limite(int gravado, int lido)
    {
        _servico.Gravar(new ConfiguracaoProteu(Movimento: gravado));

        Assert.Equal(lido, _servico.Ler().Movimento);
    }

    [Fact]
    public void Sem_poder_gravar_avisa_sem_quebrar()
    {
        File.WriteAllText(_pasta.Em("dados"), "um arquivo no lugar da pasta");

        Assert.False(_servico.Gravar(new()));
    }
}
