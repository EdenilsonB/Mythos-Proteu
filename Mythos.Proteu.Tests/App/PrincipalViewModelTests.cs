using System.Collections.Concurrent;
using System.IO;
using System.Windows.Media;
using Mythos.Proteu.App.Avatar;
using Mythos.Proteu.App.Models;
using Mythos.Proteu.App.Services.Audio;
using Mythos.Proteu.App.Services.Avatares;
using Mythos.Proteu.App.Services.Camera;
using Mythos.Proteu.App.Services.Componente;
using Mythos.Proteu.App.Services.Configuracoes;
using Mythos.Proteu.App.Services.Fundos;
using Mythos.Proteu.App.Services.Sistema;
using Mythos.Proteu.App.ViewModels;
using Mythos.Proteu.Camera.Quadros;
using Mythos.Proteu.Tests.Apoio;
using static Mythos.Proteu.Tests.Apoio.QuadrosTeste;

namespace Mythos.Proteu.Tests.App;

/// <summary>
/// A janela sem a janela: câmera, elevação, diálogos e registro são falsos.
/// </summary>
public sealed class PrincipalViewModelTests : IDisposable
{
    private readonly PastaTeste _pasta = new();
    private readonly RegistroFalso _registro = new();
    private readonly CameraFalsa _camera = new();
    private readonly DialogosFalsos _dialogos = new();
    private readonly FilaTela _tela = new();
    private readonly AudioFalso _audio = new();
    private readonly AvataresService _avatares;
    private readonly ConcurrentQueue<string> _preparados = [];
    private readonly ManualResetEventSlim _podePreparar = new(true);
    private readonly EscutaMicrofone _escuta;
    private readonly string _memoria = NomeMemoria();
    private readonly List<string> _passos = [];
    private readonly Transmissao _transmissao;
    private readonly InstaladorComponente _instalador;
    private readonly ConfiguracaoService _configuracoes;
    private readonly FundosService _fundos;
    private (ResultadoElevacao Resultado, int Codigo) _elevacao = (ResultadoElevacao.Feito, 0);

    public PrincipalViewModelTests()
    {
        _transmissao = new Transmissao(() => MemoriaQuadros.Abrir(_memoria));
        _escuta = new EscutaMicrofone(_audio, TimeSpan.FromMilliseconds(50));
        _instalador = new InstaladorComponente(_registro, _pasta.Em("Mythos Proteu", "Camera"));
        _configuracoes = new ConfiguracaoService(_pasta.Em("dados"));
        _fundos = new FundosService(_pasta.Em("dados"));
        _avatares = new AvataresService(_pasta.Em("dados"), AvataresTeste.Inventar(nome =>
        {
            _preparados.Enqueue(nome);
            _podePreparar.Wait(6000);
        }, (ColecaoAvatares.Padrao, Colors.Red, [8, 5, 6, 4]), ("azul", Colors.Blue, [2, 1, 3, 1]), ("verde", Colors.Lime, [1, 1, 1, 1])));
    }

    public void Dispose()
    {
        _transmissao.Dispose();
        _escuta.Dispose();
        _podePreparar.Set();
        _pasta.Dispose();
    }

    [Fact]
    public async Task Sem_o_componente_so_deixa_instalar()
    {
        PrincipalViewModel tela = Abrir();

        Assert.True(tela.PrecisaInstalar);
        Assert.False(tela.PodeRemover);
        Assert.False(tela.AlternarCameraCommand.CanExecute(null));

        await tela.InstalarCommand.ExecuteAsync(null);

        Assert.Equal([PassoElevado.Instalar], _passos);
        Assert.False(tela.PrecisaInstalar);
        Assert.True(tela.PodeRemover);
        Assert.True(tela.AlternarCameraCommand.CanExecute(null));
    }

    [Fact]
    public async Task Elevacao_cancelada_ou_com_erro_vira_aviso()
    {
        PrincipalViewModel tela = Abrir();

        _elevacao = (ResultadoElevacao.Cancelado, 0);
        await tela.InstalarCommand.ExecuteAsync(null);
        Assert.Contains("cancelada", tela.Aviso);

        _elevacao = (ResultadoElevacao.Falhou, unchecked((int)0x80070020));
        await tela.InstalarCommand.ExecuteAsync(null);
        Assert.Contains("80070020", tela.Aviso);
        Assert.True(tela.PrecisaInstalar);
    }

