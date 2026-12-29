using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Mythos.Proteu.App.Avatar;

namespace Mythos.Proteu.App.Services.Avatares;

/// <summary>
/// Um arquivo .proteu: um zip com o avatar.json, o camadas.json e os PNGs das camadas. Pode vir de qualquer pessoa: nada é extraído
/// para o disco, só os nomes esperados são lidos, e tudo tem limite.
/// </summary>
public sealed partial class PacoteAvatar
{
    public const string Extensao = ".proteu";

    /// <summary>
    /// Aumente quando um programa antigo não puder mais ler o arquivo.
    /// </summary>
    public const int Formato = 1;

    public const int NomeMaximo = 40;
    public const int BytesMaximo = 40 << 20;
    public const int BytesAbertos = 80 << 20;
    public const int BytesPng = 16 << 20;
    public const int BytesJson = 256 << 10;

    /// <summary>
    /// Do lado da imagem inteira. Menor do que a cena, ela teria de ser ampliada.
    /// </summary>
    public const int LadoMinimo = DesenhoAvatar.AlturaNaCena;
    public const int LadoMaximo = 2048;

    /// <summary>
    /// Aberturas de cada formato de boca, fora a fechada.
    /// </summary>
    public const int PassosMaximo = 16;

    // Todas as camadas somadas, em imagens inteiras. Um avatar comum usa umas três.
    private const int AreaMaxima = 10;

    private const string Cabecalho = "avatar.json";
    private const string Estragado = "O arquivo não é um avatar do Proteu ou está estragado.";

    private static readonly string[] Fixas = ["Base", "Boca.Fechada", .. Enum.GetNames<Olhos>().Select(nome => "Olhos." + nome), "Sobrancelhas"];

    private readonly Dictionary<string, byte[]> _arquivos;

    private PacoteAvatar(string nome, Dictionary<string, byte[]> arquivos)
    {
        (Nome, _arquivos) = (nome, arquivos);
    }

    /// <summary>
    /// Já limpo.
    /// </summary>
    public string Nome { get; }

    public Stream Abrir(string arquivo) => new MemoryStream(_arquivos[arquivo], writable: false);

    /// <summary>
    /// Junta os arquivos de um avatar que já está no programa.
    /// </summary>
    public static PacoteAvatar Juntar(string nome, Func<string, Stream> abrir)
    {
        Dictionary<string, byte[]> arquivos = [];
        arquivos[ListaCamadas.Arquivo] = Tudo(ListaCamadas.Arquivo);

        foreach (string camada in JsonSerializer.Deserialize<ListaCamadas>(arquivos[ListaCamadas.Arquivo], JsonSerializerOptions.Web)!.Camadas.Keys)
        {
            arquivos[camada + ".png"] = Tudo(camada + ".png");
        }

        return new PacoteAvatar(nome, arquivos);

        byte[] Tudo(string arquivo)
        {
            using Stream origem = abrir(arquivo);
            using MemoryStream dados = new();
            origem.CopyTo(dados);
            return dados.ToArray();
        }
    }

