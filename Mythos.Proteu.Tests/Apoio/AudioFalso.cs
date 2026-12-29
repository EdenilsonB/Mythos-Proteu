using Mythos.Proteu.App.Services.Audio;

namespace Mythos.Proteu.Tests.Apoio;

/// <summary>
/// No lugar dos microfones do Windows, que os testes nunca abrem.
/// </summary>
public sealed class AudioFalso : IFonteAudio
{
    private readonly Lock _vez = new();
    private readonly List<Microfone> _conectados = [new("mesa", "Microfone de mesa"), new("fone", "Fone")];
    private string? _padrao = "mesa";
    private string? _aberto;

    /// <summary>
    /// O id do que está aberto agora. Só pode haver um.
    /// </summary>
    public string? Aberto { get { lock (_vez) { return _aberto; } } }

    public int Aberturas { get; private set; }

    public float Nivel { get; set; }

    public Tom Tom { get; set; }

    public EstadoMicrofone? Falha { get; set; }

    public string? Padrao { get { lock (_vez) { return _padrao; } } set { lock (_vez) { _padrao = value; } } }

    public void Desconectar(string id)
    {
        lock (_vez)
        {
            _conectados.RemoveAll(microfone => microfone.Id == id);
        }
    }

    public void Conectar(string id)
    {
        lock (_vez)
        {
            _conectados.Add(new Microfone(id, id));
        }
    }

    public IReadOnlyList<Microfone> Listar()
    {
        lock (_vez)
        {
            return [.. _conectados];
        }
    }

    public string? IdPadrao() => Padrao;

    public IEscuta Abrir(string id)
    {
        lock (_vez)
        {
            if (Falha is { } falha)
            {
                throw new MicrofoneException(falha);
            }

            if (_conectados.All(microfone => microfone.Id != id))
            {
                throw new MicrofoneException(EstadoMicrofone.Ausente);
            }

            Assert.Null(_aberto);
            _aberto = id;
            Aberturas++;
            return new Escuta(this, id);
        }
    }

    private sealed class Escuta(AudioFalso dono, string id) : IEscuta
    {
        public Som? Ler()
        {
            lock (dono._vez)
            {
                return dono._conectados.Any(microfone => microfone.Id == id) ? new Som(dono.Nivel, dono.Tom)
                    : throw new MicrofoneException(EstadoMicrofone.Ausente);
            }
        }

        public void Dispose()
        {
            lock (dono._vez)
            {
                dono._aberto = null;
            }
        }
    }
}
