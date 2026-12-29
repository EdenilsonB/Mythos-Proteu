using System.Runtime.InteropServices;

namespace Mythos.Proteu.Camera.Quadros;

/// <summary>
/// Memória comum entre o programa, que grava os quadros, e o componente, que os lê de dentro do serviço do Windows. São três
/// lugares: o programa grava num que não é o atual e só depois aponta para ele. Cada lugar tem uma contagem, ímpar durante a
/// gravação, que diz a quem lê se o quadro mudou no meio da cópia.
/// </summary>
/// <remarks>
/// O componente trata tudo o que está aqui como não confiável: os tamanhos são fixos no código, e nunca lidos da memória.
/// Ao mudar a disposição, aumente <see cref="Versao"/>, que também faz parte do nome.
/// </remarks>
public sealed unsafe class MemoriaQuadros : IDisposable
{
    public const int Versao = 1;
    public const int Lugares = 3;
    public const string NomePadrao = "MythosProteu.Quadros.v1";

    /// <summary>
    /// Onde o serviço a cria e o programa a procura: visível em todas as sessões do Windows.
    /// </summary>
    public const string EspacoServico = @"Global\";

    /// <summary>
    /// Fora do serviço (testes): só na sessão de quem abriu.
    /// </summary>
    public const string EspacoLocal = @"Local\";

    private const int Marca = 0x55544F50;
    private const int Cabecalho = 4096;
    private const int LerGravar = 6;
    private const nint Tamanho = Cabecalho + (nint)Lugares * FormatoQuadro.Bytes;

    // Sistema e Local Service: tudo. Quem está usando o computador: só ler e gravar. Ninguém mais.
    private const string Permissao = "D:P(A;;GA;;;SY)(A;;GA;;;LS)(A;;0x0006;;;IU)";

    private readonly nint _alca;
    private Dados* _dados;

    private MemoriaQuadros(nint alca, Dados* dados)
    {
        _alca = alca;
        _dados = dados;
    }

    ~MemoriaQuadros()
    {
        Fechar();
    }

    /// <summary>
    /// False se quem criou usa outra disposição. Nada é lido nem gravado nesse caso.
    /// </summary>
    public bool Compativel => Volatile.Read(ref D->Marca) == Marca && Volatile.Read(ref D->Versao) == Versao;

    /// <summary>
    /// Quantos quadros o componente já entregou: parado, ninguém está usando a câmera.
    /// </summary>
    public long Entregues => Volatile.Read(ref D->Entregues);

    /// <summary>
    /// Último erro anotado pelo componente (HRESULT), ou 0.
    /// </summary>
    public int UltimoErro => Volatile.Read(ref D->UltimoErro);

    /// <summary>
    /// Muda enquanto o programa estiver vivo; 0 se ele saiu.
    /// </summary>
    public int Pulso => Volatile.Read(ref D->Pulso);

    private Dados* D => _dados != null ? _dados : throw new ObjectDisposedException(nameof(MemoriaQuadros));

    /// <summary>
    /// Lado do componente. Se já existir, aberta por outro processo, usa a mesma.
    /// </summary>
    /// <returns>Null se o Windows não deixar.</returns>
    public static MemoriaQuadros? Criar(string nome)
    {
        if (ConvertStringSecurityDescriptorToSecurityDescriptorW(Permissao, 1, out nint descritor, 0) == 0)
        {
            return null;
        }

        Seguranca seguranca = new() { Tamanho = sizeof(Seguranca), Descritor = descritor };
        nint alca = CreateFileMappingW(-1, &seguranca, 4, 0, (int)Tamanho, nome);
        LocalFree(descritor);
        MemoriaQuadros? memoria = Mapear(alca != 0 ? alca : OpenFileMappingW(LerGravar, 0, nome));

        // Nova, vem zerada. Uma de outra versão fica como está.
        if (memoria is not null && Interlocked.CompareExchange(ref memoria.D->Versao, Versao, 0) == 0)
        {
            Volatile.Write(ref memoria.D->Marca, Marca);
        }

        return memoria;
    }

    /// <summary>
    /// Lado do programa.
    /// </summary>
    /// <returns>Null enquanto o componente não a tiver criado.</returns>
    public static MemoriaQuadros? Abrir(string nome)
    {
        return Mapear(OpenFileMappingW(LerGravar, 0, nome));
    }

    /// <summary>
    /// Só um programa pode gravar por vez.
    /// </summary>
    public void Publicar(ReadOnlySpan<uint> quadro)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(quadro.Length, FormatoQuadro.Pixels);
        Dados* d = D;
        int anterior = Volatile.Read(ref d->Atual);
        int lugar = ((anterior & 3) + 1) % Lugares;
        int* sequencia = d->Sequencias + lugar;

