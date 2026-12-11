namespace XoneUncrownedKings;

/// <summary>System-tray icon (uses WinForms NotifyIcon; types are fully qualified to avoid clashes with WPF).</summary>
public sealed class TrayService : IDisposable
{
    System.Windows.Forms.NotifyIcon? _ni;

    public TrayService(Action show, Action exit)
    {
        try
        {
            var res = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico"));
            _ni = new System.Windows.Forms.NotifyIcon
            {
                Icon = res != null ? new System.Drawing.Icon(res.Stream) : System.Drawing.SystemIcons.Application,
                Text = "XONE UNCROWNED KINGS",
                Visible = false
            };
            var menu = new System.Windows.Forms.ContextMenuStrip();
            menu.Items.Add(Loc.T("tray_open"), null, (_, _) => show());
            menu.Items.Add(Loc.T("tray_exit"), null, (_, _) => exit());
            _ni.ContextMenuStrip = menu;
            _ni.MouseClick += (_, e) =>
            {
                if (e.Button == System.Windows.Forms.MouseButtons.Left) show();
            };
        }
        catch (Exception ex) { Logger.Warn("Tray icon unavailable: " + ex.Message); _ni = null; }
    }

    public bool Available => _ni != null;
    public void ShowIcon() { if (_ni != null) _ni.Visible = true; }
    public void HideIcon() { if (_ni != null) _ni.Visible = false; }

    public void Dispose()
    {
        if (_ni != null)
        {
            _ni.Visible = false;
            _ni.Dispose();
            _ni = null;
        }
    }
}
