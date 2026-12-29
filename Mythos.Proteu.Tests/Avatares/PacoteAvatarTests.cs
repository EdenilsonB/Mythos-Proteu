using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using System.Windows.Media;
using Mythos.Proteu.App.Services.Avatares;
using Mythos.Proteu.Tests.Apoio;

namespace Mythos.Proteu.Tests.Avatares;

/// <summary>
/// O arquivo pode vir de qualquer pessoa: cada recusa, com a mensagem.
/// </summary>
[Collection(nameof(Pesados))]
public class PacoteAvatarTests
{
    private readonly Dictionary<string, byte[]> _arquivos = AvataresTeste.Desenhar(Colors.Red, [2, 1, 1, 1]);

    [Fact]
    public void Arquivo_certo_e_lido_por_inteiro()
    {
        PacoteAvatar pacote = Ler();
        pacote.Experimentar();

        Assert.Equal("ana", pacote.Nome);
        Assert.All(_arquivos, arquivo => Assert.Equal(arquivo.Value, Conteudo(pacote, arquivo.Key)));
    }

    [Fact]
    public void O_que_nao_e_esperado_no_zip_e_ignorado()
    {
        _arquivos["../fora.png"] = [1];
        _arquivos["C:\\fora.exe"] = [1];
        _arquivos["pasta/Base.png"] = [1];

        PacoteAvatar pacote = Ler();

        Assert.Throws<KeyNotFoundException>(() => pacote.Abrir("../fora.png"));
        Assert.Throws<KeyNotFoundException>(() => pacote.Abrir("pasta/Base.png"));
    }

    [Theory]
    [InlineData("texto qualquer")]
    [InlineData("")]
    [InlineData("PK\u0003\u0004 cortado")]
    public void O_que_nao_e_zip_e_recusado(string conteudo)
    {
        Recusar("não é um avatar", Encoding.Latin1.GetBytes(conteudo));
    }

    [Fact]
    public void Zip_cortado_ou_com_bytes_trocados_e_recusado_ou_lido_sem_outro_erro()
    {
        byte[] certo = AvataresTeste.Empacotar("ana", _arquivos);
        Recusar("não é um avatar", certo[..(certo.Length / 2)]);
        Random acaso = new(11);

        for (int vez = 0; vez < 200; vez++)
        {
            byte[] trocado = [.. certo];

            for (int i = 0; i < 6; i++)
            {
                trocado[acaso.Next(trocado.Length)] = (byte)acaso.Next(256);
            }

            try
            {
                PacoteAvatar.Ler(trocado);
            }
            catch (AvatarInvalidoException)
            {
            }
        }
    }

    [Theory]
    [InlineData("""{ "formato": 2, "nome": "ana" }""", "versão mais nova")]
    [InlineData("""{ "formato": 9, "nome": { "outro": "jeito" } }""", "versão mais nova")]
    [InlineData("""{ "formato": 0, "nome": "ana" }""", "não é um avatar")]
    [InlineData("""{ "nome": "ana" }""", "não é um avatar")]
    [InlineData("""{ "formato": 1 }""", "não é um avatar")]
    [InlineData("""{ "formato": 1, "nome": 5 }""", "não é um avatar")]
    [InlineData("null", "não é um avatar")]
    [InlineData("{", "não é um avatar")]
    public void Cabecalho_errado_e_recusado(string cabecalho, string mensagem)
    {
        Recusar(mensagem, AvataresTeste.Zipar([("avatar.json", Encoding.UTF8.GetBytes(cabecalho)), .. Entradas()]));
    }

    [Theory]
    [InlineData("camadas.json")]
    [InlineData("Base.png")]
    [InlineData("Boca.E.1.png")]
    public void Arquivo_que_falta_no_zip_e_recusado(string nome)
    {
        _arquivos.Remove(nome);
        Recusar(nome);
    }

    [Fact]
    public void Sem_avatar_json_ou_com_nome_repetido_e_recusado()
    {
        Recusar("avatar.json", AvataresTeste.Zipar(Entradas()));
        Recusar("não é um avatar", AvataresTeste.Zipar([AvataresTeste.Cabecalho("ana"), .. Entradas(), ("Base.png", _arquivos["Base.png"])]));
    }

    [Fact]
    public void Tamanhos_acima_do_limite_sao_recusados()
    {
        // Zeros: poucos bytes no arquivo e muitos ao abrir.
        _arquivos["Base.png"] = new byte[PacoteAvatar.BytesPng + 1];
        Assert.True(AvataresTeste.Zipar(Entradas(), CompressionLevel.Optimal).Length < 1 << 20);
        Recusar("grande demais", AvataresTeste.Zipar([AvataresTeste.Cabecalho("ana"), .. Entradas()], CompressionLevel.Optimal));

        Recusar("grande demais", AvataresTeste.Zipar([("avatar.json", new byte[PacoteAvatar.BytesJson + 1])], CompressionLevel.Optimal));
    }