    [Fact]
    public async Task Remover_pergunta_antes_e_nao_vale_com_a_camera_ligada()
    {
        _instalador.Instalar();
        PrincipalViewModel tela = Abrir();
        _dialogos.Resposta = false;

        await tela.RemoverCommand.ExecuteAsync(null);
        Assert.Empty(_passos);

        await tela.AlternarCameraCommand.ExecuteAsync(null);
        Assert.False(tela.RemoverCommand.CanExecute(null));
        await tela.AlternarCameraCommand.ExecuteAsync(null);

        _dialogos.Resposta = true;
        await tela.RemoverCommand.ExecuteAsync(null);
        Assert.Equal([PassoElevado.Remover], _passos);
        Assert.True(tela.PrecisaInstalar);
        Assert.False(tela.PodeRemover);
    }

    [Fact]
    public async Task Liga_mostra_em_uso_e_pergunta_antes_de_desligar()
    {
        _instalador.Instalar();
        PrincipalViewModel tela = Abrir();
        using MemoriaQuadros componente = MemoriaQuadros.Criar(_memoria)!;

        await tela.AlternarCameraCommand.ExecuteAsync(null);
        Assert.Equal("Câmera ligada", tela.TextoEstado);
        Assert.True(tela.PodeFechar());
        Assert.Equal(0, _dialogos.Perguntas);

        Assert.True(SpinWait.SpinUntil(() =>
        {
            Thread.Sleep(10);
            componente.Contar();
            _tela.Executar();
            return tela.Estado == EstadoCamera.EmUso;
        }, 6000));
        Assert.Equal("Câmera em uso", tela.TextoEstado);

        _dialogos.Resposta = false;
        Assert.False(tela.PodeFechar());
        await tela.AlternarCameraCommand.ExecuteAsync(null);
        Assert.True(_camera.Ligada);

        _dialogos.Resposta = true;
        Assert.True(tela.PodeFechar());
        await tela.AlternarCameraCommand.ExecuteAsync(null);
        Assert.False(_camera.Ligada);
        Assert.Equal("Câmera desligada", tela.TextoEstado);
    }

    [Fact]
    public async Task Falha_ao_ligar_vira_aviso()
    {
        _instalador.Instalar();
        PrincipalViewModel tela = Abrir();
        _camera.Falha = "O Windows não deixou.";

        await tela.AlternarCameraCommand.ExecuteAsync(null);

        Assert.Equal(EstadoCamera.Desligada, tela.Estado);
        Assert.Equal("O Windows não deixou.", tela.Aviso);

        _camera.Falha = null;
        await tela.AlternarCameraCommand.ExecuteAsync(null);
        Assert.Null(tela.Aviso);
        Assert.True(tela.Ligada);
    }

    [Fact]
    public void Imagem_escolhida_e_cor_ficam_guardadas()
    {
        _dialogos.Imagem = _pasta.Em("inexistente.png");
        PrincipalViewModel tela = Abrir();
        Assert.False(tela.TemImagem);

        tela.ModoImagem = true;
        tela.EscolherImagemCommand.Execute(null);
        tela.CorEscolhida = tela.Cores.Single(cor => cor.Nome == "Branco");

        Assert.Equal(new ConfiguracaoProteu(_dialogos.Imagem, "#FFFFFF"), _configuracoes.Ler());
        PrincipalViewModel outraVez = Abrir();
        Assert.Equal("inexistente.png", outraVez.NomeImagem);
        Assert.Equal("Branco", outraVez.CorEscolhida!.Nome);
        Assert.Contains("não está mais no lugar", outraVez.AvisoImagem);

        outraVez.UsarDesenhoPadraoCommand.Execute(null);
        Assert.Equal("Desenho padrão", outraVez.NomeImagem);
        Assert.Null(outraVez.AvisoImagem);
        Assert.Null(_configuracoes.Ler().Imagem);
    }

    [Fact]
    public async Task Microfone_so_fica_aberto_com_o_avatar_a_vista_e_a_boca_livre()
    {
        _instalador.Instalar();
        PrincipalViewModel tela = Abrir();
        Assert.True(tela.ModoAvatar);
        Ate(() => _audio.Aberto == "mesa");

        tela.MostrarPrevia(false);
        Ate(() => _audio.Aberto is null);

        // Minimizado, mas com a câmera ligada, continua.
        await tela.AlternarCameraCommand.ExecuteAsync(null);
        Ate(() => _audio.Aberto is not null);

        tela.AlternarBocaCommand.Execute(null);
        Assert.Equal("Voltar a mexer", tela.TextoBoca);
        Ate(() => _audio.Aberto is null);
        tela.AlternarBocaCommand.Execute(null);
        Assert.Equal("Parar a boca", tela.TextoBoca);
        Ate(() => _audio.Aberto is not null);

        // Troca de modo sem desligar a câmera.
        tela.ModoImagem = true;
        Ate(() => _audio.Aberto is null);
        Assert.True(_camera.Ligada);
        Assert.True(tela.Ligada);
        _tela.Fazer(() => tela.ModoAvatar = true);
        Ate(() => _audio.Aberto is not null);

        await tela.EncerrarAsync();
        Ate(() => _audio.Aberto is null);
    }

