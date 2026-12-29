using System.Runtime.InteropServices;
using Mythos.Proteu.Camera.Fonte;
using Mythos.Proteu.Camera.Interop;

namespace Mythos.Proteu.App.Services.Camera;

/// <summary>
/// A câmera que os outros programas veem. Existe só enquanto este programa estiver aberto e só para este usuário.
/// </summary>
public interface ICameraVirtual
{
    /// <exception cref="CameraException">Com o texto para o usuário.</exception>
    Task LigarAsync();

    Task DesligarAsync();
}

/// <inheritdoc/>
public sealed class CameraVirtual : ICameraVirtual
{
    private const string Nome = "Mythos Proteu";
    private const string Clsid = "{" + Ativador.Clsid + "}";

    private const int AcessoNegado = unchecked((int)0x80070005);
    private const int ClasseNaoRegistrada = unchecked((int)0x80040154);

    // IMFVirtualCamera, depois dos 30 métodos de IMFAttributes.
    private const int MetodoStart = 36;
    private const int MetodoRemove = 38;
    private const int MetodoShutdown = 43;

    private readonly SemaphoreSlim _vez = new(1, 1);
    private nint _camera;
    private EventWaitHandle? _dona;

    [DllImport("mfsensorgroup", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int MFCreateVirtualCamera(int tipo, int duracao, int acesso, string nome, string fonte, nint categorias, int n,
        out nint camera);

    public Task LigarAsync()
    {
        // O Windows pode demorar alguns segundos para abrir o serviço de câmera.
        return NaVezAsync(Ligar);
    }

    public Task DesligarAsync()
    {
        return NaVezAsync(Desligar);
    }

    private async Task NaVezAsync(Action acao)
    {
        await _vez.WaitAsync().ConfigureAwait(false);

        try
        {
            await Task.Run(acao).ConfigureAwait(false);
        }
        finally
        {
            _vez.Release();
        }
    }

    private void Ligar()
    {
        if (_camera != 0)
        {
            return;
        }

        // Dois programas gravariam na mesma memória.
        _dona = new EventWaitHandle(false, EventResetMode.ManualReset, @"Local\MythosProteu.Camera", out bool primeira);
        int hr = primeira ? Mf.MFStartup(0x20070, 0) : 0;

        if (!primeira || hr < 0)
        {
            Soltar();
            throw new CameraException(primeira ? Explicar(hr) : "Outra janela do Proteu já ligou a câmera.");
        }

        // Câmera de programa, até ele fechar, só para este usuário.
        hr = MFCreateVirtualCamera(0, 0, 0, Nome, Clsid, 0, 0, out _camera);

        if (hr >= 0)
        {
            hr = Mf.Chamar(_camera, MetodoStart, (nint)0);
        }

        if (hr < 0)
        {
            Desligar();
            throw new CameraException(Explicar(hr));
        }
    }

    private void Desligar()
    {
        if (_dona is null)
        {
            return;
        }

        // Zero se o Windows não chegou a criá-la.
        if (_camera != 0)
        {
            Mf.Chamar(_camera, MetodoRemove);
            Mf.Chamar(_camera, MetodoShutdown);
            Mf.Soltar(ref _camera);
        }

        _ = Mf.MFShutdown();
        Soltar();
    }

    private void Soltar()
    {
        _dona?.Dispose();
        _dona = null;
    }

    private static string Explicar(int hr)
    {
        return hr switch
        {
            AcessoNegado => "O Windows não deixou ligar a câmera. Confira se o acesso à câmera está ligado em Configurações > " +
                "Privacidade e segurança > Câmera. Se estiver, remova e instale o componente de novo.",
            ClasseNaoRegistrada => "O Windows não achou o componente da câmera. Instale-o de novo.",
            _ => $"O Windows não conseguiu ligar a câmera (0x{hr:X8})."
        };
    }
}

/// <summary>
/// A mensagem é a que o usuário vê.
/// </summary>
public sealed class CameraException(string mensagem) : Exception(mensagem);
