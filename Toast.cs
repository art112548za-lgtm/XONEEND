using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace XoneUncrownedKings;

public enum ToastKind { Success, Error, Warning, Info, Busy }

/// <summary>Pop-up notifications. Busy toasts show a spinner and later turn into a success / error result.</summary>
public static class Toast
{
    public static ToastHost? Host { get; set; }

    public static void Ok(string title, string? msg = null) => Show(ToastKind.Success, title, msg);
    public static void Err(string title, string? msg = null) => Show(ToastKind.Error, title, msg);
    public static void Warn(string title, string? msg = null) => Show(ToastKind.Warning, title, msg);
    public static void Info(string title, string? msg = null) => Show(ToastKind.Info, title, msg);

    static void Show(ToastKind kind, string title, string? msg) =>
        Run(() => Host?.Add(new ToastCard(kind, title, msg)));

    public static ToastHandle Busy(string title, string? msg = null)
    {
        var h = new ToastHandle();
        Run(() =>
        {
            if (Host == null) return;
            h.Card = new ToastCard(ToastKind.Busy, title, msg);
            Host.Add(h.Card);
        });
        return h;
    }

    internal static void Run(Action a)
    {
        var d = Application.Current?.Dispatcher;
        if (d == null) return;
        if (d.CheckAccess()) a(); else d.BeginInvoke(a);
    }
}

public sealed class ToastHandle
{
    internal ToastCard? Card;
    public void Update(string title, string? msg = null) => Toast.Run(() => Card?.SetText(title, msg));
    public void Done(string title, string? msg = null) => Toast.Run(() => Card?.Complete(ToastKind.Success, title, msg));
    public void Fail(string title, string? msg = null) => Toast.Run(() => Card?.Complete(ToastKind.Error, title, msg));
    public void Warn(string title, string? msg = null) => Toast.Run(() => Card?.Complete(ToastKind.Warning, title, msg));
    public void Info(string title, string? msg = null) => Toast.Run(() => Card?.Complete(ToastKind.Info, title, msg));
}

public sealed class ToastHost : StackPanel
{
    public ToastHost() { Toast.Host = this; }

    public void Add(ToastCard card)
    {
        Children.Insert(0, card);
        while (Children.Count > 5 && Children[Children.Count - 1] is ToastCard old) old.Dismiss(true);
        card.Intro();
    }
}

