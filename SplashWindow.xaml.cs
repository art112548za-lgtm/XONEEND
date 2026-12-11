using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace XoneUncrownedKings;

public partial class SplashWindow : Window
{
    const double TrackWidth = 504;

    public static readonly DependencyProperty ProgressProperty =
        DependencyProperty.Register(nameof(Progress), typeof(double), typeof(SplashWindow), new PropertyMetadata(0.0, OnProgress));

    public double Progress
    {
        get => (double)GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    static void OnProgress(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var w = (SplashWindow)d;
        double v = Math.Clamp((double)e.NewValue, 0, 1);
        w.Fill.Width = TrackWidth * v;
        w.Pct.Text = $"{(int)Math.Round(v * 100)}%";
        w.Waves.Target = v;
    }

    public SplashWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => PlayIntro();
    }

    static TimeSpan Ms(double ms) => TimeSpan.FromMilliseconds(ms);

    void PlayIntro()
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        Opacity = 0;
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, Ms(350)));
        CardScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.94, 1, Ms(520)) { EasingFunction = ease });
        CardScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.94, 1, Ms(520)) { EasingFunction = ease });

        // crown: pop in, then pulse its glow
        Crown.Opacity = 0;
        Crown.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, Ms(350)) { BeginTime = Ms(200) });
        var back = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.6 };
        CrownScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.4, 1, Ms(800)) { BeginTime = Ms(200), EasingFunction = back });
        CrownScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.4, 1, Ms(800)) { BeginTime = Ms(200), EasingFunction = back });
        CrownGlow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.BlurRadiusProperty,
            new DoubleAnimation(10, 34, Ms(1100))
            {
                BeginTime = Ms(1000),
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            });

        // XONE letters rise one after another, then keep rippling like a wave
        var letters = new[] { L1, L2, L3, L4 };
        for (int i = 0; i < letters.Length; i++)
        {
            var intro = new TranslateTransform(0, 22);
            var bob = new TranslateTransform();
            var group = new TransformGroup();
            group.Children.Add(intro);
            group.Children.Add(bob);
            letters[i].RenderTransform = group;
            letters[i].Opacity = 0;

            var begin = Ms(650 + i * 120);
            letters[i].BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, Ms(350)) { BeginTime = begin });
            intro.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(22, 0, Ms(650)) { BeginTime = begin, EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.8 } });
            bob.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(0, -6, Ms(950))
                {
                    BeginTime = Ms(1700 + i * 160),
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                });
        }

        Sub.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 0.9, Ms(600)) { BeginTime = Ms(1300) });
    }

    /// <summary>Smoothly moves the bar and waves to <paramref name="fraction"/> (0..1) and shows a status line.</summary>
    public void SetProgress(double fraction, string status)
    {
        BeginAnimation(ProgressProperty,
            new DoubleAnimation(Math.Clamp(fraction, 0, 1), Ms(420)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });

        var fadeOut = new DoubleAnimation(0, Ms(120));
        fadeOut.Completed += (_, _) =>
        {
            Status.Text = status;
            Status.BeginAnimation(OpacityProperty, new DoubleAnimation(1, Ms(220)));
        };
        Status.BeginAnimation(OpacityProperty, fadeOut);
    }

    /// <summary>Fades the splash out with a soft zoom, then closes it.</summary>
    public Task CloseAsync()
    {
        var tcs = new TaskCompletionSource();
        var ease = new CubicEase { EasingMode = EasingMode.EaseIn };
        CardScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, 1.07, Ms(380)) { EasingFunction = ease });
        CardScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, 1.07, Ms(380)) { EasingFunction = ease });
        var fade = new DoubleAnimation(1, 0, Ms(380)) { EasingFunction = ease };
        fade.Completed += (_, _) =>
        {
            Close();
            tcs.TrySetResult();
        };
        BeginAnimation(OpacityProperty, fade);
        return tcs.Task;
    }
}
