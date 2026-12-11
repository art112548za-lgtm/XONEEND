using System.Windows;
using System.Windows.Media;

namespace XoneUncrownedKings;

/// <summary>Soft monochrome particle network with drifting light, drawn at ~30 FPS.</summary>
public sealed class AnimatedBackground : FrameworkElement
{
    const int Count = 64;
    readonly double[] _x = new double[Count], _y = new double[Count];
    readonly double[] _vx = new double[Count], _vy = new double[Count], _r = new double[Count];
    readonly int[] _a = new int[Count];
    DateTime _last = DateTime.UtcNow;
    double _t;

    static readonly Brush[] Dots = new Brush[8];
    static readonly Pen[] Lines = new Pen[4];
    static readonly Brush Glow1, Glow2;

    static AnimatedBackground()
    {
        for (int i = 0; i < Dots.Length; i++)
        {
            var b = new SolidColorBrush(Color.FromArgb((byte)(25 + i * 22), 255, 255, 255));
            b.Freeze();
            Dots[i] = b;
        }
        for (int i = 0; i < Lines.Length; i++)
        {
            var pb = new SolidColorBrush(Color.FromArgb((byte)(14 + i * 14), 255, 255, 255));
            pb.Freeze();
            var pen = new Pen(pb, 1);
            pen.Freeze();
            Lines[i] = pen;
        }
        Glow1 = MakeGlow(0x24);
        Glow2 = MakeGlow(0x18);
    }

    static Brush MakeGlow(byte alpha)
    {
        var g = new RadialGradientBrush();
        g.GradientStops.Add(new GradientStop(Color.FromArgb(alpha, 255, 255, 255), 0));
        g.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1));
        g.Freeze();
        return g;
    }

    public bool Running { get; set; } = true;

    public AnimatedBackground()
    {
        IsHitTestVisible = false;
        var rnd = new Random(3);
        for (int i = 0; i < Count; i++)
        {
            _x[i] = rnd.NextDouble();
            _y[i] = rnd.NextDouble();
            _vx[i] = (rnd.NextDouble() - 0.5) * 0.024;
            _vy[i] = -(0.004 + rnd.NextDouble() * 0.018);
            _r[i] = 1.0 + rnd.NextDouble() * 1.8;
            _a[i] = rnd.Next(0, Dots.Length);
        }
        Loaded += (_, _) => CompositionTarget.Rendering += OnFrame;
        Unloaded += (_, _) => CompositionTarget.Rendering -= OnFrame;
    }

    void OnFrame(object? sender, EventArgs e)
    {
        if (!Running || !IsVisible) return;
        var now = DateTime.UtcNow;
        double dt = (now - _last).TotalSeconds;
        if (dt < 0.033) return;
        _last = now;
        if (dt > 0.25) dt = 0.033;
        _t += dt;
        for (int i = 0; i < Count; i++)
        {
            _x[i] += _vx[i] * dt;
            _y[i] += _vy[i] * dt;
            if (_x[i] < -0.05) _x[i] = 1.05; else if (_x[i] > 1.05) _x[i] = -0.05;
            if (_y[i] < -0.05) _y[i] = 1.05; else if (_y[i] > 1.05) _y[i] = -0.05;
        }
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 10 || h < 10) return;

        dc.DrawEllipse(Glow1, null, new Point(w * (0.30 + 0.18 * Math.Sin(_t * 0.11)), h * (0.35 + 0.18 * Math.Cos(_t * 0.09))), w * 0.45, h * 0.70);
        dc.DrawEllipse(Glow2, null, new Point(w * (0.75 + 0.15 * Math.Cos(_t * 0.08)), h * (0.65 + 0.20 * Math.Sin(_t * 0.13))), w * 0.40, h * 0.60);

        double maxD = Math.Max(w, h) * 0.13;
        double maxD2 = maxD * maxD;
        for (int i = 0; i < Count; i++)
        {
            for (int j = i + 1; j < Count; j++)
            {
                double dx = (_x[i] - _x[j]) * w, dy = (_y[i] - _y[j]) * h;
                double d2 = dx * dx + dy * dy;
                if (d2 < maxD2)
                {
                    int lv = Math.Clamp((int)(4 * (1 - d2 / maxD2)), 0, 3);
                    dc.DrawLine(Lines[lv], new Point(_x[i] * w, _y[i] * h), new Point(_x[j] * w, _y[j] * h));
                }
            }
        }
        for (int i = 0; i < Count; i++)
            dc.DrawEllipse(Dots[_a[i]], null, new Point(_x[i] * w, _y[i] * h), _r[i], _r[i]);
    }
}