        // Ímpar: quem estiver copiando deste lugar descarta.
        int gravando = Volatile.Read(ref *sequencia) | 1;
        Interlocked.Exchange(ref *sequencia, gravando);
        quadro.CopyTo(Lugar(lugar));
        Interlocked.Exchange(ref *sequencia, gravando + 1);

        // A contagem nos bits de cima: o mesmo lugar, com outro quadro, é outro valor. Zero é "nenhum ainda".
        int contagem = (anterior >>> 2) + 1 & 0x3FFFFFFF;
        Volatile.Write(ref d->Atual, (contagem == 0 ? 1 : contagem) << 2 | lugar);
    }

    /// <summary>
    /// O programa continua vivo, mesmo sem quadro novo.
    /// </summary>
    public void Pulsar()
    {
        int proximo = Pulso + 1;
        Volatile.Write(ref D->Pulso, proximo == 0 ? 1 : proximo);
    }

    /// <summary>
    /// O programa vai sair ou desligar a câmera.
    /// </summary>
    public void Despedir()
    {
        Volatile.Write(ref D->Pulso, 0);
    }

    /// <summary>
    /// Copia o quadro atual, se for outro.
    /// </summary>
    /// <param name="ultimo">O valor devolvido na última cópia; 0 na primeira.</param>
    /// <returns>False se não há quadro novo ou se ele mudou durante a cópia: <paramref name="destino"/> pode ter lixo.</returns>
    public bool Copiar(ref int ultimo, Span<uint> destino)
    {
        Dados* d = D;

        for (int tentativa = 0; tentativa < Lugares; tentativa++)
        {
            int atual = Volatile.Read(ref d->Atual);
            int lugar = atual & 3;

            if (atual == ultimo || atual == 0 || lugar >= Lugares)
            {
                return false;
            }

            int antes = Volatile.Read(ref d->Sequencias[lugar]);

            if ((antes & 1) == 0)
            {
                Lugar(lugar).CopyTo(destino);
                Interlocked.MemoryBarrier();

                if (Volatile.Read(ref d->Sequencias[lugar]) == antes)
                {
                    ultimo = atual;
                    return true;
                }
            }
        }

        return false;
    }

    public void Contar()
    {
        Interlocked.Increment(ref D->Entregues);
    }

    public void Anotar(int erro)
    {
        Volatile.Write(ref D->UltimoErro, erro);
    }

    public void Dispose()
    {
        Fechar();
        GC.SuppressFinalize(this);
    }

    private void Fechar()
    {
        Dados* dados = _dados;
        _dados = null;

        if (dados != null)
        {
            UnmapViewOfFile((nint)dados);
            CloseHandle(_alca);
        }
    }

    private Span<uint> Lugar(int indice)
    {
        return new Span<uint>((byte*)D + Cabecalho + (nint)indice * FormatoQuadro.Bytes, FormatoQuadro.Pixels);
    }

    private static MemoriaQuadros? Mapear(nint alca)
    {
        if (alca == 0)
        {
            return null;
        }

        // Falha se a memória existente for menor. A alça fica aberta: o nome some com a última.
        nint dados = MapViewOfFile(alca, LerGravar, 0, 0, Tamanho);

        if (dados == 0)
        {
            CloseHandle(alca);
            return null;
        }

        return new MemoriaQuadros(alca, (Dados*)dados);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Dados
    {
        public int Marca;
        public int Versao;

        /// <summary>Lugar do quadro atual nos dois bits de baixo; nos de cima, quantos já foram publicados.</summary>
        public int Atual;

        public int Pulso;
        public long Entregues;
        public int UltimoErro;
        public fixed int Sequencias[Lugares];
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Seguranca
    {
        public int Tamanho;
        public nint Descritor;
        public int Herda;
    }

    [DllImport("kernel32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint CreateFileMappingW(nint arquivo, Seguranca* s, int protecao, int alto, int baixo, string nome);

    [DllImport("kernel32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint OpenFileMappingW(int acesso, int herda, string nome);

    [DllImport("kernel32", ExactSpelling = true)]
    private static extern nint MapViewOfFile(nint alca, int acesso, int alto, int baixo, nint tamanho);

    [DllImport("kernel32", ExactSpelling = true)]
    private static extern int UnmapViewOfFile(nint dados);

    [DllImport("kernel32", ExactSpelling = true)]
    private static extern int CloseHandle(nint alca);

    [DllImport("kernel32", ExactSpelling = true)]
    private static extern nint LocalFree(nint p);

    [DllImport("advapi32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int ConvertStringSecurityDescriptorToSecurityDescriptorW(string texto, int versao, out nint d, nint tamanho);
}
