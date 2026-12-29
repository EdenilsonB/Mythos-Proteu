namespace Mythos.Proteu.App.Services.Audio;

/// <summary>
/// O tom de um instante da voz, só o bastante para dar um formato à boca. Não diz o que foi falado.
/// </summary>
public enum Tom
{
    /// <summary>Silêncio, ruído ou uma medida sem certeza.</summary>
    Incerto,

    A,

    /// <summary>E e I.</summary>
    E,

    O,
    U,

    /// <summary>S, F e CH.</summary>
    Chiado
}

/// <summary>
/// Tudo o que sai do microfone.
/// </summary>
/// <param name="Nivel">RMS, de 0 a 1.</param>
public readonly record struct Som(float Nivel, Tom Tom);
