using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Animation;

namespace XoneUncrownedKings;

/// <summary>Attached property that animates a ProgressBar to its new value smoothly.</summary>
public static class Smooth
{
    public static readonly DependencyProperty ToProperty =
        DependencyProperty.RegisterAttached("To", typeof(double), typeof(Smooth), new PropertyMetadata(0.0, OnChanged));

    public static double GetTo(DependencyObject o) => (double)o.GetValue(ToProperty);
    public static void SetTo(DependencyObject o, double v) => o.SetValue(ToProperty, v);

    static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ProgressBar pb)
        {
            var a = new DoubleAnimation((double)e.NewValue, TimeSpan.FromMilliseconds(450))
            { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            pb.BeginAnimation(RangeBase.ValueProperty, a);
        }
    }
}