    [Fact]
    public void Trocar_de_modo_troca_o_que_a_camera_mostra()
    {
        _configuracoes.Gravar(new ConfiguracaoProteu(CorFundo: "#FFFFFF", Avatar: true));
        using MemoriaQuadros componente = MemoriaQuadros.Criar(_memoria)!;
        uint[] quadro = new uint[FormatoQuadro.Pixels];
        int ultimo = 0;
        PrincipalViewModel tela = Abrir();
        _transmissao.Ligar();
        Ate(() => componente.Copiar(ref ultimo, quadro) && quadro[0] == Branco);

        _tela.Fazer(() => tela.ModoImagem = true);
        Ate(() => componente.Copiar(ref ultimo, quadro) && quadro[0] == QuadroNeutro.Fundo);

        _tela.Fazer(() => tela.ModoAvatar = true);
        Ate(() => componente.Copiar(ref ultimo, quadro) && quadro[0] == Branco);
    }

    [Fact]
    public void Trocar_o_avatar_com_a_camera_ligada_mantem_o_anterior_ate_o_novo_ficar_pronto()
    {
        _configuracoes.Gravar(new ConfiguracaoProteu(CorFundo: "#FFFFFF", Avatar: true));
        using MemoriaQuadros componente = MemoriaQuadros.Criar(_memoria)!;
        uint[] quadro = new uint[FormatoQuadro.Pixels];
        int ultimo = 0;
        PrincipalViewModel tela = Abrir();
        Assert.Equal(["azul", ColecaoAvatares.Padrao, "verde"], tela.Avatares.Disponiveis.Select(avatar => avatar.Nome));
        Assert.Equal(ColecaoAvatares.Padrao, tela.Avatares.Escolhido.Nome);
        Ate(() => tela.Avatares.Disponiveis.All(avatar => avatar.Miniatura is not null));
        _transmissao.Ligar();
        Ate(() => componente.Copiar(ref ultimo, quadro) && quadro[AvataresTeste.PontoCorpo] == Vermelho);
        _audio.Nivel = 0.1f;
        _podePreparar.Reset();

        _tela.Fazer(() => tela.Avatares.Escolhido = tela.Avatares.Disponiveis[0]);
        Assert.Equal("azul", _configuracoes.Ler().AvatarEscolhido);
        int quadros = 0;
        Ate(() => Conferir() == Vermelho && quadros > 5);

        _podePreparar.Set();
        Ate(() => Conferir() == Azul);

        // Sem marca na lista da tela, continua o mesmo.
        _tela.Fazer(() => tela.Avatares.Escolhido = null!);
        Assert.Equal("azul", tela.Avatares.Escolhido.Nome);
        Assert.Equal("azul", Abrir().Avatares.Escolhido.Nome);

        // Nenhum quadro sem avatar nem com o fundo trocado.
        uint Conferir()
        {
            if (componente.Copiar(ref ultimo, quadro))
            {
                quadros++;
                Assert.Contains(quadro[AvataresTeste.PontoCorpo], new[] { Vermelho, Azul });
                Assert.Equal(Branco, quadro[0]);
            }

            return quadro[AvataresTeste.PontoCorpo];
        }
    }

    [Fact]
    public void Em_trocas_rapidas_de_avatar_vale_a_ultima()
    {
        ConcurrentQueue<uint> vistos = [];
        PrincipalViewModel tela = Abrir();
        _transmissao.QuadroDesenhado += quadro => vistos.Enqueue(quadro[AvataresTeste.PontoCorpo]);
        Ate(() => vistos.Contains(Vermelho));
        _podePreparar.Reset();

        _tela.Fazer(() => tela.Avatares.Escolhido = tela.Avatares.Disponiveis[0]);
        Ate(() => _preparados.Count == 2);
        _tela.Fazer(() =>
        {
            tela.Avatares.Escolhido = tela.Avatares.Disponiveis[1];
            tela.Avatares.Escolhido = tela.Avatares.Disponiveis[0];
            tela.Avatares.Escolhido = tela.Avatares.Disponiveis[1];
            tela.Avatares.Escolhido = tela.Avatares.Disponiveis[2];
        });
        _podePreparar.Set();
        Ate(() => vistos.Contains(Verde));

        // As do meio nem são preparadas, e a que estava em andamento não aparece.
        Assert.Equal([ColecaoAvatares.Padrao, "azul", "verde"], _preparados);
        Assert.DoesNotContain(Azul, vistos);
        Assert.Equal("verde", _configuracoes.Ler().AvatarEscolhido);
    }

