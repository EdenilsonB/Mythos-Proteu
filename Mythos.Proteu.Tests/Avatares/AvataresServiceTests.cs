using System.IO;
using System.Windows.Media;
using Mythos.Proteu.App.Avatar;
using Mythos.Proteu.App.Services.Avatares;
using Mythos.Proteu.Tests.Apoio;

namespace Mythos.Proteu.Tests.Avatares;

[Collection(nameof(Pesados))]
public sealed class AvataresServiceTests : IDisposable
{
    private readonly PastaTeste _pasta = new();
    private readonly AvataresService _servico;

    public AvataresServiceTests()
    {
        _servico = new AvataresService(_pasta.Em("dados"), AvataresTeste.Inventar(null, (ColecaoAvatares.Padrao, Colors.Red, [2, 1, 3, 1])));
    }

    public void Dispose() => _pasta.Dispose();

    [Fact]
    public void Sem_a_pasta_so_ha_os_do_programa_e_nada_e_criado()
    {
        Assert.Equal([ColecaoAvatares.Padrao], _servico.Embutidos);
        Assert.Empty(_servico.Importados());
        Assert.True(_servico.Remover("nenhum"));
        Assert.False(Directory.Exists(_pasta.Em("dados")));
    }

    [Fact]
    public void Exportar_e_importar_de_volta_da_o_mesmo_avatar()
    {
        // O do programa, e depois o que foi importado.
        string um = _pasta.Em("um.proteu"), dois = _pasta.Em("dois.proteu");
        _servico.Exportar(ColecaoAvatares.Padrao, um);
        PacoteAvatar primeiro = PacoteAvatar.Ler(um);
        Assert.Equal("um", primeiro.Nome);
        _servico.Guardar(primeiro, "ana");
        _servico.Exportar("ana", dois);
        PacoteAvatar segundo = PacoteAvatar.Ler(dois);
        Assert.Equal("dois", segundo.Nome);

        foreach ((string nome, byte[] dados) in AvataresTeste.Desenhar(Colors.Red, [2, 1, 3, 1]))
        {
            Assert.Equal(dados, Tudo(primeiro.Abrir(nome)));
            Assert.Equal(dados, Tudo(segundo.Abrir(nome)));
        }

        Assert.Equal([2, 1, 3, 1], Enum.GetValues<FormatoBoca>().Select(_servico.Carregar("ana").Passos));
        Assert.True(_servico.Miniatura("ana").IsFrozen);

        // Nada pela metade ao lado.
        Assert.Equal([dois, um], Directory.GetFiles(_pasta.Caminho).Order());
        Assert.Equal(["ana.proteu"], Directory.GetFiles(_pasta.Em("dados", "Avatares")).Select(Path.GetFileName));
    }

    [Fact]
    public void Todo_avatar_do_programa_pode_ser_exportado_e_importado()
    {
        AvataresService servico = new(_pasta.Em("dados"), ColecaoAvatares.Embutida);

        Assert.All(servico.Embutidos, nome =>
        {
            servico.Exportar(nome, _pasta.Em(nome + ".proteu"));
            PacoteAvatar pacote = PacoteAvatar.Ler(_pasta.Em(nome + ".proteu"));
            pacote.Experimentar();
            Assert.Equal(nome, pacote.Nome);
        });
    }

    [Fact]
    public void Lista_so_os_arquivos_com_nome_certo_e_em_ordem()
    {
        PacoteAvatar pacote = Pacote();
        _servico.Guardar(pacote, "Bia");
        _servico.Guardar(pacote, "ana");
        _servico.Guardar(pacote, "Érica");

        foreach (string nome in new[] { "nota.txt", "a.b.proteu", "x.novo", ColecaoAvatares.Padrao.ToUpperInvariant() + ".proteu" })
        {
            File.WriteAllText(_pasta.Em("dados", "Avatares", nome), "x");
        }

        Assert.Equal(["ana", "Bia", "Érica"], _servico.Importados());
        Assert.Equal("Bia", _servico.Existente("BIA"));
        Assert.Null(_servico.Existente("bi"));
    }

    [Fact]
    public void Nome_ocupado_ganha_numero()
    {
        Assert.Equal("ana", _servico.NomeLivre("ana"));
        Assert.Equal("Generico1 2", _servico.NomeLivre("Generico1"));
        _servico.Guardar(Pacote(), "generico1 2");
        Assert.Equal("generico1 3", _servico.NomeLivre("generico1"));

        string comprido = new('a', PacoteAvatar.NomeMaximo);
        _servico.Guardar(Pacote(), comprido);
        string livre = _servico.NomeLivre(comprido);
        Assert.Equal(PacoteAvatar.NomeMaximo, livre.Length);
        Assert.EndsWith("a 2", livre);
    }

