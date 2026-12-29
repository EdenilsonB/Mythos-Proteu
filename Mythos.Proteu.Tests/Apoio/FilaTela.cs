using System.Collections.Concurrent;

namespace Mythos.Proteu.Tests.Apoio;

/// <summary>
/// No lugar da thread da interface.
/// </summary>
internal sealed class FilaTela : SynchronizationContext
{
    private readonly ConcurrentQueue<(SendOrPostCallback Acao, object? Estado)> _acoes = new();

    public override void Post(SendOrPostCallback d, object? state) => _acoes.Enqueue((d, state));

    public void Executar()
    {
        while (_acoes.TryDequeue(out (SendOrPostCallback Acao, object? Estado) item))
        {
            Fazer(() => item.Acao(item.Estado));
        }
    }

    public void Fazer(Action acao)
    {
        SynchronizationContext? antes = Current;
        SetSynchronizationContext(this);

        try
        {
            acao();
        }
        finally
        {
            SetSynchronizationContext(antes);
        }
    }

    /// <summary>
    /// Espera, fazendo o que chegar para a tela.
    /// </summary>
    public void Ate(Func<bool> condicao)
    {
        Assert.True(SpinWait.SpinUntil(() =>
        {
            Thread.Sleep(5);
            Executar();
            return condicao();
        }, 6000));
    }
}