    [Fact]
    public void Voltar_a_imagem_parada_desiste_do_avatar_em_preparo()
    {
        ConcurrentQueue<uint> vistos = [];
        _transmissao.QuadroDesenhado += quadro => vistos.Enqueue(quadro[AvataresTeste.PontoCorpo]);
        _podePreparar.Reset();
        PrincipalViewModel tela = Abrir();
        Ate(() => _preparados.Count == 1);

        _tela.Fazer(() => tela.ModoImagem = true);
        _podePreparar.Set();
        Ate(() => !vistos.IsEmpty);
        DateTime fim = DateTime.UtcNow.AddMilliseconds(300);
        Ate(() => DateTime.UtcNow > fim);
        Assert.DoesNotContain(Vermelho, vistos);

        _tela.Fazer(() => tela.ModoAvatar = true);
        Ate(() => vistos.Contains(Vermelho));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("nunca existiu")]
    [InlineData("AZUL")]
    public void Avatar_desconhecido_volta_ao_padrao_sem_aviso(string? nome)
    {
        _configuracoes.Gravar(new ConfiguracaoProteu(Avatar: true, AvatarEscolhido: nome));

        PrincipalViewModel tela = Abrir();

        Assert.Equal(ColecaoAvatares.Padrao, tela.Avatares.Escolhido.Nome);
        Assert.Null(tela.Aviso);
        Ate(() => _preparados.Contains(ColecaoAvatares.Padrao));
    }

    [Fact]
    public void Avatar_que_nao_esta_mais_la_continua_guardado_ate_o_usuario_escolher_outro()
    {
        _configuracoes.Gravar(new ConfiguracaoProteu(Avatar: true, AvatarEscolhido: "ana"));
        PrincipalViewModel tela = Abrir();
        Assert.Equal(ColecaoAvatares.Padrao, tela.Avatares.Escolhido.Nome);

        // Gravar outra coisa não leva a escolha embora, nem com um arquivo estragado no lugar.
        _tela.Fazer(() => tela.Sensibilidade = 70);
        Assert.Equal("ana", _configuracoes.Ler().AvatarEscolhido);
        Directory.CreateDirectory(_pasta.Em("dados", "Avatares"));
        File.WriteAllText(_pasta.Em("dados", "Avatares", "ana.proteu"), "estragado");
        PrincipalViewModel estragado = Abrir();
        Ate(() => estragado.Avatares.Aviso is not null && estragado.Avatares.Disponiveis.Count == 3);
        _tela.Fazer(() => estragado.Sensibilidade = 60);
        Assert.Equal("ana", _configuracoes.Ler().AvatarEscolhido);

        // De volta à pasta, volta a valer.
        File.WriteAllBytes(_pasta.Em("dados", "Avatares", "ana.proteu"),
            AvataresTeste.Empacotar("ana", AvataresTeste.Desenhar(Colors.Blue, [1, 1, 1, 1])));
        PrincipalViewModel devolta = Abrir();
        Assert.Equal("ana", devolta.Avatares.Escolhido.Nome);

        _tela.Fazer(() => devolta.Avatares.RemoverCommand.Execute(null));
        Assert.Equal(ColecaoAvatares.Padrao, _configuracoes.Ler().AvatarEscolhido);
    }

