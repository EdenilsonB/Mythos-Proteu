using System.Security.Cryptography;
using System.Text;
using Mythos.Proteu.App.Interop;

namespace Mythos.Proteu.App.Services.Sistema;

/// <summary>
/// Uma instância por usuário e por pasta de dados. A segunda pede à primeira que se mostre, e sai.
/// </summary>
public sealed class InstanciaUnica : IDisposable
{
    private readonly EventWaitHandle _chamada;
    private RegisteredWaitHandle? _espera;

    public InstanciaUnica(string pastaDados)
    {
        byte[] pasta = SHA256.HashData(Encoding.UTF8.GetBytes(pastaDados.ToUpperInvariant()));
        _chamada = new EventWaitHandle(false, EventResetMode.AutoReset,
            $@"Local\MythosProteu.{Convert.ToHexString(pasta, 0, 8)}.mostrar", out bool criada);
        Primeira = criada;
    }

    public bool Primeira { get; }

    public void ChamarPrimeira()
    {
        // Quem está em primeiro plano é esta; sem ceder a vez, a outra não poderia vir para a frente.
        Nativo.AllowSetForegroundWindow(Nativo.QualquerProcesso);
        _chamada.Set();
    }

    /// <param name="acao">Roda fora da thread da interface.</param>
    public void Atender(Action acao)
    {
        _espera = ThreadPool.RegisterWaitForSingleObject(_chamada, (_, _) => acao(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    public void Dispose()
    {
        _espera?.Unregister(null);
        _chamada.Dispose();
    }
}
