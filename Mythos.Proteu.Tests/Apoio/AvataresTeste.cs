using System.Collections.Concurrent;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Mythos.Proteu.App.Avatar;
using Mythos.Proteu.Camera.Quadros;

namespace Mythos.Proteu.Tests.Apoio;

/// <summary>
/// Avatares inventados, lisos, de uma cor cada um, e os que vão no programa, abertos uma vez só para todos os testes.
/// </summary>
public static class AvataresTeste
{
    // Um ponto do corpo dos inventados, longe dos olhos e da boca.
    public const int PontoCorpo = 374 * FormatoQuadro.Largura + 455;

    // As medidas abaixo são em centésimos da imagem inteira. Ela precisa ser maior do que a cena: o filtro só reduz.
    private const int Escala = 8;

    private static readonly ConcurrentDictionary<string, Lazy<DesenhoAvatar>> Abertos = new();

    /// <summary>
    /// Para os testes que valem para todos.
    /// </summary>
    public static TheoryData<string> Embutidos => [.. ColecaoAvatares.Embutida.Nomes];

    public static DesenhoAvatar Embutido(string nome)
    {
        return Abertos.GetOrAdd(nome, _ => new Lazy<DesenhoAvatar>(() => ColecaoAvatares.Embutida.Carregar(nome))).Value;
    }

    /// <param name="preparando">Chamado no meio do preparo de cada desenho, na thread dele. A miniatura não passa por aqui.</param>
    /// <param name="avatares">Passos: de cada formato, na ordem do <see cref="FormatoBoca"/>.</param>
    public static ColecaoAvatares Inventar(Action<string>? preparando, params (string Nome, Color Cor, int[] Passos)[] avatares)
    {
        Dictionary<string, Dictionary<string, byte[]>> arquivos = avatares.ToDictionary(avatar => avatar.Nome,
            avatar => Desenhar(avatar.Cor, avatar.Passos));

        return new ColecaoAvatares(arquivos.Keys, (nome, arquivo) =>
        {
            if (arquivo == "Olhos.Fechado.png")
            {
                preparando?.Invoke(nome);
            }

            return arquivos[nome].TryGetValue(arquivo, out byte[]? conteudo) ? new MemoryStream(conteudo) : null;
        });
    }

    /// <summary>
    /// Um .proteu com estes arquivos.
    /// </summary>
    public static byte[] Empacotar(string nome, Dictionary<string, byte[]> arquivos)
    {
        return Zipar([Cabecalho(nome), .. arquivos.Select(arquivo => (arquivo.Key, arquivo.Value))]);
    }

    public static (string Nome, byte[] Dados) Cabecalho(string nome)
    {
        return ("avatar.json", JsonSerializer.SerializeToUtf8Bytes(new { formato = 1, nome }));
    }

    public static byte[] Zipar((string Nome, byte[] Dados)[] entradas, CompressionLevel nivel = CompressionLevel.NoCompression)
    {
        using MemoryStream saida = new();

        using (ZipArchive zip = new(saida, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach ((string nome, byte[] dados) in entradas)
            {
                using Stream entrada = zip.CreateEntry(nome, nivel).Open();
                entrada.Write(dados);
            }
        }

        return saida.ToArray();
    }

    /// <summary>
    /// Os arquivos de um avatar inventado, por nome.
    /// </summary>
    public static Dictionary<string, byte[]> Desenhar(Color cor, int[] passos, int esquerdaBase = 20, int larguraBase = 60)
    {
        Dictionary<string, int[]> lugares = [];
        Dictionary<string, byte[]> arquivos = [];
        Por("Base", esquerdaBase, 5, larguraBase, 95, cor);
        Por("Boca.Fechada", 40, 70, 20, 1, Colors.Black);

        foreach (FormatoBoca formato in Enum.GetValues<FormatoBoca>())
        {
            for (int passo = 1; passo <= passos[(int)formato]; passo++)
            {
                Por($"Boca.{formato}.{passo}", 40, 70, 12 + 2 * (int)formato, 1 + passo, Colors.Black);
            }
        }

        foreach (Olhos olhos in Enum.GetValues<Olhos>())
        {
            Por("Olhos." + olhos, 40, 40, 20, 5 - (int)olhos, Colors.Gray);
        }

        Por("Sobrancelhas", 40, 30, 20, 2, Colors.Gray);
        arquivos["camadas.json"] = JsonSerializer.SerializeToUtf8Bytes(new { tamanho = 100 * Escala, movimento = Medir(), camadas = lugares });
        return arquivos;

        static MedidasMovimento Medir() => new(65 * Escala, 80 * Escala, [50 * Escala, 75 * Escala], [50 * Escala, 45 * Escala],
            [25 * Escala, 35 * Escala], [50 * Escala, 65 * Escala]);

        void Por(string nome, int x, int y, int largura, int altura, Color cor)
        {
            PngBitmapEncoder gravador = new();
            gravador.Frames.Add(BitmapFrame.Create(ImagensTeste.Lisa(largura * Escala, altura * Escala, cor)));
            using MemoryStream png = new();
            gravador.Save(png);
            lugares[nome] = [x * Escala, y * Escala, largura * Escala, altura * Escala];
            arquivos[nome + ".png"] = png.ToArray();
        }
    }
}
