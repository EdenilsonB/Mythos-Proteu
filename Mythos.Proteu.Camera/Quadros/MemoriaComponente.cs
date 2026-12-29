using System.Diagnostics;

namespace Mythos.Proteu.Camera.Quadros;

/// <summary>
/// A memória comum do lado do componente, uma por processo.
/// </summary>
internal static class MemoriaComponente
{
    /// <summary>
    /// Null se não deu para criar: a câmera funciona assim mesmo, com o quadro neutro.
    /// </summary>
    public static readonly MemoriaQuadros? Atual = Criar();

    private static MemoriaQuadros? Criar()
    {
        try
        {
            // Os serviços ficam na sessão 0. Fora dela, nunca mexe na memória da câmera de verdade.
            using Process processo = Process.GetCurrentProcess();
            string espaco = processo.SessionId == 0 ? MemoriaQuadros.EspacoServico : MemoriaQuadros.EspacoLocal;
            return MemoriaQuadros.Criar(espaco + MemoriaQuadros.NomePadrao);
        }
        catch (Exception)
        {
            return null;
        }
    }
}
