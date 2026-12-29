using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows.Media;
using Mythos.Proteu.App.Avatar;
using Mythos.Proteu.App.Services.Audio;
using Mythos.Proteu.App.Services.Origens;
using Mythos.Proteu.Camera.Quadros;
using Mythos.Proteu.Tests.Apoio;

namespace Mythos.Proteu.Tests.Avatar;

/// <summary>
/// O quadro composto. Não prende o desenho, que ainda vai mudar: só confere o que qualquer avatar do programa tem de cumprir.
/// </summary>
public class OrigemAvatarTests
{
    private const uint Verde = 0x00FF00;

    private readonly uint[] _quadro = new uint[FormatoQuadro.Pixels];
    private DesenhoAvatar _desenho = null!;
    private float _nivel;
    private Tom _tom = Tom.A;
    private double _agora;

    [Theory]
    [MemberData(nameof(AvataresTeste.Embutidos), MemberType = typeof(AvataresTeste))]
    public void Cada_pose_e_diferente_e_tem_fundo_e_avatar(string avatar)
    {
        Usar(avatar);
        List<uint[]> poses = [.. from boca in Bocas() from olhos in Enum.GetValues<Olhos>()
                                 select Compor(new PoseAvatar(boca, olhos))];

        Assert.True(poses.Count >= 20);
        Assert.All(poses, pose =>
        {
            Assert.Equal(0xFF000000 | Verde, pose[0]);
            Assert.Equal(0xFF000000 | Verde, pose[FormatoQuadro.Largura - 1]);
            Assert.True(Array.TrueForAll(pose, pixel => pixel >> 24 == 255));
            Assert.InRange(pose.Count(pixel => pixel != (0xFF000000 | Verde)), FormatoQuadro.Pixels / 10, FormatoQuadro.Pixels * 9 / 10);
        });

        // Nenhuma repetida; e cada boca, com os mesmos olhos, muda bem mais do que um ponto ou outro.
        Assert.Equal(poses.Count, poses.Select(pose => Convert.ToHexString(SHA256.HashData(MemoryMarshal.AsBytes<uint>(pose))))
            .Distinct().Count());
        List<uint[]> bocas = [.. poses.Where((_, i) => i % 4 == 0)];

        for (int i = 0; i < bocas.Count; i++)
        {
            Assert.All(bocas.Skip(i + 1), outra => Assert.True(Diferentes(bocas[i], outra) > 50, $"A boca {i} se repete."));
        }
    }

    [Theory]
    [MemberData(nameof(AvataresTeste.Embutidos), MemberType = typeof(AvataresTeste))]
    public void Ao_subir_um_pixel_o_desenho_e_o_mesmo_e_a_borda_de_baixo_nao_aparece(string avatar)
    {
        Usar(avatar);
        uint[] parado = Compor(default), acima = Compor(new PoseAvatar(Subida: Camada.Fracoes));
        int l = FormatoQuadro.Largura;

        Assert.Equal(parado.AsSpan(l * 2, FormatoQuadro.Pixels - l * 3), acima.AsSpan(l, FormatoQuadro.Pixels - l * 3));

        // No ponto mais alto: embaixo ainda há corpo, e em cima o cabelo não encosta na borda.
        uint[] alto = Compor(new PoseAvatar(Subida: Movimento.SubidaMaxima * Camada.Fracoes));
        Assert.InRange(alto[^l..].Count(EhAvatar), parado[^l..].Count(EhAvatar), l);
        Assert.DoesNotContain(alto[..(l * 2)], EhAvatar);

        static bool EhAvatar(uint pixel) => pixel != (0xFF000000 | Verde);
    }

    [Theory]
    [MemberData(nameof(AvataresTeste.Embutidos), MemberType = typeof(AvataresTeste))]
    public void So_desenha_quando_algo_muda(string avatar)
    {
        Usar(avatar);
        OrigemAvatar origem = Criar();

        Assert.True(origem.Animada);
        Assert.True(Passar(origem));

        // Antes da primeira piscada, calado: só a respiração, que muda poucos quadros.
        Assert.InRange(Enumerable.Range(0, 50).Count(_ => Passar(origem)), 1, 6);

        origem.Fundo = new Fundo(0xFF);
        Assert.True(Passar(origem));
        Assert.Equal(0xFF0000FF, _quadro[0]);

        _nivel = 0.1f;
        Assert.True(Passar(origem));
        Assert.True(origem.Volume > BocaPorVolume.Abre);
    }

    [Theory]
    [MemberData(nameof(AvataresTeste.Embutidos), MemberType = typeof(AvataresTeste))]
    public void Parar_fecha_a_boca_na_hora_e_ela_volta(string avatar)
    {
        Usar(avatar);
        OrigemAvatar origem = Criar();
        _nivel = 0.2f;
        Passar(origem);
        Passar(origem);
        uint[] falando = [.. _quadro];

        origem.BocaParada = true;
        Assert.True(Passar(origem));
        Assert.True(Diferentes(falando, _quadro) > 100);
        Assert.Equal(0, origem.Volume);

        origem.BocaParada = false;
        Assert.True(Passar(origem));
        Assert.True(Passar(origem));
        Assert.True(origem.Volume > BocaPorVolume.Abre);
    }

