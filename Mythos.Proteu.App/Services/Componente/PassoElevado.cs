using System.ComponentModel;
using System.Diagnostics;

namespace Mythos.Proteu.App.Services.Componente;

public enum ResultadoElevacao
{
    Feito,

    /// <summary>Removido do Windows, mas com arquivos ainda em uso.</summary>
    FaltaReiniciar,

    /// <summary>O usuário não autorizou.</summary>
    Cancelado,

    Falhou
}

/// <summary>
/// O programa se abre de novo como administrador para um de dois passos fixos. Nada mais é aceito junto: nem caminho, nem
/// arquivo, nem opção.
/// </summary>
public sealed class PassoElevado
{
    public const string Instalar = "--instalar-componente";
    public const string Remover = "--remover-componente";

    private const int CodigoFeito = 0;
    private const int CodigoFaltaReiniciar = 2;
    private const int CancelouElevacao = 1223;

    /// <summary>
    /// Lado do administrador.
    /// </summary>
    /// <returns>Código de saída, ou null se não é um dos passos.</returns>
    public static int? Executar(string[] argumentos)
    {
        return Executar(argumentos, InstaladorComponente.Padrao, Environment.IsPrivilegedProcess);
    }

    public static int? Executar(string[] argumentos, InstaladorComponente instalador, bool administrador)
    {
        if (argumentos is not [Instalar or Remover])
        {
            return null;
        }

        try
        {
            if (!administrador)
            {
                throw new UnauthorizedAccessException();
            }

            if (argumentos[0] == Instalar)
            {
                instalador.Instalar();
                return CodigoFeito;
            }

            return instalador.Remover() ? CodigoFeito : CodigoFaltaReiniciar;
        }
        catch (Exception e)
        {
            return e.HResult < 0 ? e.HResult : -1;
        }
    }

    /// <summary>
    /// Lado do usuário: mostra o pedido de autorização do Windows e espera.
    /// </summary>
    public async Task<(ResultadoElevacao Resultado, int Codigo)> PedirAsync(string passo)
    {
        try
        {
            using Process? processo = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, passo)
            {
                UseShellExecute = true,
                Verb = "runas"
            });

            if (processo is null)
            {
                return (ResultadoElevacao.Falhou, 0);
            }

            await processo.WaitForExitAsync();

            return (processo.ExitCode switch
            {
                CodigoFeito => ResultadoElevacao.Feito,
                CodigoFaltaReiniciar => ResultadoElevacao.FaltaReiniciar,
                _ => ResultadoElevacao.Falhou
            }, processo.ExitCode);
        }
        catch (Win32Exception e) when (e.NativeErrorCode == CancelouElevacao)
        {
            return (ResultadoElevacao.Cancelado, 0);
        }
        catch (Win32Exception e)
        {
            return (ResultadoElevacao.Falhou, e.NativeErrorCode);
        }
    }
}
