using System.Windows.Media;
using Mythos.Proteu.App.Avatar;
using Mythos.Proteu.App.Services.Origens;

namespace Mythos.Proteu.App.Services.Fundos;

/// <summary>
/// Uma imagem de fundo do jeito que o usuário a quer.
/// </summary>
/// <param name="Cor">Aparece onde a imagem é transparente.</param>
public sealed record PedidoFundo(string Nome, Color Cor, int Desfoque);

/// <summary>
/// Lê e desfoca a imagem fora da thread da interface, um pedido por vez. Se outros chegarem no meio, só o último é feito. Use
/// sempre a mesma thread, que é a que recebe o resultado.
/// </summary>
/// <param name="pronto">Null se a imagem não pôde ser lida.</param>
public sealed class PreparadorFundo(FundosService fundos, Action<Fundo?> pronto)
{
    private PedidoFundo? _pedido;
    private bool _fazendo;
    private bool _desistiu;

    // A última lida, para mexer no desfoque sem abrir o arquivo de novo. Só é usada por um pedido de cada vez.
    private (string Nome, Color Cor, uint[] Quadro)? _nitida;

    /// <param name="pedido">Null desiste do que estiver em andamento.</param>
    public async Task PedirAsync(PedidoFundo? pedido)
    {
        _pedido = pedido;
        _desistiu = pedido is null;

        if (_fazendo)
        {
            return;
        }

        _fazendo = true;

        try
        {
            while (_pedido is { } atual)
            {
                Fundo? feito = await Task.Run(() => Preparar(atual));

                if (_pedido == atual)
                {
                    _pedido = null;
                    pronto(feito);
                }
            }

            if (_desistiu)
            {
                _nitida = null;
            }
        }
        finally
        {
            _fazendo = false;
        }
    }

    private Fundo? Preparar(PedidoFundo pedido)
    {
        try
        {
            if (_nitida is not { } nitida || nitida.Nome != pedido.Nome || nitida.Cor != pedido.Cor)
            {
                _nitida = nitida = (pedido.Nome, pedido.Cor, fundos.Ler(pedido.Nome, pedido.Cor));
            }

            return new Fundo(Desfoque.Aplicar(nitida.Quadro, pedido.Desfoque));
        }
        catch (ImagemInvalidaException)
        {
            return null;
        }
    }
}
