using Mythos.Proteu.App.Services.Audio;
using Mythos.Proteu.Tests.Apoio;

namespace Mythos.Proteu.Tests.Audio;

public sealed class EscutaMicrofoneTests : IDisposable
{
    private readonly AudioFalso _audio = new() { Nivel = 0.25f };
    private readonly EscutaMicrofone _escuta;

    public EscutaMicrofoneTests()
    {
        _escuta = new EscutaMicrofone(_audio, TimeSpan.FromMilliseconds(50));
    }

    public void Dispose() => _escuta.Dispose();

    [Theory]
    [InlineData(true, false, false, true, true)]
    [InlineData(true, false, true, false, true)]
    [InlineData(true, false, true, true, true)]
    [InlineData(true, false, false, false, false)]
    [InlineData(true, true, true, true, false)]
    [InlineData(false, false, true, true, false)]
    public void So_precisa_com_avatar_boca_livre_e_alguem_vendo(bool avatar, bool parada, bool ligada, bool previa, bool precisa)
    {
        Assert.Equal(precisa, EscutaMicrofone.Precisa(avatar, parada, ligada, previa));
    }

    [Fact]
    public void Abre_so_quando_precisa_e_solta_depois()
    {
        Thread.Sleep(150);
        Assert.Equal(0, _audio.Aberturas);

        _escuta.Usar(true);
        Ate(() => _escuta.Som.Nivel == 0.25f);
        Assert.Equal("mesa", _audio.Aberto);
        Assert.Equal(EstadoMicrofone.Aberto, _escuta.Estado);

        _escuta.Usar(false);
        Ate(() => _escuta.Estado == EstadoMicrofone.Fechado);
        Assert.Null(_audio.Aberto);
        Assert.Equal(0, _escuta.Som.Nivel);
    }

    [Fact]
    public void Fechar_o_programa_solta_o_microfone()
    {
        AudioFalso audio = new();

        using (EscutaMicrofone escuta = new(audio))
        {
            escuta.Usar(true);
            Ate(() => audio.Aberto is not null);
        }

        Assert.Null(audio.Aberto);
    }

    [Fact]
    public void O_escolhido_que_some_nao_e_trocado_e_volta_sozinho()
    {
        _escuta.Escolher("fone");
        _escuta.Usar(true);
        Ate(() => _audio.Aberto == "fone" && _escuta.Som.Nivel > 0);

        _audio.Desconectar("fone");
        Ate(() => _escuta.Estado == EstadoMicrofone.Ausente);
        Thread.Sleep(150);
        Assert.Null(_audio.Aberto);
        Assert.Equal(0, _escuta.Som.Nivel);

        _audio.Conectar("fone");
        Ate(() => _audio.Aberto == "fone" && _escuta.Estado == EstadoMicrofone.Aberto);
    }

    [Fact]
    public void Segue_o_padrao_do_Windows_quando_ele_muda()
    {
        _escuta.Usar(true);
        Ate(() => _audio.Aberto == "mesa");

        _audio.Padrao = "fone";
        Ate(() => _audio.Aberto == "fone");

        _audio.Padrao = null;
        Ate(() => _escuta.Estado == EstadoMicrofone.Ausente && _audio.Aberto is null);
    }

    [Fact]
    public void Troca_de_microfone_durante_o_uso()
    {
        _escuta.Usar(true);
        Ate(() => _audio.Aberto == "mesa");

        _escuta.Escolher("fone");
        Ate(() => _audio.Aberto == "fone");
        Assert.Equal(2, _audio.Aberturas);
    }

    [Theory]
    [InlineData(EstadoMicrofone.AcessoNegado)]
    [InlineData(EstadoMicrofone.Ocupado)]
    [InlineData(EstadoMicrofone.Falhou)]
    public void Impedido_diz_por_que_e_continua_tentando(EstadoMicrofone motivo)
    {
        _audio.Falha = motivo;
        _escuta.Usar(true);
        Ate(() => _escuta.Estado == motivo);

        _audio.Falha = null;
        Ate(() => _escuta.Estado == EstadoMicrofone.Aberto);
    }

    private static void Ate(Func<bool> condicao)
    {
        Assert.True(SpinWait.SpinUntil(() =>
        {
            Thread.Sleep(5);
            return condicao();
        }, 6000));
    }
}