    [Fact]
    public void Renomear_o_avatar_guarda_o_nome_novo_sem_preparar_de_novo()
    {
        _avatares.Guardar(PacoteAvatar.Ler(AvataresTeste.Empacotar("ana", AvataresTeste.Desenhar(Colors.Blue, [1, 1, 1, 1]))), "ana");
        _configuracoes.Gravar(new ConfiguracaoProteu(Avatar: true, AvatarEscolhido: "ana"));
        ConcurrentQueue<uint> vistos = [];
        _transmissao.QuadroDesenhado += quadro => vistos.Enqueue(quadro[AvataresTeste.PontoCorpo]);
        PrincipalViewModel tela = Abrir();
        Ate(() => vistos.Contains(Azul) && tela.Avatares.Disponiveis.All(avatar => avatar.Miniatura is not null));
        vistos.Clear();
        int desenhos = 0;
        tela.Avatares.Preparado += _ => desenhos++;
        _dialogos.Digitados.Enqueue("Zeca");

        _tela.Fazer(() => tela.Avatares.RenomearCommand.Execute(null));

        Assert.Equal("Zeca", _configuracoes.Ler().AvatarEscolhido);
        Ate(() => vistos.Count > 5);
        Assert.All(vistos, cor => Assert.Equal(Azul, cor));
        Assert.Equal(0, desenhos);
        Assert.Equal("Zeca", Abrir().Avatares.Escolhido.Nome);
    }

    [Fact]
    public void Trocar_o_fundo_com_a_camera_ligada_so_muda_a_imagem()
    {
        string vermelho = _fundos.Adicionar(_pasta.Gravar(ImagensTeste.Lisa(32, 18, Colors.Red)));
        string azul = _fundos.Adicionar(_pasta.Gravar(ImagensTeste.Lisa(32, 18, Colors.Blue)));
        _configuracoes.Gravar(new ConfiguracaoProteu(CorFundo: "#FFFFFF", Avatar: true, ImagemFundo: vermelho));
        using MemoriaQuadros componente = MemoriaQuadros.Criar(_memoria)!;
        uint[] quadro = new uint[FormatoQuadro.Pixels];
        int ultimo = 0;
        PrincipalViewModel tela = Abrir();
        _transmissao.Ligar();
        Ate(() => componente.Copiar(ref ultimo, quadro) && quadro[0] == Vermelho);
        Assert.Null(tela.CorEscolhida);

        // De uma para a outra, nenhum quadro com a cor nem com mistura das duas.
        FundoGuardado novo = tela.Fundos.Guardados.Single(fundo => fundo.Nome == azul);
        _tela.Fazer(() => tela.Fundos.Escolhido = novo);
        Ate(() =>
        {
            if (componente.Copiar(ref ultimo, quadro))
            {
                Assert.Contains(quadro[0], new[] { Vermelho, Azul });
                Assert.Equal(quadro[0], quadro[FormatoQuadro.Largura - 1]);
            }

            return quadro[0] == Azul;
        });
        Assert.Equal(azul, _configuracoes.Ler().ImagemFundo);

        // A imagem parada usa a mesma cor, mas não mexe no fundo do avatar.
        _tela.Fazer(() => tela.ModoImagem = true);
        Assert.Equal("Branco", tela.CorEscolhida!.Nome);
        _tela.Fazer(() => tela.CorEscolhida = tela.Cores.Single(cor => cor.Nome == "Preto"));
        Assert.Equal(azul, _configuracoes.Ler().ImagemFundo);
        Ate(() => componente.Copiar(ref ultimo, quadro) && quadro[0] == QuadroNeutro.Fundo);
        _tela.Fazer(() => tela.ModoAvatar = true);
        Ate(() => componente.Copiar(ref ultimo, quadro) && quadro[0] == Azul);

        // Um clique na cor, mesmo na que já estava guardada, tira a imagem.
        _tela.Fazer(() => tela.CorEscolhida = tela.Cores.Single(cor => cor.Nome == "Preto"));
        Ate(() => componente.Copiar(ref ultimo, quadro) && quadro[0] == 0xFF000000);
        Assert.Null(_configuracoes.Ler().ImagemFundo);
        Assert.Equal("Preto", tela.CorEscolhida!.Nome);
    }

    [Fact]
    public void Fundo_e_desfoque_ficam_guardados_e_a_copia_que_some_avisa_uma_vez()
    {
        string nome = _fundos.Adicionar(_pasta.Gravar(ImagensTeste.Lisa(32, 18, Colors.Red)));
        PrincipalViewModel tela = Abrir();
        _tela.Fazer(() =>
        {
            tela.Fundos.Escolhido = tela.Fundos.Guardados.Single();
            tela.Fundos.Desfoque = 40;
        });

        PrincipalViewModel outraVez = Abrir();
        Assert.Equal((nome, 40), (outraVez.Fundos.Escolhido!.Nome, outraVez.Fundos.Desfoque));

        Ate(() => outraVez.Fundos.Guardados[0].Miniatura is not null);
        File.Delete(_pasta.Em("dados", "fundos", nome));
        Assert.Contains("voltou para a cor", Abrir().Fundos.Aviso);
        Assert.Null(_configuracoes.Ler().ImagemFundo);
        PrincipalViewModel depois = Abrir();
        Assert.Null(depois.Fundos.Aviso);
        Assert.Equal("Escuro", depois.CorEscolhida!.Nome);
    }

