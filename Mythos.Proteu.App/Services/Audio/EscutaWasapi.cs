using System.Runtime.InteropServices;
using Mythos.Proteu.App.Interop;

namespace Mythos.Proteu.App.Services.Audio;

/// <summary>
/// Um microfone aberto. Do que chega, só saem o volume e o tom.
/// </summary>
internal sealed class EscutaWasapi : IEscuta
{
    // Em unidades de 100 ns: 200 ms, folgado para quem lê a cada 20.
    private const long Duracao = 2_000_000;

    private readonly IAudioClient _cliente;
    private readonly IAudioCaptureClient? _captura;
    private readonly MedidorSom? _medidor;
    private readonly int _bytesPorQuadro;

    public EscutaWasapi(IMMDevice dispositivo)
    {
        FonteWasapi.Conferir(dispositivo.Activate(typeof(IAudioClient).GUID, Wasapi.QualquerServidor, 0, out object cliente));
        _cliente = (IAudioClient)cliente;
        nint formato = 0;

        try
        {
            // O formato em que o Windows já mistura o som deste microfone.
            FonteWasapi.Conferir(_cliente.GetMixFormat(out formato));
            FormatoAudio f = LerFormato(formato);
            bool numeroDecimal = f.Etiqueta == FormatoAudio.Decimal || f.Subtipo == Wasapi.SubtipoDecimal;
            _bytesPorQuadro = f.BytesPorQuadro;

            if (!NivelSom.Conhece(f.Bits, numeroDecimal) || f.Canais == 0 || _bytesPorQuadro != f.Canais * f.Bits / 8 ||
                f.Amostras < 8000)
            {
                throw new MicrofoneException(EstadoMicrofone.Falhou);
            }

            _medidor = new MedidorSom(f.Bits, numeroDecimal, f.Canais, f.Amostras);
            FonteWasapi.Conferir(_cliente.Initialize(0, 0, Duracao, 0, formato, 0));
            FonteWasapi.Conferir(_cliente.GetService(typeof(IAudioCaptureClient).GUID, out object captura));
            _captura = (IAudioCaptureClient)captura;
            FonteWasapi.Conferir(_cliente.Start());
        }
        catch
        {
            Dispose();
            throw;
        }
        finally
        {
            Marshal.FreeCoTaskMem(formato);
        }
    }

    public unsafe Som? Ler()
    {
        FonteWasapi.Conferir(_captura!.GetNextPacketSize(out int proximo));

        while (proximo > 0)
        {
            FonteWasapi.Conferir(_captura.GetBuffer(out nint dados, out int quadros, out int sinais, out _, out _));

            if ((sinais & Wasapi.BlocoMudo) == 0)
            {
                _medidor!.Juntar(new ReadOnlySpan<byte>((void*)dados, quadros * _bytesPorQuadro));
            }
            else
            {
                _medidor!.JuntarSilencio(quadros);
            }

            FonteWasapi.Conferir(_captura.ReleaseBuffer(quadros));
            FonteWasapi.Conferir(_captura.GetNextPacketSize(out proximo));
        }

        return _medidor!.Ler();
    }

    public void Dispose()
    {
        _ = _cliente.Stop();
        _medidor?.Limpar();
        FonteWasapi.Soltar(_captura);
        FonteWasapi.Soltar(_cliente);
    }

    private static FormatoAudio LerFormato(nint formato)
    {
        if ((ushort)Marshal.ReadInt16(formato) == FormatoAudio.Estendido)
        {
            return Marshal.PtrToStructure<FormatoAudio>(formato);
        }

        // Os outros não têm a parte final: lê-la passaria do fim.
        return new FormatoAudio
        {
            Etiqueta = (ushort)Marshal.ReadInt16(formato),
            Canais = (ushort)Marshal.ReadInt16(formato, 2),
            Amostras = Marshal.ReadInt32(formato, 4),
            BytesPorQuadro = (ushort)Marshal.ReadInt16(formato, 12),
            Bits = (ushort)Marshal.ReadInt16(formato, 14)
        };
    }
}
