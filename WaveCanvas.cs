using System.Windows;
using System.Windows.Media;

namespace XoneUncrownedKings;

/// <summary>Layered sine waves that rise from the bottom as <see cref="Target"/> goes from 0 to 1.</summary>
public sealed class WaveCanvas : FrameworkElement
{
    static readonly Brush[] Fills = new Brush[3];
    static readonly Pen[] Tops = new Pen[3];

    static WaveCanvas()
    {
        byte[] fa = { 0x16, 0x24, 0x34 };
        byte[] pa = { 0x30, 0x55, 0x90 };
        for (int i = 0; i < 3; i++)
        {
            var b = new SolidColorBrush(Color.FromArgb(fa[i], 255, 255, 255));
            b.Freeze();
            Fills[i] = b;
            var pb = new SolidColorBrush(Color.FromArgb(pa[i], 255, 255, 255));
            pb.Freeze();
            var pen = new Pen(pb, 1.4);
            pen.Freeze();
            Tops[i] = pen;
        }
    }

    public double Target { get; set; }
    double _level, _t;
    DateTime _last = DateTime.UtcNow;

    public WaveCanvas()
    {
        IsHitTestVisible = false;
        Loaded += (_, _) => CompositionTarget.Rendering += OnFrame;
        Unloaded += (_, _) => CompositionTarget.Rendering -= OnFrame;
    }

    void OnFrame(object? sender, EventArgs e)
    {
        var now = DateTime.UtcNow;
        double dt = Math.Min(0.05, (now - _last).TotalSeconds);
        _last = now;
        _t += dt;
        _level += (Target - _level) * Math.Min(1.0, dt * 2.5);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 10 || h < 10) return;

        for (int layer = 0; layer < 3; layer++)
        {
            double amp = 7 + layer * 5 + (1 - _level) * 5;
            double baseY = h * (1 - (0.08 + _level * 0.60)) + layer * 11;
            double wl = w * (0.62 + layer * 0.24);
            double phase = _t * (1.0 + layer * 0.55) * (layer % 2 == 0 ? 1 : -1);

            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                ctx.BeginFigure(new Point(0, h), true, true);
                bool first = true;
                for (double x = 0; x <= w + 6; x += 6)
                {
                    double y = baseY
                        + amp * Math.Sin(2 * Math.PI * x / wl + phase)
                        + amp * 0.35 * Math.Sin(2 * Math.PI * x / (wl * 0.43) - phase * 1.3);
                    ctx.LineTo(new Point(x, y), !first, false);
                    first = false;
                }
                ctx.LineTo(new Point(w + 6, h), false, false);
            }
            geo.Freeze();
            dc.DrawGeometry(Fills[layer], Tops[layer], geo);
        }
    }
}
