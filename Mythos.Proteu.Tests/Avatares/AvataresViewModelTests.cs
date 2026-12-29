using System.IO;
using System.Reflection;
using System.Windows.Media;
using Mythos.Proteu.App.Avatar;
using Mythos.Proteu.App.Services.Avatares;
using Mythos.Proteu.App.ViewModels;
using Mythos.Proteu.Camera.Quadros;
using Mythos.Proteu.Tests.Apoio;
using static Mythos.Proteu.Tests.Apoio.QuadrosTeste;

namespace Mythos.Proteu.Tests.Avatares;

[Collection(nameof(Pesados))]
public sealed class AvataresViewModelTests : IDisposable
{
    private readonly PastaTeste _pasta = new();
    private readonly FilaTela _tela = new();
    private readonly DialogosFalsos _dialogos = new();
    private readonly AvataresService _servico;
    private readonly List<uint> _preparados = [];
    private int _alteracoes;
    private int _renomeados;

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
        Assert.False(tela.PodeMudar);
        Assert.False(tela.RemoverCommand.CanExecute(null));
        Assert.False(tela.RenomearCommand.CanExecute(null));

        Importar(tela, "Zeca", Colors.Blue);
        Importar(tela, "ana", Colors.Blue);

        Assert.Equal([ColecaoAvatares.Padrao, "outro", "ana", "Zeca"], Nomes(tela));
        Assert.Equal("ana", tela.Escolhido.Nome);
        Assert.True(tela.PodeMudar);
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
        _dialogos.Destino = _pasta.Em("outro.proteu");

        Executar(tela.ExportarCommand);
        Assert.Equal("outro", _dialogos.NomeSugerido);
        Assert.Equal("outro", PacoteAvatar.Ler(_dialogos.Destino).Nome);