    /// <exception cref="AvatarInvalidoException">Com o texto para o usuário.</exception>
    public static PacoteAvatar Ler(string arquivo)
    {
        byte[] dados;

        try
        {
            // Sem impedir que o arquivo seja apagado enquanto é lido.
            using FileStream origem = new(arquivo, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            dados = LerAte(origem, BytesMaximo, "O arquivo é grande demais para um avatar.");
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new AvatarInvalidoException("O arquivo do avatar não está mais no lugar.", e);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new AvatarInvalidoException("Não foi possível ler o arquivo do avatar.", e);
        }

        return Ler(dados);
    }

    /// <exception cref="AvatarInvalidoException"/>
    public static PacoteAvatar Ler(byte[] dados)
    {
        try
        {
            using ZipArchive zip = new(new MemoryStream(dados));
            Leitor leitor = new(zip);
            byte[] cabecalho = leitor.Ler(Cabecalho, BytesJson);

            // Só a versão, antes do resto: num arquivo mais novo, o resto pode ser diferente.
            switch (JsonSerializer.Deserialize<Versao>(cabecalho, JsonSerializerOptions.Web)?.Formato)
            {
                case > Formato:
                    throw new AvatarInvalidoException("Este avatar foi feito para uma versão mais nova do Proteu. Atualize o programa para importar.");
                case not Formato:
                    throw new AvatarInvalidoException(Estragado);
            }

            string nome = JsonSerializer.Deserialize<Identificacao>(cabecalho, JsonSerializerOptions.Web)!.Nome ??
                throw new AvatarInvalidoException(Estragado);
            Dictionary<string, byte[]> arquivos = [];
            arquivos[ListaCamadas.Arquivo] = leitor.Ler(ListaCamadas.Arquivo, BytesJson);
            ListaCamadas lista = JsonSerializer.Deserialize<ListaCamadas>(arquivos[ListaCamadas.Arquivo], JsonSerializerOptions.Web)!;
            Conferir(lista);

            foreach ((string camada, int[] lugar) in lista.Camadas)
            {
                byte[] png = leitor.Ler(camada + ".png", BytesPng);

                if (MedirPng(png) != (lugar[2], lugar[3]))
                {
                    throw new AvatarInvalidoException($"A camada {camada} do avatar não é um PNG do tamanho que ele diz.");
                }

                arquivos[camada + ".png"] = png;
            }

            return new PacoteAvatar(LimparNome(nome), arquivos);
        }
        catch (Exception e) when (e is not AvatarInvalidoException)
        {
            // De um arquivo qualquer pode vir qualquer erro, e nenhum pode derrubar o programa.
            throw new AvatarInvalidoException(Estragado, e);
        }
    }

    /// <summary>
    /// Desenha o avatar inteiro uma vez: um PNG pode ter o cabeçalho certo e o resto estragado.
    /// </summary>
    /// <exception cref="AvatarInvalidoException"/>
    public void Experimentar()
    {
        _ = Usar(() => new DesenhoAvatar(Abrir));
        _ = Usar(() => DesenhoAvatar.Miniatura(Abrir));
    }

    /// <exception cref="AvatarInvalidoException">Se alguma camada não puder ser aberta.</exception>
    public static T Usar<T>(Func<T> desenhar)
    {
        try
        {
            return desenhar();
        }
        catch (Exception e) when (e is not AvatarInvalidoException)
        {
            throw new AvatarInvalidoException(Estragado, e);
        }
    }

    /// <param name="nome">Vai no arquivo no lugar do <see cref="Nome"/>.</param>
    public void Gravar(Stream destino, string nome)
    {
        using ZipArchive zip = new(destino, ZipArchiveMode.Create, leaveOpen: true);
        Por(Cabecalho, JsonSerializer.SerializeToUtf8Bytes(new { formato = Formato, nome }));

        foreach ((string arquivo, byte[] dados) in _arquivos)
        {
            Por(arquivo, dados);
        }

        // Os PNGs já vêm comprimidos.
        void Por(string arquivo, byte[] dados)
        {
            using Stream entrada = zip.CreateEntry(arquivo, CompressionLevel.NoCompression).Open();
            entrada.Write(dados);
        }
    }

    /// <summary>
    /// Serve de nome de arquivo: só letras, números, espaço, hífen, sublinhado e parênteses.
    /// </summary>
    /// <param name="reserva">Se não sobrar nada, ou só um nome que o Windows não aceita.</param>
    public static string LimparNome(string nome, string reserva = "avatar")
    {
        try
        {
            nome = nome.Normalize();
        }
        catch (ArgumentException)
        {
            // Metade de um caractere não forma texto.
            return reserva;
        }

        string limpo = Encurtar(Espacos().Replace(Proibidos().Replace(nome, " "), " ").Trim(), NomeMaximo);
        return limpo.Length == 0 || Reservados().IsMatch(limpo) ? reserva : limpo;
    }

    /// <returns>Por que um nome digitado não serve; null se servir como está.</returns>
    public static string? RecusarNome(string nome)
    {
        return string.IsNullOrWhiteSpace(nome) ? "Digite um nome."
            : nome.Length > NomeMaximo ? $"Use um nome de até {NomeMaximo} caracteres."
            : Reservados().IsMatch(nome) ? "O Windows não aceita esse nome. Escolha outro."
            : nome != LimparNome(nome) ? "Use só letras, números, espaços simples, hífen, sublinhado e parênteses."
            : null;
    }

    /// <summary>
    /// Sem partir uma letra ao meio.
    /// </summary>
    public static string Encurtar(string nome, int maximo)
    {
        StringBuilder saida = new();

        foreach (Rune letra in nome.EnumerateRunes().TakeWhile(letra => saida.Length + letra.Utf16SequenceLength <= maximo))
        {
            saida.Append(letra);
        }

        return saida.ToString().TrimEnd();
    }

    private static void Conferir(ListaCamadas lista)
    {
        int lado = lista.Tamanho;

        if (lado is < LadoMinimo or > LadoMaximo)
        {
            throw new AvatarInvalidoException($"A imagem do avatar precisa ter de {LadoMinimo} a {LadoMaximo} pixels de lado.");
        }

        List<string> esperadas = [.. Fixas];

        foreach (string formato in Enum.GetNames<FormatoBoca>())
        {
            // A primeira abertura é exigida; as outras vêm em sequência.
            int passos = Enumerable.Range(1, PassosMaximo).TakeWhile(passo => lista.Camadas.ContainsKey($"Boca.{formato}.{passo}")).Count();
            esperadas.AddRange(Enumerable.Range(1, Math.Max(1, passos)).Select(passo => $"Boca.{formato}.{passo}"));
        }

        if (esperadas.Find(camada => !lista.Camadas.ContainsKey(camada)) is { } falta)
        {
            throw new AvatarInvalidoException($"Falta a camada {falta} do avatar.");
        }

        if (lista.Camadas.Count != esperadas.Count)
        {
            throw new AvatarInvalidoException("O avatar tem camadas que o Proteu não conhece.");
        }

        if (!lista.Camadas.Values.All(DentroDaImagem) || lista.Camadas.Values.Sum(lugar => (long)lugar[2] * lugar[3]) > (long)AreaMaxima * lado * lado)
        {
            throw new AvatarInvalidoException("As camadas do avatar não cabem na imagem dele.");
        }

        if (!Coerentes(lista.Movimento, lado))
        {
            throw new AvatarInvalidoException("As medidas do movimento do avatar estão erradas.");
        }

        bool DentroDaImagem(int[]? lugar) => lugar is [>= 0, >= 0, > 0, > 0] && (long)lugar[0] + lugar[2] <= lado && (long)lugar[1] + lugar[3] <= lado;
    }

    private static bool Coerentes(MedidasMovimento? medidas, int lado)
    {
        // Os pares são o começo e o fim de uma passagem suave, que precisa de algum espaço.
        double minimo = lado / 100.0;
        return medidas is not null && Par(medidas.Eixo) && Par(medidas.Rosto) && Faixa([medidas.Queixo, medidas.Gola]) &&
            Faixa(medidas.Cabelo) && Faixa(medidas.Nuca);

        // Um número que não é finito também fica de fora.
        bool Par(double[]? valores) => valores is { Length: 2 } && valores.All(valor => valor >= 0 && valor <= lado);

        bool Faixa(double[]? valores) => Par(valores) && valores![1] - valores[0] >= minimo;
    }

    /// <returns>Largura e altura; zero se não for um PNG.</returns>
    private static (int Largura, int Altura) MedirPng(ReadOnlySpan<byte> png)
    {
        ReadOnlySpan<byte> inicio = [0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R'];
        return png.Length >= 24 && png.StartsWith(inicio)
            ? (BinaryPrimitives.ReadInt32BigEndian(png[16..]), BinaryPrimitives.ReadInt32BigEndian(png[20..])) : default;
    }

    private static byte[] LerAte(Stream origem, int maximo, string excesso)
    {
        using MemoryStream saida = new();
        byte[] parte = new byte[81920];

        for (int lidos; (lidos = origem.Read(parte)) > 0;)
        {
            if (saida.Length + lidos > maximo)
            {
                throw new AvatarInvalidoException(excesso);
            }

            saida.Write(parte, 0, lidos);
        }

        return saida.ToArray();
    }

    [GeneratedRegex(@"[^\p{L}\p{M}\p{Nd} _()-]")]
    private static partial Regex Proibidos();

    [GeneratedRegex(" {2,}")]
    private static partial Regex Espacos();

    // O Windows não aceita estes como nome de arquivo.
    [GeneratedRegex(@"^(con|prn|aux|nul|com\d|lpt\d)\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Reservados();

    private sealed record Versao(int Formato);

    private sealed record Identificacao(string? Nome);

    /// <summary>
    /// Conta o que sai de cada entrada, sem acreditar no tamanho que o zip diz.
    /// </summary>
    private sealed class Leitor(ZipArchive zip)
    {
        private const string Excesso = "O avatar é grande demais.";

        private int _resta = BytesAbertos;

        public byte[] Ler(string nome, int maximo)
        {
            ZipArchiveEntry[] entradas = [.. zip.Entries.Where(entrada => entrada.FullName == nome)];

            if (entradas.Length != 1)
            {
                throw new AvatarInvalidoException(entradas.Length == 0 ? $"Falta o arquivo {nome} do avatar." : Estragado);
            }

            using Stream origem = entradas[0].Open();
            byte[] dados = LerAte(origem, Math.Min(maximo, _resta), Excesso);
            _resta -= dados.Length;
            return dados;
        }
    }
}

/// <summary>
/// A mensagem é a que o usuário vê.
/// </summary>
public sealed class AvatarInvalidoException(string mensagem, Exception? causa = null) : Exception(mensagem, causa);