    [Fact]
    public void Tamanho_falso_no_indice_do_zip_nao_engana()
    {
        _arquivos["Base.png"] = new byte[PacoteAvatar.BytesPng + 1];
        byte[] zip = AvataresTeste.Zipar([AvataresTeste.Cabecalho("ana"), .. Entradas()], CompressionLevel.Optimal);
        byte[] grande = BitConverter.GetBytes(PacoteAvatar.BytesPng + 1), pequeno = BitConverter.GetBytes(100);
        int trocas = 0;

        for (int i; (i = zip.AsSpan().IndexOf(grande)) >= 0; trocas++)
        {
            pequeno.CopyTo(zip, i);
        }

        Assert.True(trocas > 0);
        Assert.Throws<AvatarInvalidoException>(() => PacoteAvatar.Ler(zip));
    }

    [Fact]
    public void Soma_do_que_se_abre_tambem_tem_limite()
    {
        // Cada um abaixo do limite, com o começo certo de um PNG.
        foreach (string nome in _arquivos.Keys.Where(nome => nome.EndsWith(".png")).ToArray())
        {
            _arquivos[nome] = [.. _arquivos[nome], .. new byte[PacoteAvatar.BytesPng - 100_000]];
        }

        Recusar("grande demais", AvataresTeste.Zipar([AvataresTeste.Cabecalho("ana"), .. Entradas()], CompressionLevel.Fastest));
    }

    [Fact]
    public void Arquivo_grande_demais_ou_que_nao_abre_e_recusado()
    {
        using PastaTeste pasta = new();
        string arquivo = pasta.Em("grande.proteu");

        using (FileStream saida = File.Create(arquivo))
        {
            saida.SetLength(PacoteAvatar.BytesMaximo + 1L);
        }

        Assert.Contains("grande demais", Assert.Throws<AvatarInvalidoException>(() => PacoteAvatar.Ler(arquivo)).Message);
        Assert.Contains("não está mais no lugar", Assert.Throws<AvatarInvalidoException>(() => PacoteAvatar.Ler(pasta.Em("nada.proteu"))).Message);
        Assert.Contains("Não foi possível ler", Assert.Throws<AvatarInvalidoException>(() => PacoteAvatar.Ler(pasta.Caminho)).Message);
    }

    [Theory]
    [InlineData("tamanho", "739", "pixels de lado")]
    [InlineData("tamanho", "2049", "pixels de lado")]
    [InlineData("tamanho", "-1", "pixels de lado")]
    [InlineData("tamanho", "1e99", "não é um avatar")]
    [InlineData("camadas", "null", "não é um avatar")]
    [InlineData("camadas.Base", "null", "não cabem")]
    [InlineData("camadas.Base", "[0, 0, 480]", "não cabem")]
    [InlineData("camadas.Base", "[0, 0, 480, 760, 1]", "não cabem")]
    [InlineData("camadas.Base", "[-1, 0, 480, 760]", "não cabem")]
    [InlineData("camadas.Base", "[400, 0, 480, 760]", "não cabem")]
    [InlineData("camadas.Base", "[2147483647, 0, 480, 760]", "não cabem")]
    [InlineData("camadas.Base", "[0, 0, 0, 760]", "não cabem")]
    [InlineData("camadas.Base", "[0, 0, 479, 760]", "não é um PNG do tamanho")]
    [InlineData("camadas.Outra", "[0, 0, 1, 1]", "não conhece")]
    [InlineData("camadas.Boca·A·4", "[0, 0, 1, 1]", "não conhece")]
    [InlineData("movimento", "null", "movimento")]
    [InlineData("movimento.queixo", "1e999", "movimento")]
    [InlineData("movimento.queixo", "700", "movimento")]
    [InlineData("movimento.queixo", "-5", "movimento")]
    [InlineData("movimento.gola", "801", "movimento")]
    [InlineData("movimento.eixo", "[1]", "movimento")]
    [InlineData("movimento.eixo", "null", "movimento")]
    [InlineData("movimento.rosto", "[400, 900]", "movimento")]
    [InlineData("movimento.cabelo", "[200, 200]", "movimento")]
    [InlineData("movimento.nuca", "[500, 400]", "movimento")]
    public void Camadas_json_errado_e_recusado(string onde, string valor, string mensagem)
    {
        Mudar(json =>
        {
            string[] partes = onde.Split('.');
            JsonObject pai = partes.Length == 1 ? json : json[partes[0]]!.AsObject();

            // O JsonNode não aceita 1e999: entra como texto.
            pai[partes[^1].Replace('·', '.')] = "@@";
        }, texto => texto.Replace("\"@@\"", valor));

        Recusar(mensagem);
    }

