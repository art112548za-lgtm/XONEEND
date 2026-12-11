using System.Windows;
using System.Windows.Controls;

namespace XoneUncrownedKings;

public partial class JunkTools : UserControl
{
    readonly List<JunkItem> _items = JunkScanner.Build();
    bool _busy;

    public JunkTools()
    {
        InitializeComponent();
        JunkList.ItemsSource = _items;
    }

    async void Scan_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) { Toast.Warn(Loc.T("toast_busy"), Loc.T("toast_busy_m")); return; }
        _busy = true;
        ScanBtn.IsEnabled = CleanBtn.IsEnabled = false;
        var toast = Toast.Busy(Loc.T("jt_title"), Loc.T("btn_scan") + "...");
        try
        {
            Logger.Info("Scanning junk files...");
            long total = 0;
            foreach (var it in _items)
            {
                if (it.IsRecycle) continue;
                var item = it;
                item.Size = await Task.Run(() => JunkScanner.Scan(item));
                total += item.Size;
            }
            Logger.Ok($"Scan finished: {total / 1048576.0:0.0} MB can be removed (Recycle Bin not counted).");
            toast.Done(Loc.T("jt_title"), string.Format(Loc.T("t_scan_done"), $"{total / 1048576.0:0.0}"));
        }
        catch (Exception ex) { Logger.Error("Scan: " + ex.Message); toast.Fail(Loc.T("jt_title"), ex.Message); }
        finally { _busy = false; ScanBtn.IsEnabled = CleanBtn.IsEnabled = true; }
    }

    async void Clean_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) { Toast.Warn(Loc.T("toast_busy"), Loc.T("toast_busy_m")); return; }
        var sel = _items.Where(i => i.IsSelected).ToList();
        if (sel.Count == 0) { Logger.Warn("Nothing selected to clean."); Toast.Warn(Loc.T("toast_nothing"), Loc.T("toast_nothing_m")); return; }
        _busy = true;
        ScanBtn.IsEnabled = CleanBtn.IsEnabled = false;
        var toast = Toast.Busy(Loc.T("jt_title"), Loc.T("btn_clean_sel") + "...");
        Engine.EnterBatch();
        try
        {
            Logger.Info($"Cleaning {sel.Count} categor{(sel.Count == 1 ? "y" : "ies")}...");
            long freed = await JunkScanner.CleanAsync(sel);
            foreach (var it in sel) if (!it.IsRecycle) it.Size = 0;
            Logger.Ok($"Clean finished: about {freed / 1048576.0:0.0} MB freed.");
            toast.Done(Loc.T("jt_title"), string.Format(Loc.T("t_clean_done"), $"{freed / 1048576.0:0.0}"));
        }
        catch (Exception ex) { Logger.Error("Clean: " + ex.Message); toast.Fail(Loc.T("jt_title"), ex.Message); }
        finally
        {
            Engine.ExitBatch();
            _busy = false;
            ScanBtn.IsEnabled = CleanBtn.IsEnabled = true;
        }
    }
}
