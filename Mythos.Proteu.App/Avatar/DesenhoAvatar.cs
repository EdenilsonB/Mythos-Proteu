using System.IO;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Mythos.Proteu.Camera.Quadros;

namespace Mythos.Proteu.App.Avatar;

/// <summary>
/// As camadas de um avatar, preparadas ao criar, o que demora. Montar um quadro é só colá-las.
/// </summary>
public sealed class DesenhoAvatar
{
    /// <summary>
    /// Altura da imagem inteira na cena: o corpo passa do pé do quadro.
    /// </summary>
    public const int AlturaNaCena = 740;

    // Onde a imagem começa: o cabelo não encosta em cima.
    private const double Topo = 4;

    // O rosto, em partes do lado da imagem inteira. Um quadrado.
    private const double RostoX = 0.16;
    private const double LadoRosto = 0.68;

    // O dobro do que aparece na tela, para continuar nítida com o Windows ampliado.
    private const int LadoMiniatura = 80;

    private readonly Camada _base;
    private readonly Camada _fechada;
    private readonly Camada[][] _bocas;
    private readonly Camada[] _olhos;
    private readonly Camada _sobrancelhas;
    private readonly Deformacao _deformacao;

    /// <param name="abrir">Um arquivo do avatar, pelo nome.</param>
    public DesenhoAvatar(Func<string, Stream> abrir)
    {
        Leitor leitor = new(abrir);
        _base = Preparar("Base");
        _fechada = Preparar("Boca.Fechada");

        // Quantas aberturas cada formato tem é o desenho que diz.
        _bocas = [.. Enum.GetNames<FormatoBoca>().Select(formato => Enumerable.Range(1, leitor.Lista.Camadas.Count)
            .Select(passo => $"Boca.{formato}.{passo}").TakeWhile(leitor.Lista.Camadas.ContainsKey).Select(Preparar).ToArray())];
        _olhos = [.. Enum.GetNames<Olhos>().Select(nome => Preparar("Olhos." + nome))];
        _sobrancelhas = Preparar("Sobrancelhas");

        const double esquerda = (FormatoQuadro.Largura - AlturaNaCena) / 2.0;
        _deformacao = new Deformacao(leitor.Lista.Movimento, leitor.Lista.Tamanho, AlturaNaCena, esquerda, Topo);

        Camada Preparar(string nome) => leitor.Preparar(nome, AlturaNaCena, esquerda, Topo);
    }

    public long Bytes => new[] { _base, _fechada, _sobrancelhas }.Concat(_bocas.SelectMany(formato => formato)).Concat(_olhos)
        .Sum(camada => camada.Bytes) + _deformacao.Bytes;

    /// <summary>
    /// Aberturas do formato, fora a fechada.
    /// </summary>
    public int Passos(FormatoBoca formato)
    {
        return _bocas[(int)formato].Length;
    }

    /// <param name="cena">De quem chama, sempre a mesma: aproveita o que não mudou desde o quadro anterior.</param>
    public void Compor(Span<uint> quadro, PoseAvatar pose, Fundo fundo, CenaAvatar cena)
    {
        fundo.Preencher(quadro);

        if (pose == pose.Reta())
        {
            Colar(quadro, pose);
        }
        else
        {
            cena.Montar(this, pose);
            _deformacao.Aplicar(cena, quadro, pose);
        }
    }

    /// <summary>
    /// As camadas da pose, com a cabeça no lugar, sobre o que já estiver no quadro.
    /// </summary>
    public void Colar(Span<uint> quadro, PoseAvatar pose)
    {
        _base.Colar(quadro, pose.Subida);
        Camada boca = pose.Boca.Passo == 0 ? _fechada : _bocas[(int)pose.Boca.Formato][pose.Boca.Passo - 1];
        boca.Colar(quadro, pose.Subida);
        _olhos[(int)pose.Olhos].Colar(quadro, pose.Subida);
        _sobrancelhas.Colar(quadro, pose.Subida + pose.SubidaSobrancelhas);
    }

    /// <summary>
    /// O rosto parado, com o fundo transparente. Prepara só as camadas de que precisa.
    /// </summary>
    public static BitmapSource Miniatura(Func<string, Stream> abrir)
    {
        Leitor leitor = new(abrir);
        uint[] quadro = new uint[FormatoQuadro.Pixels];
        const double altura = LadoMiniatura / LadoRosto;

        foreach (string nome in new[] { "Base", "Boca.Fechada", "Olhos.Aberto", "Sobrancelhas" })
        {
            leitor.Preparar(nome, altura, -RostoX * altura, 0).Colar(quadro, 0);
        }

        BitmapSource miniatura = BitmapSource.Create(LadoMiniatura, LadoMiniatura, 96, 96, PixelFormats.Pbgra32, null, quadro,
            FormatoQuadro.Largura * sizeof(uint));
        miniatura.Freeze();
        return miniatura;
    }

    private sealed class Leitor
    {
        private readonly Func<string, Stream> _abrir;

        public Leitor(Func<string, Stream> abrir)
        {
            _abrir = abrir;
            using Stream arquivo = abrir(ListaCamadas.Arquivo);
            Lista = JsonSerializer.Deserialize<ListaCamadas>(arquivo, JsonSerializerOptions.Web)!;
        }

        public ListaCamadas Lista { get; }

        /// <param name="altura">Da imagem inteira, na cena.</param>
        /// <param name="cenaX">Onde a imagem inteira começa na cena.</param>
        /// <param name="cenaY">Idem, na altura.</param>
        public Camada Preparar(string nome, double altura, double cenaX, double cenaY)
        {
            using Stream png = _abrir(nome + ".png");
            BitmapFrame imagem = BitmapFrame.Create(png, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
            int[] lugar = Lista.Camadas[nome];
            return new Camada(ImagemCamada.Ler(imagem, lugar[0], lugar[1]), altura / Lista.Tamanho, cenaX, cenaY);
        }
    }
}