    [Theory]
    [InlineData("Base")]
    [InlineData("Boca.Fechada")]
    [InlineData("Boca.U.1")]
    [InlineData("Olhos.Quase")]
    [InlineData("Sobrancelhas")]
    public void Camada_exigida_que_falta_e_recusada(string camada)
    {
        Mudar(json => json["camadas"]!.AsObject().Remove(camada));
        Recusar("Falta a camada " + camada);
    }

    [Fact]
    public void Abertura_fora_da_sequencia_e_recusada()
    {
        Mudar(json => json["camadas"]!.AsObject().Remove("Boca.A.1"));
        Recusar("Falta a camada Boca.A.1");
    }

    [Fact]
    public void Aberturas_demais_e_area_demais_sao_recusadas()
    {
        Dictionary<string, byte[]> muitas = AvataresTeste.Desenhar(Colors.Red, [PacoteAvatar.PassosMaximo + 1, 1, 1, 1]);
        Recusar("não conhece", AvataresTeste.Empacotar("ana", muitas));

        // Todas do tamanho da imagem inteira.
        Mudar(json =>
        {
            foreach (string camada in json["camadas"]!.AsObject().Select(par => par.Key).ToArray())
            {
                json["camadas"]![camada] = new JsonArray(0, 0, 800, 800);
            }
        });
        Recusar("não cabem");
    }

    [Fact]
    public void Png_que_nao_e_png_ou_esta_estragado_por_dentro_e_recusado()
    {
        byte[] certo = _arquivos["Base.png"];
        _arquivos["Base.png"] = Encoding.UTF8.GetBytes("isto não é uma imagem, mas tem mais de 24 bytes");
        Recusar("não é um PNG");

        // O cabeçalho está certo; o resto, não.
        _arquivos["Base.png"] = [.. certo[..33], .. new byte[200]];
        PacoteAvatar pacote = Ler();
        Assert.Contains("estragado", Assert.Throws<AvatarInvalidoException>(pacote.Experimentar).Message);
    }

    [Theory]
    [InlineData("ana", "ana")]
    [InlineData("  João   da Silva (2) ", "João da Silva (2)")]
    [InlineData("..\\..\\Windows/x", "Windows x")]
    [InlineData("a:b*c?\"<>|\r\n\0d", "a b c d")]
    [InlineData("avatar.exe.", "avatar exe")]
    [InlineData("...", "avatar")]
    [InlineData("", "avatar")]
    [InlineData("CON", "avatar")]
    [InlineData("lpt1", "avatar")]
    public void Nome_fica_limpo(string nome, string limpo)
    {
        Assert.Equal(limpo, PacoteAvatar.LimparNome(nome));
        Assert.Equal(limpo, PacoteAvatar.LimparNome(limpo));
    }

    [Fact]
    public void Nome_comprido_e_cortado()
    {
        // Metade de um caractere; num InlineData, chegaria trocada.
        Assert.Equal("avatar", PacoteAvatar.LimparNome("\ud800x"));

        string limpo = PacoteAvatar.LimparNome(new string('a', 39) + " " + new string('b', 200));

        Assert.Equal(new string('a', 39), limpo);
        Assert.Equal(limpo, PacoteAvatar.LimparNome(limpo));
    }

    private (string, byte[])[] Entradas() => [.. _arquivos.Select(arquivo => (arquivo.Key, arquivo.Value))];

    private PacoteAvatar Ler() => PacoteAvatar.Ler(AvataresTeste.Empacotar("ana", _arquivos));

    private void Mudar(Action<JsonObject> mudar, Func<string, string>? depois = null)
    {
        JsonObject json = JsonNode.Parse(_arquivos["camadas.json"])!.AsObject();
        mudar(json);
        _arquivos["camadas.json"] = Encoding.UTF8.GetBytes((depois ?? (texto => texto))(json.ToJsonString()));
    }

    private void Recusar(string mensagem, byte[]? zip = null)
    {
        AvatarInvalidoException erro = Assert.Throws<AvatarInvalidoException>(
            () => PacoteAvatar.Ler(zip ?? AvataresTeste.Empacotar("ana", _arquivos)));
        Assert.Contains(mensagem, erro.Message);
    }

    private static byte[] Conteudo(PacoteAvatar pacote, string arquivo)
    {
        using MemoryStream dados = new();
        using Stream origem = pacote.Abrir(arquivo);
        origem.CopyTo(dados);
        return dados.ToArray();
    }
}
