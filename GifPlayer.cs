using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace XoneUncrownedKings;

/// <summary>Plays an animated GIF in an Image control (WPF only shows the first frame by itself).</summary>
public sealed class GifPlayer : IDisposable
{
    readonly Image _target;
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(50) };
    GifBitmapDecoder? _dec;
    RenderTargetBitmap? _canvas;
    double _scale = 1;
    int _index = -1;
    int _lastDisposal;

    public GifPlayer(Image target)
    {
        _target = target;
        _timer.Tick += (_, _) => Step();
    }

    public void LoadFile(string path) =>
        Init(new GifBitmapDecoder(new Uri(path), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad));

    public void LoadResource(string packUri)
    {
        var info = Application.GetResourceStream(new Uri(packUri))
                   ?? throw new InvalidOperationException("Resource not found: " + packUri);
        Init(new GifBitmapDecoder(info.Stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad));
    }

    static int Q(BitmapMetadata? m, string query, int fallback)
    {
        try
        {
            if (m != null && m.ContainsQuery(query)) return Convert.ToInt32(m.GetQuery(query));
        }
        catch { }
        return fallback;
    }

    void Init(GifBitmapDecoder dec)
    {
        if (dec.Frames.Count == 0) throw new InvalidOperationException("The GIF has no frames.");
        _dec = dec;
        BitmapMetadata? meta = null;
        try { meta = dec.Metadata; } catch { }
        int w = Q(meta, "/logscrdesc/Width", dec.Frames[0].PixelWidth);
        int h = Q(meta, "/logscrdesc/Height", dec.Frames[0].PixelHeight);
        if (w <= 0 || h <= 0) { w = dec.Frames[0].PixelWidth; h = dec.Frames[0].PixelHeight; }
        _scale = Math.Min(1.0, 800.0 / w);
        int cw = Math.Max(1, (int)Math.Round(w * _scale));
        int ch = Math.Max(1, (int)Math.Round(h * _scale));
        _canvas = new RenderTargetBitmap(cw, ch, 96, 96, PixelFormats.Pbgra32);
        _target.Source = _canvas;
        _index = -1;
        Step();                       // show the first frame immediately
        _timer.Stop();
    }

    void Step()
    {
        if (_dec == null || _canvas == null) return;
        int count = _dec.Frames.Count;

        if (_index >= 0 && _lastDisposal == 2) _canvas.Clear();   // "restore to background"
        _index = (_index + 1) % count;
        if (_index == 0) _canvas.Clear();                          // loop restarts from a clean canvas

        var frame = _dec.Frames[_index];
        var m = frame.Metadata as BitmapMetadata;
        int left = Q(m, "/imgdesc/Left", 0);
        int top = Q(m, "/imgdesc/Top", 0);
        int fw = Q(m, "/imgdesc/Width", frame.PixelWidth);
        int fh = Q(m, "/imgdesc/Height", frame.PixelHeight);
        int delay = Q(m, "/grctlext/Delay", 10);
        _lastDisposal = Q(m, "/grctlext/Disposal", 0);

        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
            dc.DrawImage(frame, new Rect(left * _scale, top * _scale, fw * _scale, fh * _scale));
        _canvas.Render(dv);

        int ms = delay <= 1 ? 100 : delay * 10;       // browsers treat 0/10 ms as 100 ms
        _timer.Interval = TimeSpan.FromMilliseconds(Math.Max(20, ms));
    }

    public void Play() { if (_dec != null && !_timer.IsEnabled) _timer.Start(); }
    public void Pause() => _timer.Stop();

    public void Dispose()
    {
        _timer.Stop();
        _target.Source = null;
        _dec = null;
        _canvas = null;
    }
}
