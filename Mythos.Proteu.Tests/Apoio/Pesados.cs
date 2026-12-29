namespace Mythos.Proteu.Tests.Apoio;

/// <summary>
/// Testes que ocupam muito o processador ou as threads: rodam depois dos outros, um por vez, para não atrasar os que dependem do tempo.
/// </summary>
[CollectionDefinition(nameof(Pesados), DisableParallelization = true)]
public sealed class Pesados;
