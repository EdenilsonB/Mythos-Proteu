using Microsoft.Win32;
using Mythos.Proteu.Camera.Fonte;

namespace Mythos.Proteu.App.Services.Componente;

/// <summary>
/// Uma única chave, do CLSID do Proteu, em HKLM: o serviço de câmera não lê o registro do usuário. Só a leitura funciona sem
/// administrador.
/// </summary>
public sealed class RegistroWindows : IRegistroComponente
{
    private const string Classes = @"SOFTWARE\Classes\CLSID";
    private const string Chave = "{" + Ativador.Clsid + "}";
    private const string Servidor = "InprocServer32";

    public string? Ler()
    {
        using RegistryKey maquina = Abrir();
        using RegistryKey? servidor = maquina.OpenSubKey($@"{Classes}\{Chave}\{Servidor}");
        return servidor?.GetValue(null) as string;
    }

    public void Gravar(string arquivo)
    {
        using RegistryKey maquina = Abrir();
        using RegistryKey classe = maquina.CreateSubKey($@"{Classes}\{Chave}");
        classe.SetValue(null, "Mythos Proteu");
        using RegistryKey servidor = classe.CreateSubKey(Servidor);
        servidor.SetValue("ThreadingModel", "Both");

        // Por último: é o que faz o componente valer.
        servidor.SetValue(null, arquivo);
    }

    public void Apagar()
    {
        using RegistryKey maquina = Abrir();
        using RegistryKey? classes = maquina.OpenSubKey(Classes, writable: true);
        classes?.DeleteSubKeyTree(Chave, throwOnMissingSubKey: false);
    }

    private static RegistryKey Abrir()
    {
        return RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
    }
}
