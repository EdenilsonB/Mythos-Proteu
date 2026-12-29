using System.Windows;
using System.Windows.Media;
using Mythos.Proteu.App.Avatar;

namespace Mythos.Proteu.App.Views;

/// <summary>
/// Barra do volume, com um risco no ponto em que a boca abre.
/// </summary>
public sealed class MedidorVolume : FrameworkElement
{
    private const double Espessura = 8;

    public static readonly DependencyProperty ValorProperty = DependencyProperty.Register(nameof(Valor), typeof(double),
        typeof(MedidorVolume), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>
    /// De 0 a 1.
    /// </summary>
    public double Valor
    {
        get => (double)GetValue(ValorProperty);
        set => SetValue(ValorProperty, value);
    }

    protected override void OnRender(DrawingContext desenho)
    {
        double topo = (ActualHeight - Espessura) / 2, risco = Math.Round(ActualWidth * BocaPorVolume.Abre);

        // Transparente, mas recebe o mouse: a dica aparece na área toda.
        desenho.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        Barra("Pincel.BordaHover", ActualWidth);
        Barra(Valor >= BocaPorVolume.Abre ? "Pincel.Sucesso" : "Pincel.Neutro", ActualWidth * Math.Clamp(Valor, 0, 1));
        desenho.DrawRectangle(Pincel("Pincel.Texto"), null, new Rect(risco, topo - 4, 2, Espessura + 8));

        void Barra(string cor, double largura)
        {
            if (largura >= 1)
            {
                desenho.DrawRoundedRectangle(Pincel(cor), null, new Rect(0, topo, largura, Espessura), Espessura / 2, Espessura / 2);
            }
        }
    }

    private Brush Pincel(string nome)
    {
        return (Brush)FindResource(nome);
    }
}