    [Fact]
    public void Microfone_que_some_vira_aviso_e_continua_escolhido()
    {
        PrincipalViewModel tela = Abrir();
        Ate(() => tela.Microfones.Count == 3);
        Assert.Equal("Padrão do Windows", tela.MicrofoneEscolhido!.Nome);

        _tela.Fazer(() => tela.MicrofoneEscolhido = tela.Microfones.Single(microfone => microfone.Id == "fone"));
        Ate(() => _audio.Aberto == "fone");
        Assert.Equal("fone", _configuracoes.Ler().Microfone);

        _audio.Desconectar("fone");
        Ate(() => tela.AvisoMicrofone is not null && tela.MicrofoneEscolhido!.Nome.Contains("desconectado"));
        Assert.Contains("desconectado", tela.AvisoMicrofone);
        Assert.Equal("fone", _configuracoes.Ler().Microfone);

        _audio.Conectar("fone");
        Ate(() => tela.AvisoMicrofone is null && _audio.Aberto == "fone");
    }

    [Fact]
    public void Acesso_negado_diz_onde_liberar()
    {
        _audio.Falha = EstadoMicrofone.AcessoNegado;
        PrincipalViewModel tela = Abrir();

        Ate(() => tela.AvisoMicrofone is not null);
        Assert.Contains("Privacidade e segurança > Microfone", tela.AvisoMicrofone);

        // Fora do avatar, o aviso não interessa.
        tela.ModoImagem = true;
        Ate(() => tela.AvisoMicrofone is null);
    }

    [Fact]
    public void Volume_e_sensibilidade_na_tela()
    {
        _audio.Nivel = 0.1f;
        PrincipalViewModel tela = Abrir();
        Ate(() =>
        {
            tela.AtualizarVolume();
            return tela.Volume > 0.8;
        });

        tela.Sensibilidade = 0;
        Ate(() =>
        {
            tela.AtualizarVolume();
            return tela.Volume < 0.5;
        });
        Assert.Equal(0, _configuracoes.Ler().Sensibilidade);
    }

    [Fact]
    public void Movimento_vale_na_hora_e_fica_guardado()
    {
        int quadros = 0;
        PrincipalViewModel tela = Abrir();
        Assert.Equal(50, tela.Movimento);
        _transmissao.QuadroDesenhado += _ => Interlocked.Increment(ref quadros);

        // Calado, com a cabeça se mexendo, quase todo quadro é novo; parada, só a respiração.
        Assert.InRange(Contar(), 12, 60);
        _tela.Fazer(() => tela.Movimento = 0);
        Contar();
        Contar();
        Assert.InRange(Contar(), 0, 11);

        Assert.Equal(0, _configuracoes.Ler().Movimento);
        Assert.Equal(0, Abrir().Movimento);

        int Contar()
        {
            Volatile.Write(ref quadros, 0);
            DateTime fim = DateTime.UtcNow.AddSeconds(1);
            Ate(() => DateTime.UtcNow > fim);
            return Volatile.Read(ref quadros);
        }
    }

    private PrincipalViewModel Abrir()
    {
        PrincipalViewModel? tela = null;
        _tela.Fazer(() => tela = new PrincipalViewModel(_configuracoes, _avatares, _fundos, _camera, _transmissao, _audio, _escuta,
            _instalador, Elevar, _dialogos));
        return tela!;
    }

    private void Ate(Func<bool> condicao) => _tela.Ate(condicao);

    private Task<(ResultadoElevacao Resultado, int Codigo)> Elevar(string passo)
    {
        _passos.Add(passo);

        if (_elevacao.Resultado == ResultadoElevacao.Feito)
        {
            Assert.Equal(0, PassoElevado.Executar([passo], _instalador, administrador: true));
        }

        return Task.FromResult(_elevacao);
    }

    private sealed class CameraFalsa : ICameraVirtual
    {
        public bool Ligada { get; private set; }

        public string? Falha { get; set; }

        public Task LigarAsync()
        {
            Ligada = Falha is null ? true : throw new CameraException(Falha);
            return Task.CompletedTask;
        }

        public Task DesligarAsync()
        {
            Ligada = false;
            return Task.CompletedTask;
        }
    }
}
