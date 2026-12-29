using System.Runtime.InteropServices;
using Mythos.Proteu.App.Interop;

namespace Mythos.Proteu.App.Services.Audio;

/// <summary>
/// Os microfones pelo áudio do próprio Windows (WASAPI), em modo compartilhado: não atrapalha a reunião.
/// </summary>
public sealed class FonteWasapi : IFonteAudio
{
    public IReadOnlyList<Microfone> Listar()
    {
        List<Microfone> microfones = [];
        IMMDeviceEnumerator dispositivos = Criar();
        IMMDeviceCollection? lista = null;

        try
        {
            Conferir(dispositivos.EnumAudioEndpoints(Wasapi.Captura, Wasapi.Ativo, out lista));
            Conferir(lista.GetCount(out int total));

            for (int i = 0; i < total; i++)
            {
                // Um que sumiu durante a lista fica de fora.
                if (lista.Item(i, out IMMDevice dispositivo) >= 0)
                {
                    if (dispositivo.GetId(out string id) >= 0)
                    {
                        microfones.Add(new Microfone(id, LerNome(dispositivo)));
                    }

                    Soltar(dispositivo);
                }
            }
        }
        finally
        {
            Soltar(lista);
            Soltar(dispositivos);
        }

        return microfones;
    }

    public string? IdPadrao()
    {
        IMMDeviceEnumerator dispositivos = Criar();
        IMMDevice? dispositivo = null;

        try
        {
            return dispositivos.GetDefaultAudioEndpoint(Wasapi.Captura, Wasapi.PapelPadrao, out dispositivo) >= 0 &&
                dispositivo.GetId(out string id) >= 0 ? id : null;
        }
        finally
        {
            Soltar(dispositivo);
            Soltar(dispositivos);
        }
    }

    public IEscuta Abrir(string id)
    {
        IMMDeviceEnumerator dispositivos = Criar();
        IMMDevice? dispositivo = null;

        try
        {
            Conferir(dispositivos.GetDevice(id, out dispositivo));
            Conferir(dispositivo.GetState(out int estado));

            // Desconectado, o Windows ainda o conhece pelo id.
            return estado == Wasapi.Ativo ? new EscutaWasapi(dispositivo) : throw new MicrofoneException(EstadoMicrofone.Ausente);
        }
        finally
        {
            Soltar(dispositivo);
            Soltar(dispositivos);
        }
    }

    internal static void Conferir(int hr)
    {
        if (hr < 0)
        {
            throw new MicrofoneException(hr switch
            {
                Wasapi.AcessoNegado => EstadoMicrofone.AcessoNegado,
                Wasapi.NaoEncontrado or Wasapi.Desconectado => EstadoMicrofone.Ausente,
                Wasapi.EmUsoExclusivo => EstadoMicrofone.Ocupado,
                _ => EstadoMicrofone.Falhou
            });
        }
    }

    internal static void Soltar(object? objeto)
    {
        if (objeto is not null)
        {
            Marshal.FinalReleaseComObject(objeto);
        }
    }

    private static IMMDeviceEnumerator Criar()
    {
        return (IMMDeviceEnumerator)new DispositivosAudio();
    }

    private static string LerNome(IMMDevice dispositivo)
    {
        const string semNome = "Microfone";

        if (dispositivo.OpenPropertyStore(0, out IPropertyStore propriedades) < 0)
        {
            return semNome;
        }

        try
        {
            if (propriedades.GetValue(in Wasapi.NomeAmigavel, out ValorAudio valor) < 0)
            {
                return semNome;
            }

            string? nome = valor.Tipo == ValorAudio.Texto ? Marshal.PtrToStringUni(valor.Valor) : null;
            _ = Wasapi.PropVariantClear(ref valor);
            return string.IsNullOrWhiteSpace(nome) ? semNome : nome;
        }
        finally
        {
            Soltar(propriedades);
        }
    }
}