    [Fact]
    public void Camadas_iguais_a_imagem_de_baixo_nao_deixam_emenda()
    {
        // Uma imagem lisa, e sobre ela um pedaço da mesma cor com a borda suave: em nenhuma fração ele pode aparecer.
        const int lado = 400;
        const uint cor = 0xFFC08050;
        uint[] inteira = new uint[lado * lado], pedaco = new uint[100 * 100];
        Array.Fill(inteira, cor);

        for (int i = 0; i < pedaco.Length; i++)
        {
            uint a = (uint)Math.Clamp(Math.Min(Math.Min(i % 100, 99 - i % 100), Math.Min(i / 100, 99 - i / 100)) * 25, 0, 255);
            pedaco[i] = a << 24 | 0xC0 * a / 255 << 16 | 0x80 * a / 255 << 8 | 0x50 * a / 255;
        }

        Camada fundo = new(new ImagemCamada(inteira, 0, 0, lado, lado), 0.59, 100.3, 50.7);
        Camada parte = new(new ImagemCamada(pedaco, 131, 87, 100, 100), 0.59, 100.3, 50.7);

        for (int subida = 0; subida < 8; subida++)
        {
            fundo.Colar(_quadro, subida);
            parte.Colar(_quadro, subida);

            for (int y = 90; y < 170; y++)
            {
                foreach (uint pixel in _quadro.AsSpan(y * FormatoQuadro.Largura + 170, 90))
                {
                    Assert.InRange((int)(pixel >> 16 & 255), 0xC0 - 2, 0xC0 + 2);
                    Assert.InRange((int)(pixel >> 8 & 255), 0x80 - 2, 0x80 + 2);
                    Assert.InRange((int)(pixel & 255), 0x50 - 2, 0x50 + 2);
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(AvataresTeste.Embutidos), MemberType = typeof(AvataresTeste))]
    public void Todas_as_fracoes_tem_a_mesma_nitidez(string avatar)
    {
        Usar(avatar);
        double[] nitidez = [.. Enumerable.Range(0, Camada.Fracoes).Select(fracao =>
        {
            uint[] quadro = Compor(new PoseAvatar(Subida: fracao));
            double soma = 0;

            for (int i = 100 * FormatoQuadro.Largura; i < 600 * FormatoQuadro.Largura; i++)
            {
                soma += Math.Pow((quadro[i] >> 8 & 255) - (double)(quadro[i + FormatoQuadro.Largura] >> 8 & 255), 2);
            }

            return Math.Sqrt(soma);
        })];

        Assert.InRange(nitidez.Max() / nitidez.Min(), 1, 1.02);
    }

    [Theory]
    [MemberData(nameof(AvataresTeste.Embutidos), MemberType = typeof(AvataresTeste))]
    public void Imagem_de_fundo_se_mistura_com_a_borda_do_avatar_e_fica_parada(string avatar)
    {
        Usar(avatar);
        // Cada pixel do avatar é cor + fundo * (1 - opacidade): com o branco e o preto, dá para prever o de uma imagem.
        uint[] imagem = new uint[FormatoQuadro.Pixels];

        for (int i = 0; i < imagem.Length; i++)
        {
            imagem[i] = (i / 7 % 2 == 0) ? 0xFFFFFFFF : 0xFF000000;
        }

        Fundo fundo = new(imagem);

        foreach (PoseAvatar pose in new[] { default, new PoseAvatar(Subida: 7, SubidaSobrancelhas: 3) })
        {
            uint[] preto = Compor(pose, new Fundo(0)), branco = Compor(pose, new Fundo(0xFFFFFF)), saida = Compor(pose, fundo);
            int bordas = 0;

            for (int i = 0; i < saida.Length; i++)
            {
                if (saida[i] != (imagem[i] == 0xFFFFFFFF ? branco[i] : preto[i]))
                {
                    Assert.Fail($"Pixel {i} não se misturou com o fundo.");
                }

                bordas += branco[i] != preto[i] && branco[i] != 0xFFFFFFFF ? 1 : 0;
            }

            Assert.True(bordas > 500);
        }
    }

    [Theory]
    [MemberData(nameof(AvataresTeste.Embutidos), MemberType = typeof(AvataresTeste))]
    public void Compor_nao_aloca_memoria(string avatar)
    {
        Usar(avatar);
        Fundo fundo = new(new uint[FormatoQuadro.Pixels]);
        CenaAvatar cena = new();
        _desenho.Compor(_quadro, new PoseAvatar(Inclinacao: 1), fundo, cena);
        _desenho.Compor(_quadro, default, fundo, cena);
        long antes = GC.GetAllocatedBytesForCurrentThread();

        for (int i = 0; i < 20; i++)
        {
            _desenho.Compor(_quadro, new PoseAvatar(Subida: i % 12, Inclinacao: i % 3 * 40, Cabelo: i % 2), fundo, cena);
        }

        Assert.Equal(antes, GC.GetAllocatedBytesForCurrentThread());
    }

    [Fact]
    public void Trocar_o_desenho_no_meio_da_fala_usa_so_os_passos_que_ele_tem()
    {
        ColecaoAvatares avatares = AvataresTeste.Inventar(null, ("muitos", Colors.Red, [8, 5, 6, 4]), ("poucos", Colors.Blue, [2, 1, 1, 1]));
        DesenhoAvatar muitos = avatares.Carregar("muitos"), poucos = avatares.Carregar("poucos");
        _desenho = muitos;
        OrigemAvatar origem = Criar();
        _nivel = 0.2f;

        foreach (Tom tom in new[] { Tom.A, Tom.E, Tom.O, Tom.U })
        {
            _tom = tom;
            origem.Desenho = muitos;

            for (int i = 0; i < 15; i++)
            {
                Passar(origem);
            }

            Assert.Equal(QuadrosTeste.Vermelho, _quadro[AvataresTeste.PontoCorpo]);

            // Toda aberta: no quadro seguinte já é o novo, também todo aberto, sem fechar no caminho.
            origem.Desenho = poucos;
            Assert.True(Passar(origem));
            Assert.Equal(QuadrosTeste.Azul, _quadro[AvataresTeste.PontoCorpo]);
            Assert.True(origem.Volume > BocaPorVolume.Abre);

            // Só a boca dos inventados é preta. A subida muda, no máximo, a borda dela.
            FormatoBoca formato = Enum.Parse<FormatoBoca>(tom.ToString());
            PosicaoBoca aberta = new(formato, poucos.Passos(formato));
            Assert.Contains(Pretos(_quadro), Enumerable.Range(0, Movimento.SubidaMaxima * Camada.Fracoes + 1)
                .Select(subida => Pretos(Compor(poucos, new PoseAvatar(aberta, Subida: subida), new Fundo(Verde)))));
        }
    }

    [Fact]
    public async Task Trocar_o_desenho_de_outra_thread_nunca_mistura_nem_falha()
    {
        ColecaoAvatares avatares = AvataresTeste.Inventar(null, ("muitos", Colors.Red, [8, 5, 6, 4]), ("poucos", Colors.Blue, [1, 1, 1, 0]));
        DesenhoAvatar muitos = avatares.Carregar("muitos"), poucos = avatares.Carregar("poucos");
        _desenho = muitos;
        OrigemAvatar origem = Criar(100);
        _nivel = 0.2f;
        using CancellationTokenSource fim = new();
        Task trocas = Task.Run(() =>
        {
            for (int i = 0; !fim.IsCancellationRequested; i++)
            {
                origem.Desenho = i % 2 == 0 ? poucos : muitos;
            }
        });

        for (int i = 0; i < 400; i++)
        {
            _tom = (Tom)(i / 7 % 6);
            Passar(origem);
            Assert.Contains(_quadro[AvataresTeste.PontoCorpo], new[] { QuadrosTeste.Vermelho, QuadrosTeste.Azul });
        }

        fim.Cancel();
        await trocas;
    }

    private static int Pretos(uint[] quadro) => quadro.Count(pixel => pixel == 0xFF000000);

    private void Usar(string avatar)
    {
        _desenho = AvataresTeste.Embutido(avatar);
    }

    private IEnumerable<PosicaoBoca> Bocas()
    {
        return Enum.GetValues<FormatoBoca>().SelectMany(formato => Enumerable.Range(1, _desenho.Passos(formato))
            .Select(passo => new PosicaoBoca(formato, passo))).Prepend(default);
    }

    private OrigemAvatar Criar(int intensidade = 0)
    {
        return new OrigemAvatar(_desenho, () => new Som(_nivel, _tom), () => TimeSpan.FromSeconds(_agora), new Random(7))
        {
            Fundo = new Fundo(Verde),
            Intensidade = intensidade
        };
    }

    private bool Passar(OrigemAvatar origem)
    {
        _agora += 1 / 30.0;
        return origem.Desenhar(_quadro);
    }

    private uint[] Compor(PoseAvatar pose, Fundo? fundo = null)
    {
        return Compor(_desenho, pose, fundo ?? new Fundo(Verde));
    }

    private static uint[] Compor(DesenhoAvatar desenho, PoseAvatar pose, Fundo fundo)
    {
        uint[] quadro = new uint[FormatoQuadro.Pixels];
        desenho.Compor(quadro, pose, fundo, new CenaAvatar());
        return quadro;
    }

    private static int Diferentes(uint[] a, uint[] b) => a.Zip(b).Count(par => par.First != par.Second);
}
