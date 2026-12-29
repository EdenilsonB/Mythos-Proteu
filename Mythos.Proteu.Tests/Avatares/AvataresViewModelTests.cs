using System.IO;
using System.Windows.Media;
using Mythos.Proteu.App.Avatar;
using Mythos.Proteu.App.Services.Avatares;
using Mythos.Proteu.App.ViewModels;
using Mythos.Proteu.Camera.Quadros;
using Mythos.Proteu.Tests.Apoio;
using static Mythos.Proteu.Tests.Apoio.QuadrosTeste;

namespace Mythos.Proteu.Tests.Avatares;

public sealed class AvataresViewModelTests : IDisposable
{
    private readonly PastaTeste _pasta = new();
    private readonly FilaTela _tela = new();
    private readonly DialogosFalsos _dialogos = new();
    private readonly AvataresService _servico;
    private readonly List<uint> _preparados = [];
    private int _alteracoes;

    public AvataresViewModelTests()
    {
        _servico = new AvataresService(_pasta.Em("dados"), AvataresTeste.Inventar(null,
            (ColecaoAvatares.Padrao, Colors.Red, [1, 1, 1, 1]), ("outro", Colors.Lime, [1, 1, 1, 1])));
    }

    public void Dispose() => _pasta.Dispose();

    [Fact]
    public void Importar_guarda_escolhe_e_continua_na_proxima_vez()
    {
        AvataresViewModel tela = Abrir();
        Assert.False(tela.PodeRemover);
        Assert.False(tela.RemoverCommand.CanExecute(null));

        Importar(tela, "Zeca", Colors.Blue);
        Importar(tela, "ana", Colors.Blue);

        Assert.Equal([ColecaoAvatares.Padrao, "outro", "ana", "Zeca"], Nomes(tela));
        Assert.Equal("ana", tela.Escolhido.Nome);
        Assert.True(tela.PodeRemover);
        Assert.Equal(2, _alteracoes);
        Assert.Equal(0, _dialogos.Perguntas);
        Assert.Null(tela.Aviso);
        _tela.Ate(() => _preparados.LastOrDefault() == Azul && tela.Disponiveis.All(avatar => avatar.Miniatura is not null));

        Assert.Equal("ana", Abrir("ana").Escolhido.Nome);
    }

    [Fact]
    public void Mesmo_nome_de_um_importado_pergunta_antes_de_substituir()
    {
        AvataresViewModel tela = Abrir();
        Importar(tela, "Ana", Colors.Blue);
        _tela.Ate(() => _preparados.LastOrDefault() == Azul);
        byte[] antes = File.ReadAllBytes(_pasta.Em("dados", "Avatares", "Ana.proteu"));

        _dialogos.Resposta = false;
        Importar(tela, "ANA", Colors.Lime);
        Assert.Equal(1, _dialogos.Perguntas);
        Assert.Equal(antes, File.ReadAllBytes(_pasta.Em("dados", "Avatares", "Ana.proteu")));

        // O escolhido tem o mesmo nome, mas o desenho é outro.
        _dialogos.Resposta = true;
        Importar(tela, "ANA", Colors.Lime);
        Assert.Equal([ColecaoAvatares.Padrao, "outro", "Ana"], Nomes(tela));
        Assert.Equal("Ana", tela.Escolhido.Nome);
        _tela.Ate(() => _preparados.LastOrDefault() == Verde);
    }

    [Fact]
    public void Mesmo_nome_de_um_do_programa_entra_com_outro_nome()
    {
        AvataresViewModel tela = Abrir();

        Importar(tela, ColecaoAvatares.Padrao, Colors.Blue);

        Assert.Equal(0, _dialogos.Perguntas);
        Assert.Equal(ColecaoAvatares.Padrao + " 2", tela.Escolhido.Nome);
        Assert.Equal(3, tela.Disponiveis.Count);
    }

    [Fact]
    public void Arquivo_ruim_vira_aviso_e_nada_muda()
    {
        AvataresViewModel tela = Abrir("outro");
        _dialogos.Avatar = _pasta.Em("ruim.proteu");
        File.WriteAllText(_dialogos.Avatar, "não é um avatar");

        Executar(tela.ImportarCommand);
        Assert.Contains("não é um avatar", tela.Aviso);

        // Só a imagem está estragada: passa pela leitura, e não pelo desenho.
        Dictionary<string, byte[]> arquivos = AvataresTeste.Desenhar(Colors.Blue, [1, 1, 1, 1]);
        arquivos["Olhos.Meio.png"] = [.. arquivos["Olhos.Meio.png"][..33], .. new byte[200]];
        File.WriteAllBytes(_dialogos.Avatar, AvataresTeste.Empacotar("ana", arquivos));
        Executar(tela.ImportarCommand);
        Assert.Contains("estragado", tela.Aviso);

        Assert.Equal("outro", tela.Escolhido.Nome);
        Assert.Equal(2, tela.Disponiveis.Count);
        Assert.Equal(0, _alteracoes);
        Assert.False(Directory.Exists(_pasta.Em("dados")));

        // Cancelar o seletor não faz nada.
        _dialogos.Avatar = null;
        Executar(tela.ImportarCommand);
        Assert.Equal(0, _alteracoes);
    }

