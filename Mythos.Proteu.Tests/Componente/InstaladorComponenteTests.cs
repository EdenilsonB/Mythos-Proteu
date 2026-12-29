using System.IO;
using Mythos.Proteu.App.Services.Componente;
using Mythos.Proteu.Tests.Apoio;

namespace Mythos.Proteu.Tests.Componente;

/// <summary>
/// Instalação e remoção em pasta temporária, com o registro falso.
/// </summary>
public sealed class InstaladorComponenteTests : IDisposable
{
    private readonly PastaTeste _pasta = new();
    private readonly RegistroFalso _registro = new();
    private readonly string _raiz;
    private readonly InstaladorComponente _instalador;

    public InstaladorComponenteTests()
    {
        _raiz = _pasta.Em("Mythos Proteu", "Camera");
        _instalador = new InstaladorComponente(_registro, _raiz);
    }

    public void Dispose() => _pasta.Dispose();

    [Fact]
    public void A_pasta_e_a_da_versao_do_componente()
    {
        Assert.Equal(Path.Combine(_raiz, "1.0.0"), _instalador.PastaAtual);
        Assert.EndsWith(@"\Mythos Proteu\Camera", InstaladorComponente.RaizPadrao);
    }

    [Fact]
    public void Instala_os_arquivos_de_dentro_do_programa()
    {
        Assert.Equal(SituacaoComponente.NaoInstalado, _instalador.Conferir());

        _instalador.Instalar();

        Assert.Equal(SituacaoComponente.Instalado, _instalador.Conferir());
        Assert.Equal(Path.Combine(_instalador.PastaAtual, "Mythos.Proteu.Camera.comhost.dll"), _registro.Arquivo);
        Assert.Equal(ArquivosComponente.Nomes.Order(), Directory.GetFiles(_instalador.PastaAtual).Select(Path.GetFileName).Order());
        Assert.All(ArquivosComponente.Nomes, nome =>
            Assert.Equal(ArquivosComponente.Ler(nome), File.ReadAllBytes(Path.Combine(_instalador.PastaAtual, nome))));
    }

    [Fact]
    public void Arquivo_trocado_ou_faltando_e_percebido_e_refeito()
    {
        _instalador.Instalar();
        string dll = Path.Combine(_instalador.PastaAtual, "Mythos.Proteu.Camera.dll");

        File.WriteAllText(dll, "outro");
        Assert.Equal(SituacaoComponente.Diferente, _instalador.Conferir());
        _instalador.Instalar();
        Assert.Equal(SituacaoComponente.Instalado, _instalador.Conferir());

        File.Delete(dll);
        Assert.Equal(SituacaoComponente.Diferente, _instalador.Conferir());
    }

    [Fact]
    public void Atualiza_com_a_versao_antiga_em_uso()
    {
        string antigo = CriarVersao("0.9.0");
        _registro.Arquivo = antigo;
        Assert.Equal(SituacaoComponente.Diferente, _instalador.Conferir());

        using (File.OpenRead(antigo))
        {
            _instalador.Instalar();
            Assert.Equal(SituacaoComponente.Instalado, _instalador.Conferir());
            Assert.True(File.Exists(antigo));
        }

        // Livre, sai na próxima.
        _instalador.Instalar();
        Assert.False(Directory.Exists(Path.GetDirectoryName(antigo)));
    }

    [Fact]
    public void Remove_todas_as_versoes_e_nada_mais()
    {
        _instalador.Instalar();
        CriarVersao("0.9.0");
        string alheio = Path.Combine(_instalador.PastaAtual, "anotacao.txt");
        string outra = Path.Combine(Directory.CreateDirectory(Path.Combine(_raiz, "outra")).FullName, "Mythos.Proteu.Camera.dll");
        File.WriteAllText(alheio, "do usuário");
        File.WriteAllText(outra, "não é de versão");

        Assert.True(_instalador.Remover());

        Assert.Null(_registro.Arquivo);
        Assert.False(_instalador.TemRestos);
        Assert.Equal([alheio, outra], Directory.GetFiles(_raiz, "*", SearchOption.AllDirectories).Order());
    }

    [Fact]
    public void Remover_tudo_apaga_tambem_as_pastas()
    {
        _instalador.Instalar();

        Assert.True(_instalador.Remover());

        Assert.False(Directory.Exists(_pasta.Em("Mythos Proteu")));
        Assert.True(_instalador.Remover());
    }

    [Fact]
    public void Remover_em_uso_tira_do_registro_e_termina_depois()
    {
        _instalador.Instalar();

        using (File.OpenRead(_registro.Arquivo!))
        {
            Assert.False(_instalador.Remover());
            Assert.Equal(SituacaoComponente.NaoInstalado, _instalador.Conferir());
            Assert.True(_instalador.TemRestos);
        }

        Assert.True(_instalador.Remover());
        Assert.False(_instalador.TemRestos);
    }

    [Fact]
    public void Passo_elevado_so_aceita_os_dois_argumentos_fixos()
    {
        foreach (string[] argumentos in new string[][]
        {
            [], ["--dados", "x"], [PassoElevado.Instalar, @"C:\outra"], [PassoElevado.Instalar, PassoElevado.Remover],
            ["--INSTALAR-COMPONENTE"], [PassoElevado.Remover + " x"]
        })
        {
            Assert.Null(PassoElevado.Executar(argumentos, _instalador, administrador: true));
        }

        Assert.Null(_registro.Arquivo);
        Assert.Equal(0, PassoElevado.Executar([PassoElevado.Instalar], _instalador, administrador: true));
        Assert.NotNull(_registro.Arquivo);
        Assert.Equal(0, PassoElevado.Executar([PassoElevado.Remover], _instalador, administrador: true));
        Assert.Null(_registro.Arquivo);
    }

    [Fact]
    public void Sem_administrador_o_passo_nao_faz_nada()
    {
        Assert.True(PassoElevado.Executar([PassoElevado.Instalar], _instalador, administrador: false) < 0);
        Assert.Null(_registro.Arquivo);
        Assert.False(Directory.Exists(_raiz));
    }

    private string CriarVersao(string versao)
    {
        string pasta = Directory.CreateDirectory(Path.Combine(_raiz, versao)).FullName;

        foreach (string nome in ArquivosComponente.Nomes)
        {
            File.WriteAllText(Path.Combine(pasta, nome), versao);
        }

        return Path.Combine(pasta, ArquivosComponente.Principal);
    }
}