public sealed class ToastCard : Border
{
    static Brush B(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;
    static TimeSpan Ms(double ms) => TimeSpan.FromMilliseconds(ms);

    readonly TextBlock _title = new();
    readonly TextBlock _msg = new();
    readonly Grid _iconHost = new();
    readonly Border _bar = new();
    readonly TranslateTransform _slide = new();
    readonly ScaleTransform _iconScale = new(1, 1);
    readonly TranslateTransform _iconShake = new();
    readonly ScaleTransform _barScale = new(1, 1);
    ToastKind _kind;
    bool _gone;

    public ToastCard(ToastKind kind, string title, string? msg)
    {
        _kind = kind;
        Width = 340;
        Margin = new Thickness(0, 0, 0, 10);
        CornerRadius = new CornerRadius(14);
        Background = B("#F4101010");
        BorderBrush = B("#FF3A3A3A");
        BorderThickness = new Thickness(1);
        ClipToBounds = true;
        Cursor = Cursors.Hand;
        RenderTransform = _slide;
        Effect = new DropShadowEffect { Color = Colors.White, BlurRadius = 22, ShadowDepth = 0, Opacity = 0.10 };

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var row = new Grid { Margin = new Thickness(14, 12, 14, 8) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        _iconHost.Width = _iconHost.Height = 34;
        _iconHost.Margin = new Thickness(0, 0, 12, 0);
        _iconHost.VerticalAlignment = VerticalAlignment.Top;
        _iconHost.RenderTransformOrigin = new Point(0.5, 0.5);
        var tg = new TransformGroup();
        tg.Children.Add(_iconScale);
        tg.Children.Add(_iconShake);
        _iconHost.RenderTransform = tg;
        row.Children.Add(_iconHost);

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        _title.FontSize = 13; _title.FontWeight = FontWeights.SemiBold; _title.Foreground = B("#FFF2F2F2");
        _title.TextWrapping = TextWrapping.Wrap;
        _msg.FontSize = 11; _msg.Foreground = B("#FF9A9A9A"); _msg.TextWrapping = TextWrapping.Wrap;
        _msg.Margin = new Thickness(0, 2, 0, 0);
        text.Children.Add(_title);
        text.Children.Add(_msg);
        Grid.SetColumn(text, 1);
        row.Children.Add(text);
        root.Children.Add(row);

        _bar.Height = 2; _bar.CornerRadius = new CornerRadius(1);
        _bar.Background = B("#99FFFFFF");
        _bar.Margin = new Thickness(14, 0, 14, 10);
        _bar.RenderTransformOrigin = new Point(0, 0.5);
        _bar.RenderTransform = _barScale;
        _bar.Visibility = Visibility.Collapsed;
        Grid.SetRow(_bar, 1);
        root.Children.Add(_bar);

        Child = root;
        SetText(title, msg);
        BuildIcon(kind);
        MouseLeftButtonUp += (_, _) => Dismiss(false);
    }

    public void SetText(string title, string? msg)
    {
        _title.Text = title;
        _msg.Text = msg ?? "";
        _msg.Visibility = string.IsNullOrEmpty(msg) ? Visibility.Collapsed : Visibility.Visible;
    }

    void BuildIcon(ToastKind kind)
    {
        _iconHost.Children.Clear();
        var white = B("#FFF2F2F2");
        var glyphFont = new FontFamily("Segoe MDL2 Assets");

        if (kind == ToastKind.Busy)
        {
            var spin = new System.Windows.Shapes.Ellipse
            {
                Width = 28, Height = 28, Stroke = white, StrokeThickness = 2.5,
                StrokeDashArray = new DoubleCollection { 9, 26 },
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                RenderTransformOrigin = new Point(0.5, 0.5)
            };
            var rot = new RotateTransform();
            spin.RenderTransform = rot;
            rot.BeginAnimation(RotateTransform.AngleProperty,
                new DoubleAnimation(0, 360, Ms(900)) { RepeatBehavior = RepeatBehavior.Forever });
            _iconHost.Children.Add(spin);
            return;
        }

        string glyph = kind switch
        {
            ToastKind.Success => "\uE73E",
            ToastKind.Error => "\uE711",
            ToastKind.Warning => "\uE7BA",
            _ => "\uE946",
        };

        bool filled = kind == ToastKind.Success;
        var disc = new System.Windows.Shapes.Ellipse
        {
            Width = 34, Height = 34,
            Fill = filled ? white : Brushes.Transparent,
            Stroke = white,
            StrokeThickness = filled ? 0 : 2,
        };
        _iconHost.Children.Add(disc);
        _iconHost.Children.Add(new TextBlock
        {
            Text = glyph, FontFamily = glyphFont, FontSize = kind == ToastKind.Error ? 13 : 16,
            Foreground = filled ? B("#FF0A0A0A") : white,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        });

        if (kind == ToastKind.Success)
        {
            var ringScale = new ScaleTransform(1, 1);
            var ring = new System.Windows.Shapes.Ellipse
            {
                Width = 34, Height = 34, Stroke = white, StrokeThickness = 2, Opacity = 0.8,
                RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = ringScale, IsHitTestVisible = false
            };
            _iconHost.Children.Add(ring);
            var grow = new DoubleAnimation(1, 1.9, Ms(650)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            ringScale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
            ringScale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
            ring.BeginAnimation(OpacityProperty, new DoubleAnimation(0.8, 0, Ms(650)));
        }
    }

    void PopIcon()
    {
        var back = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.7 };
        _iconScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.3, 1, Ms(480)) { EasingFunction = back });
        _iconScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.3, 1, Ms(480)) { EasingFunction = back });

        if (_kind == ToastKind.Error)
        {
            var shake = new DoubleAnimationUsingKeyFrames();
            double[] xs = { 0, -6, 6, -5, 5, -3, 0 };
            for (int i = 0; i < xs.Length; i++)
                shake.KeyFrames.Add(new LinearDoubleKeyFrame(xs[i], KeyTime.FromTimeSpan(Ms(i * 60))));
            _iconShake.BeginAnimation(TranslateTransform.XProperty, shake);
        }
    }

    public void Intro()
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        Opacity = 0;
        _slide.X = 380;
        Measure(new Size(Width, double.PositiveInfinity));
        double h = DesiredSize.Height;
        Height = 0;
        var grow = new DoubleAnimation(0, h, Ms(240)) { EasingFunction = ease };
        grow.Completed += (_, _) => { BeginAnimation(HeightProperty, null); Height = double.NaN; };
        BeginAnimation(HeightProperty, grow);
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, Ms(260)));
        _slide.BeginAnimation(TranslateTransform.XProperty,
            new DoubleAnimation(380, 0, Ms(520)) { BeginTime = Ms(60), EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.45 } });
        PopIcon();
        if (_kind != ToastKind.Busy) StartCountdown();
    }

    /// <summary>Turns a busy toast into its final result.</summary>
    public void Complete(ToastKind kind, string title, string? msg)
    {
        if (_gone) return;
        _kind = kind;
        SetText(title, msg);
        BuildIcon(kind);
        PopIcon();
        BorderBrush = B(kind == ToastKind.Success ? "#FF8A8A8A" : kind == ToastKind.Info ? "#FF3A3A3A" : "#FFF2F2F2");
        StartCountdown();
    }

    void StartCountdown()
    {
        double seconds = _kind switch
        {
            ToastKind.Success => 3.8,
            ToastKind.Info => 3.4,
            ToastKind.Warning => 6.5,
            ToastKind.Error => 8.0,
            _ => 4.0,
        };
        _bar.Visibility = Visibility.Visible;
        var anim = new DoubleAnimation(1, 0, TimeSpan.FromSeconds(seconds));
        anim.Completed += (_, _) => Dismiss(false);
        _barScale.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
    }

    public void Dismiss(bool immediate)
    {
        if (_gone) return;
        _gone = true;
        _barScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        if (immediate) { Remove(); return; }

        double h = ActualHeight;
        var slide = new DoubleAnimation(_slide.X, 380, Ms(260)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } };
        slide.Completed += (_, _) =>
        {
            BeginAnimation(HeightProperty, null);
            Height = h;
            var shrink = new DoubleAnimation(h, 0, Ms(200));
            shrink.Completed += (_, _) => Remove();
            BeginAnimation(HeightProperty, shrink);
            BeginAnimation(MarginProperty, new ThicknessAnimation(Margin, new Thickness(0), Ms(200)));
        };
        _slide.BeginAnimation(TranslateTransform.XProperty, slide);
        BeginAnimation(OpacityProperty, new DoubleAnimation(Opacity, 0, Ms(260)));
    }

    void Remove() => (Parent as Panel)?.Children.Remove(this);
}