    [Theory]
    [InlineData("Meu avatar.proteu", "Meu avatar")]
    [InlineData("v1.2 final.PROTEU", "v1 2 final")]
    [InlineData("sem extensão", "sem extensão")]
    [InlineData("#!.proteu", "ana")]
    [InlineData(".proteu", "ana")]
    public void Nome_do_arquivo_exportado_vira_o_do_avatar(string arquivo, string nome)
    {
        _servico.Guardar(Pacote(), "ana");

        _servico.Exportar("ana", _pasta.Em(arquivo));

        Assert.Equal(nome, PacoteAvatar.Ler(_pasta.Em(arquivo)).Nome);
        Assert.Equal(["ana"], _servico.Importados());
    }

    [Fact]
    public void Renomear_ou_guardar_sem_permissao_nao_passa_por_cima_de_outro()
    {
        _servico.Guardar(Pacote(), "ana");
        _servico.Guardar(Pacote(), "bia");

        Assert.False(_servico.Renomear("ana", "BIA"));
        Assert.False(_servico.Renomear("ana", ColecaoAvatares.Padrao));
        Assert.False(_servico.Renomear("ninguém", "caio"));
        Assert.Throws<ArgumentException>(() => _servico.Renomear("ana", "..\\fora"));
        Assert.Throws<AvatarInvalidoException>(() => _servico.Guardar(Pacote(), "bia", substituir: false));

        Assert.Equal(["ana", "bia"], _servico.Importados());
        Assert.Equal(2, Directory.GetFiles(_pasta.Em("dados", "Avatares")).Length);
        Assert.True(_servico.Renomear("ana", "ANA"));
        Assert.Equal(["ANA", "bia"], _servico.Importados());
    }

    [Theory]
    [InlineData("..\\fora")]
    [InlineData("a/b")]
    [InlineData("C:\\x")]
    [InlineData("")]
    public void Nome_que_sai_da_pasta_nao_passa(string nome)
    {
        Assert.Throws<ArgumentException>(() => _servico.Guardar(Pacote(), nome));
        Assert.Throws<ArgumentException>(() => _servico.Remover(nome));
    }

    [Fact]
    public void Gravacao_que_falha_mantem_o_que_havia()
    {
        _servico.Guardar(Pacote(), "ana");
        string arquivo = _pasta.Em("dados", "Avatares", "ana.proteu");
        byte[] antes = File.ReadAllBytes(arquivo);

        using (new FileStream(arquivo, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.Throws<AvatarInvalidoException>(() => _servico.Guardar(Pacote(), "ana"));
            Assert.False(_servico.Remover("ana"));
        }

        Assert.Equal(antes, File.ReadAllBytes(arquivo));
        Assert.Single(Directory.GetFiles(_pasta.Em("dados", "Avatares")));
        Assert.True(_servico.Remover("ana"));
        Assert.Empty(_servico.Importados());
    }

    [Fact]
    public async Task Remover_ou_trocar_nao_falha_com_o_programa_lendo_o_mesmo_arquivo()
    {
        PacoteAvatar pacote = Pacote();
        _servico.Guardar(pacote, "ana");
        using CancellationTokenSource fim = new();
        Task leitura = Task.Run(() =>
        {
            while (!fim.IsCancellationRequested)
            {
                try
                {
                    _servico.Miniatura("ana");
                }
                catch (AvatarInvalidoException)
                {
                    // Entre a remoção e a volta.
                }
            }
        });

        for (int vez = 0; vez < 60; vez++)
        {
            _servico.Guardar(pacote, "ana");
            Assert.True(_servico.Remover("ana"));
            _servico.Guardar(pacote, "ana");
        }

        fim.Cancel();
        await leitura;
    }

    [Fact]
    public void Estragado_ou_apagado_por_fora_vira_erro_com_mensagem()
    {
        _servico.Guardar(Pacote(), "ana");
        File.WriteAllText(_pasta.Em("dados", "Avatares", "ana.proteu"), "estragado");

        Assert.Throws<AvatarInvalidoException>(() => _servico.Carregar("ana"));
        Assert.Throws<AvatarInvalidoException>(() => _servico.Miniatura("ana"));
        Assert.Throws<AvatarInvalidoException>(() => _servico.Carregar("nunca existiu"));
        Assert.Throws<AvatarInvalidoException>(() => _servico.Exportar("ana", _pasta.Em("saida.proteu")));
        Assert.False(File.Exists(_pasta.Em("saida.proteu")));
    }

    [Fact]
    public void Camada_fora_do_rosto_nao_derruba_a_miniatura()
    {
        // Cabe na imagem, mas a miniatura corta os lados dela.
        Dictionary<string, byte[]> arquivos = AvataresTeste.Desenhar(Colors.Red, [1, 1, 1, 1], esquerdaBase: 0, larguraBase: 5);

        PacoteAvatar.Ler(AvataresTeste.Empacotar("ana", arquivos)).Experimentar();
    }

    private static PacoteAvatar Pacote()
    {
        return PacoteAvatar.Ler(AvataresTeste.Empacotar("ana", AvataresTeste.Desenhar(Colors.Blue, [1, 1, 1, 1])));
    }

    private static byte[] Tudo(Stream origem)
    {
        using MemoryStream dados = new();
        origem.CopyTo(dados);
        return dados.ToArray();
    }
}
