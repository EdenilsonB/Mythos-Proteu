using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Mythos.Proteu.App.Models;
using Mythos.Proteu.App.Services.Fundos;

namespace Mythos.Proteu.App.Services.Configuracoes;

/// <summary>
/// O config.json da pasta de dados.
/// </summary>
public sealed partial class ConfiguracaoService(string pasta)
{
    private static readonly JsonSerializerOptions Opcoes = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string PastaPadrao { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Mythos", "Proteu");

    public string Arquivo { get; } = Path.Combine(pasta, "config.json");

    /// <summary>
    /// Sem arquivo, devolve a inicial. Com um ilegível, a imagem parada, que não usa o microfone; ele fica guardado ao lado, com
    /// outro nome.
    /// </summary>
    public ConfiguracaoProteu Ler()
    {
        try
        {
            ConfiguracaoProteu lida = JsonSerializer.Deserialize<ConfiguracaoProteu>(File.ReadAllText(Arquivo), Opcoes) ?? new();
            return lida with
            {
                Imagem = string.IsNullOrWhiteSpace(lida.Imagem) ? null : lida.Imagem,
                CorFundo = Cor().IsMatch(lida.CorFundo ?? string.Empty) ? lida.CorFundo! : ConfiguracaoProteu.CorFundoPadrao,
                Microfone = string.IsNullOrWhiteSpace(lida.Microfone) ? null : lida.Microfone,
                Sensibilidade = Math.Clamp(lida.Sensibilidade, 0, 100),
                ImagemFundo = FundosService.NomeValido(lida.ImagemFundo) ? lida.ImagemFundo : null,
                Desfoque = Math.Clamp(lida.Desfoque, 0, Desfoque.Maximo),
                AvatarEscolhido = string.IsNullOrWhiteSpace(lida.AvatarEscolhido) ? null : lida.AvatarEscolhido,
                Movimento = Math.Clamp(lida.Movimento, 0, 100)
            };
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return ConfiguracaoProteu.Inicial;
        }
        catch (JsonException)
        {
            try
            {
                File.Move(Arquivo, Path.Combine(pasta, "config.invalido.json"), overwrite: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Continua no lugar, até a próxima gravação.
            }

            return new();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new();
        }
    }

    /// <summary>
    /// Grava ao lado e troca: uma queda no meio não estraga o arquivo que já existe.
    /// </summary>
    /// <returns>False se o Windows não deixou.</returns>
    public bool Gravar(ConfiguracaoProteu configuracao)
    {
        try
        {
            Directory.CreateDirectory(pasta);
            string novo = Arquivo + ".novo";

            using (FileStream saida = new(novo, FileMode.Create, FileAccess.Write))
            {
                JsonSerializer.Serialize(saida, configuracao, Opcoes);
                saida.Flush(flushToDisk: true);
            }

            File.Move(novo, Arquivo, overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex Cor();
}
