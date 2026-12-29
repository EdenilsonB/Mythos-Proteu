namespace Mythos.Proteu.Camera.Quadros;

/// <summary>
/// Escolhe o quadro que a câmera entrega: o último do programa ou, sem ele, o neutro.
/// </summary>
/// <param name="agora">Relógio em milissegundos.</param>
public sealed unsafe class SaidaQuadros(MemoriaQuadros? memoria, Func<long> agora)
{
    /// <summary>
    /// Sem sinal do programa por este tempo, ele travou ou fechou.
    /// </summary>
    public const long Tolerancia = 2000;

    private const int Neutro = -1;

    private readonly uint[] _copia = new uint[FormatoQuadro.Pixels];
    private readonly uint[] _quadro = new uint[FormatoQuadro.Pixels];
    private readonly byte[] _nv12 = new byte[Conversao.BytesNv12];
    private int _ultimo;
    private int _emUso;
    private int _convertido;
    private int _pulso;
    private long _visto = long.MinValue / 2;

    /// <param name="passo">Bytes entre duas linhas; negativo se a imagem ficar de cabeça para baixo na memória.</param>
    public void Escrever(bool nv12, byte* destino, int passo)
    {
        Escolher();

        if (!nv12)
        {
            Conversao.CopiarBgra(_quadro, destino, passo);
            return;
        }

        if (_convertido != _emUso)
        {
            Conversao.ParaNv12(_quadro, _nv12);
            _convertido = _emUso;
        }

        Conversao.CopiarNv12(_nv12, destino, passo);
    }

    private void Escolher()
    {
        if (!ProgramaVivo())
        {
            if (_emUso != Neutro)
            {
                QuadroNeutro.Desenhar(_quadro);
                _emUso = Neutro;

                // Na volta do programa, o último dele vale de novo.
                _ultimo = 0;
            }

            return;
        }

        if (memoria!.Copiar(ref _ultimo, _copia))
        {
            _copia.CopyTo(_quadro);
            _emUso = _ultimo;
        }
        else if (_emUso == 0)
        {
            QuadroNeutro.Desenhar(_quadro);
            _emUso = Neutro;
        }
    }

    private bool ProgramaVivo()
    {
        if (memoria is not { Compativel: true })
        {
            return false;
        }

        int pulso = memoria.Pulso;

        if (pulso != _pulso)
        {
            _pulso = pulso;
            _visto = agora();
        }

        return pulso != 0 && agora() - _visto <= Tolerancia;
    }
}
