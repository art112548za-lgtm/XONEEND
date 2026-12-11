using System.Windows;
using System.Windows.Controls;

namespace XoneUncrownedKings;

public partial class BoostPage : UserControl
{
    readonly BoostModel _model = new();

    public BoostPage()
    {
        InitializeComponent();
        DataContext = _model;
        IsVisibleChanged += (_, e) => { if (e.NewValue is true) _ = RefreshAsync(); };
    }

    async Task<int> RefreshAsync()
    {
        try
        {
            var counts = await Task.Run(Boost.GetRunningCounts);
            foreach (var a in _model.Apps)
                a.RunningCount = a.Procs.Sum(p => counts.TryGetValue(p, out var c) ? c : 0);

            var items = await Task.Run(StartupManager.Load);
            _model.Startup.Clear();
            foreach (var i in items) _model.Startup.Add(i);
            return _model.Apps.Count(a => a.IsRunning);
        }
        catch (Exception ex) { Logger.Error("Boost refresh: " + ex.Message); return 0; }
    }

    async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        int running = await RefreshAsync();
        Toast.Info(Loc.T("t_refreshed"), $"{running} · {Loc.T("app_running")}  /  {_model.Startup.Count} startup");
    }

    async void Close_Click(object sender, RoutedEventArgs e)
    {
        var sel = _model.Apps.Where(a => a.IsSelected && a.IsRunning).ToList();
        if (sel.Count == 0)
        {
            Logger.Warn("None of the selected apps are running.");
            Toast.Warn(Loc.T("t_none_running"));
            return;
        }
        var toast = Toast.Busy(Loc.T("boost_close_t"), $"{sel.Count} app(s)...");
        try
        {
            int n = await Task.Run(() => Boost.Close(sel));
            Logger.Ok($"Closed {n} process(es) from {sel.Count} app(s).");
            toast.Done(Loc.T("boost_close_t"), string.Format(Loc.T("t_closed"), n, sel.Count));
        }
        catch (Exception ex) { toast.Fail(Loc.T("boost_close_t"), ex.Message); }
        await Task.Delay(600);
        await RefreshAsync();
    }
}