    [Fact]
    public void Exportar_grava_o_escolhido_com_o_nome_dele()
    {
        AvataresViewModel tela = Abrir("outro");
        _dialogos.Destino = _pasta.Em("saida.proteu");

        Executar(tela.ExportarCommand);
        Assert.Equal("outro", _dialogos.NomeSugerido);
        Assert.Equal("outro", PacoteAvatar.Ler(_dialogos.Destino).Nome);

        // Uma pasta no lugar do arquivo.
        _dialogos.Destino = _pasta.Caminho;
        Executar(tela.ExportarCommand);
        Assert.Contains("Não foi possível gravar", tela.Aviso);
    }

    [Fact]
    public void Remover_confirma_e_volta_ao_padrao()
    {
        AvataresViewModel tela = Abrir();
        Importar(tela, "ana", Colors.Blue);
        _dialogos.Resposta = false;
        _tela.Fazer(() => tela.RemoverCommand.Execute(null));
        Assert.Equal("ana", tela.Escolhido.Nome);

        _dialogos.Resposta = true;
        _tela.Fazer(() => tela.RemoverCommand.Execute(null));

        Assert.Equal(ColecaoAvatares.Padrao, tela.Escolhido.Nome);
        Assert.False(tela.PodeRemover);
        Assert.Equal(2, _alteracoes);
        Assert.Equal([ColecaoAvatares.Padrao, "outro"], Nomes(tela));
        Assert.Empty(Directory.GetFiles(_pasta.Em("dados", "Avatares")));
        _tela.Ate(() => _preparados.LastOrDefault() == Vermelho);
        Assert.Null(tela.Aviso);
    }

    [Fact]
    public void Estragado_na_pasta_some_da_lista_e_da_lugar_ao_padrao()
    {
        Directory.CreateDirectory(_pasta.Em("dados", "Avatares"));
        File.WriteAllText(_pasta.Em("dados", "Avatares", "ana.proteu"), "estragado");
        File.WriteAllText(_pasta.Em("dados", "Avatares", "bia.proteu"), "estragado");

        AvataresViewModel tela = Abrir("ana");
        _tela.Fazer(tela.Preparar);
        _tela.Ate(() => _preparados.Count == 1 && tela.Disponiveis.Count == 2);

        Assert.Equal(Vermelho, _preparados[0]);
        Assert.Equal(ColecaoAvatares.Padrao, tela.Escolhido.Nome);
        Assert.Contains("ana não pôde ser lido", tela.Aviso);

        // Não é uma escolha do usuário, e o arquivo é dele.
        Assert.Equal(0, _alteracoes);
        Assert.Equal(2, Directory.GetFiles(_pasta.Em("dados", "Avatares")).Length);
    }

    private AvataresViewModel Abrir(string? escolhido = null)
    {
        AvataresViewModel? tela = null;
        _tela.Fazer(() => tela = new AvataresViewModel(_servico, _dialogos, escolhido));
        tela!.Preparado += desenho =>
        {
            uint[] quadro = new uint[FormatoQuadro.Pixels];
            desenho.Compor(quadro, default, new Fundo(0), new CenaAvatar());
            _preparados.Add(quadro[AvataresTeste.PontoCorpo]);
        };
        tela.Alterado += () =>
        {
            _alteracoes++;
            tela.Preparar();
        };
        return tela;
    }

    private void Importar(AvataresViewModel tela, string nome, Color cor)
    {
        _dialogos.Avatar = _pasta.Em("entrada.proteu");
        File.WriteAllBytes(_dialogos.Avatar, AvataresTeste.Empacotar(nome, AvataresTeste.Desenhar(cor, [1, 1, 1, 1])));
        Executar(tela.ImportarCommand);
    }

    private void Executar(CommunityToolkit.Mvvm.Input.IAsyncRelayCommand comando)
    {
        _tela.Fazer(() => comando.Execute(null));
        _tela.Ate(() => !comando.IsRunning);
    }

    private static IEnumerable<string> Nomes(AvataresViewModel tela) => tela.Disponiveis.Select(avatar => avatar.Nome);
}
