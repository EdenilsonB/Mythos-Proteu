namespace Mythos.Proteu.App.Services.Audio;

/// <summary>
/// Os microfones do computador.
/// </summary>
public interface IFonteAudio
{
    /// <summary>
    /// Os que estão conectados. Listar não abre nenhum.
    /// </summary>
    IReadOnlyList<Microfone> Listar();

    /// <returns>Null se não houver nenhum.</returns>
    string? IdPadrao();

    /// <exception cref="MicrofoneException"/>
    IEscuta Abrir(string id);
}

/// <summary>
/// Um microfone aberto. Descartar o solta na hora.
/// </summary>
public interface IEscuta : IDisposable
{
    /// <returns>O volume e o tom do som que chegou desde a última leitura, ou null se não chegou nada.</returns>
    /// <exception cref="MicrofoneException"/>
    Som? Ler();
}

/// <param name="Id">Null para o padrão do Windows, qualquer que seja ele no momento.</param>
public sealed record Microfone(string? Id, string Nome);

public enum EstadoMicrofone
{
    /// <summary>Ninguém precisa dele agora.</summary>
    Fechado,

    Aberto,

    /// <summary>Não há nenhum, ou o escolhido está desconectado.</summary>
    Ausente,

    /// <summary>A privacidade do Windows não deixa.</summary>
    AcessoNegado,

    /// <summary>Outro programa o usa sozinho.</summary>
    Ocupado,

    Falhou
}

/// <summary>
/// O microfone não abriu ou deixou de funcionar.
/// </summary>
public sealed class MicrofoneException(EstadoMicrofone motivo) : Exception($"Microfone: {motivo}.")
{
    public EstadoMicrofone Motivo { get; } = motivo;
}