        // Uma pasta no lugar do arquivo.
        _dialogos.Destino = _pasta.Caminho;
        Executar(tela.ExportarCommand);
        Assert.Contains("Não foi possível gravar", tela.Aviso);
    }

    [Fact]
    public void Exportar_com_outro_nome_nao_muda_o_daqui()
    {
        AvataresViewModel tela = Abrir();
        Importar(tela, "ana", Colors.Blue);
        _dialogos.Destino = _pasta.Em("Tia Ana.proteu");

        Executar(tela.ExportarCommand);
        Assert.Equal("ana", _dialogos.NomeSugerido);
        Assert.Equal("ana", tela.Escolhido.Nome);

        _dialogos.Avatar = _dialogos.Destino;
        Executar(tela.ImportarCommand);
        Assert.Equal("Tia Ana", tela.Escolhido.Nome);
        Assert.Equal([ColecaoAvatares.Padrao, "outro", "ana", "Tia Ana"], Nomes(tela));
    }

    [Fact]
    public void Renomear_mantem_o_escolhido_a_miniatura_e_o_desenho()
    {
        AvataresViewModel tela = Abrir();
        Importar(tela, "bia", Colors.Blue);
        Importar(tela, "caio", Colors.Blue);
        Importar(tela, "ana", Colors.Blue);
        _tela.Ate(() => _preparados.LastOrDefault() == Azul && tela.Disponiveis.All(avatar => avatar.Miniatura is not null));
        AvatarDisponivel avatar = tela.Escolhido;
        object? miniatura = avatar.Miniatura;
        (int preparados, int alteracoes) = (_preparados.Count, _alteracoes);

        Renomear(tela, "Zeca");

        Assert.Same(avatar, tela.Escolhido);
        Assert.Same(miniatura, avatar.Miniatura);
        Assert.Equal([ColecaoAvatares.Padrao, "outro", "bia", "caio", "Zeca"], Nomes(tela));
        Assert.Equal(["bia", "caio", "Zeca"], _servico.Importados());
        Assert.Equal(1, _renomeados);

        // Só as maiúsculas, e para o meio da lista.
        Renomear(tela, "ZECA");
        Assert.Equal("ZECA", _servico.Existente("zeca"));
        Renomear(tela, "Bruno");
        Assert.Equal([ColecaoAvatares.Padrao, "outro", "bia", "Bruno", "caio"], Nomes(tela));
        Assert.Equal(3, _renomeados);

        // Igual, ou cancelado: nada.
        Renomear(tela, "Bruno");
        Renomear(tela);
        Assert.Equal(3, _renomeados);
        Assert.Empty(_dialogos.Recusas);
        Assert.Null(tela.Aviso);
        Assert.Equal((preparados, alteracoes), (_preparados.Count, _alteracoes));
    }

    [Fact]
    public void Nome_que_nao_serve_e_recusado_com_o_dialogo_aberto()
    {
        AvataresViewModel tela = Abrir();
        Importar(tela, "bia", Colors.Blue);
        Importar(tela, "ana", Colors.Lime);
        byte[] bia = File.ReadAllBytes(_pasta.Em("dados", "Avatares", "bia.proteu"));

        Renomear(tela, "BIA", ColecaoAvatares.Padrao.ToUpperInvariant(), "", "???", "a/b", "con", new string('a', PacoteAvatar.NomeMaximo + 1), "Ana 2");

        Assert.Equal(7, _dialogos.Recusas.Count);
        Assert.All(_dialogos.Recusas.Take(2), motivo => Assert.Contains("Já existe", motivo));
        Assert.Contains("Digite", _dialogos.Recusas[2]);
        Assert.All(_dialogos.Recusas.Skip(3).Take(2), motivo => Assert.Contains("Use só letras", motivo));
        Assert.Contains("Windows", _dialogos.Recusas[5]);
        Assert.Contains("até", _dialogos.Recusas[6]);
        Assert.Equal(["Ana 2", "bia"], _servico.Importados());
        Assert.Equal(bia, File.ReadAllBytes(_pasta.Em("dados", "Avatares", "bia.proteu")));
    }

    [Fact]
    public void Renomear_que_falha_no_Windows_avisa_e_nada_muda()
    {
        AvataresViewModel tela = Abrir();
        Importar(tela, "ana", Colors.Blue);
        _tela.Ate(() => _preparados.LastOrDefault() == Azul && tela.Escolhido.Miniatura is not null);

        using (new FileStream(_pasta.Em("dados", "Avatares", "ana.proteu"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Renomear(tela, "Zeca");
        }

        Assert.Contains("Não foi possível renomear", tela.Aviso);
        Assert.Equal("ana", tela.Escolhido.Nome);
        Assert.Equal(["ana"], _servico.Importados());
        Assert.Equal(0, _renomeados);
    }

    [Fact]
    public void Renomear_com_o_desenho_e_a_miniatura_em_preparo_nao_perde_o_avatar()
    {
        _servico.Guardar(PacoteAvatar.Ler(AvataresTeste.Empacotar("ana", AvataresTeste.Desenhar(Colors.Blue, [1, 1, 1, 1]))), "ana");
        AvataresViewModel tela;

        // Com o acesso preso aqui, as leituras já pedidas, com o nome antigo, só andam depois da troca.
        Lock acesso = (Lock)typeof(AvataresService).GetField("_acesso", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(_servico)!;

        lock (acesso)
        {
            tela = Abrir("ana");
            _tela.Fazer(tela.Preparar);
            _tela.Ate(() => tela.Disponiveis.Count(avatar => avatar.Miniatura is not null) == 2);
            Thread.Sleep(100);
            Renomear(tela, "Zeca");
        }

        _tela.Ate(() => _preparados.LastOrDefault() == Azul && tela.Escolhido.Miniatura is not null);
        Assert.Equal("Zeca", tela.Escolhido.Nome);
        Assert.Equal(3, tela.Disponiveis.Count);
        Assert.Null(tela.Aviso);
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
        Assert.False(tela.PodeMudar);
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
        tela.Renomeado += () => _renomeados++;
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

    private void Renomear(AvataresViewModel tela, params string[] digitados)
    {
        Array.ForEach(digitados, _dialogos.Digitados.Enqueue);
        _tela.Fazer(() => tela.RenomearCommand.Execute(null));
    }

    private void Executar(CommunityToolkit.Mvvm.Input.IAsyncRelayCommand comando)
    {
        _tela.Fazer(() => comando.Execute(null));
        _tela.Ate(() => !comando.IsRunning);
    }

    private static IEnumerable<string> Nomes(AvataresViewModel tela) => tela.Disponiveis.Select(avatar => avatar.Nome);
}
