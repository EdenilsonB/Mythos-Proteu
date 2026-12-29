namespace Mythos.Proteu.App.Avatar;

/// <summary>
/// Pisca sozinho, a intervalos ao acaso. De vez em quando, duas vezes seguidas.
/// </summary>
public sealed class Piscar(Random acaso)
{
    private const double ChanceDupla = 0.15;

    private static readonly Olhos[] Partes = [Olhos.Meio, Olhos.Quase, Olhos.Fechado, Olhos.Quase, Olhos.Meio];

    // Cada parte dura mais do que um quadro da câmera: nenhuma é pulada.
    private static readonly TimeSpan Parte = TimeSpan.FromMilliseconds(40);
    private static readonly TimeSpan EntreAsDuas = TimeSpan.FromMilliseconds(120);

    private TimeSpan? _proxima;
    private bool _segunda;

    public Olhos Em(TimeSpan agora)
    {
        TimeSpan passou = agora - (_proxima ?? TimeSpan.MinValue / 2);

        if (passou < TimeSpan.Zero)
        {
            return Olhos.Aberto;
        }

        if (passou < Parte * Partes.Length)
        {
            return Partes[(int)(passou / Parte)];
        }

        // Na primeira vez, ou depois de um tempo sem ser chamado, a que passou não conta.
        _segunda = !_segunda && passou < TimeSpan.FromSeconds(1) && acaso.NextDouble() < ChanceDupla;
        _proxima = agora + (_segunda ? EntreAsDuas : TimeSpan.FromSeconds(2 + acaso.NextDouble() * 4));
        return Olhos.Aberto;
    }
}
