using System.Windows;
using System.Windows.Controls;

namespace XoneUncrownedKings;

public partial class HealthPage : UserControl
{
    List<HealthItem> _items = new();
    bool _busy;

    public HealthPage()
    {
        InitializeComponent();
        Loc.Changed += UpdateSummary;
        IsVisibleChanged += async (_, e) =>
        {
            if (e.NewValue is true && _items.Count == 0) await CheckAsync(true);
        };
    }

    void UpdateSummary()
    {
        if (_items.Count == 0) { SummaryText.Text = Loc.T("hc_none"); return; }
        int ok = _items.Count(i => i.IsOk), drift = _items.Count(i => i.IsDrift), unk = _items.Count - ok - drift;
        SummaryText.Text = string.Format(Loc.T("hc_summary"), ok, drift, unk);
    }

    async Task CheckAsync(bool silent)
    {
        if (_busy) return;
        _busy = true;
        CheckBtn.IsEnabled = FixBtn.IsEnabled = false;
        ToastHandle? toast = silent ? null : Toast.Busy(Loc.T("hc_checking"), "");
        try
        {
            if (!Catalog.All.Any(m => m.IsActive && !m.OneShot))
            {
                _items = new();
                ResultList.ItemsSource = _items;
                UpdateSummary();
                toast?.Info(Loc.T("hc_title"), Loc.T("hc_none"));
                return;
            }
            SummaryText.Text = Loc.T("hc_checking");
            _items = await HealthService.RunAsync((i, n, title) => toast?.Update(Loc.T("hc_checking"), $"{i}/{n}: {title}"));
            ResultList.ItemsSource = _items;
            UpdateSummary();

            int drift = _items.Count(i => i.IsDrift);
            if (drift == 0) toast?.Done(Loc.T("hc_title"), string.Format(Loc.T("hc_all_ok"), _items.Count));
            else toast?.Warn(Loc.T("hc_title"), string.Format(Loc.T("hc_drift"), drift));
            Logger.Info($"Health check: {_items.Count - drift} ok, {drift} reset.");
        }
        catch (Exception ex)
        {
            Logger.Error("Health check: " + ex.Message);
            toast?.Fail(Loc.T("hc_title"), ex.Message);
        }
        finally
        {
            _busy = false;
            CheckBtn.IsEnabled = FixBtn.IsEnabled = true;
        }
    }

    async void Check_Click(object sender, RoutedEventArgs e) => await CheckAsync(false);

    async void Fix_Click(object sender, RoutedEventArgs e)
    {
        var drifted = _items.Where(i => i.IsDrift).Select(i => i.Module).ToList();
        if (drifted.Count == 0) { Toast.Info(Loc.T("hc_title"), Loc.T("hc_nofix")); return; }
        await Engine.ApplyManyAsync(drifted, Loc.T("hc_fixing"));
        await CheckAsync(true);
    }

    async void Reapply_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not HealthItem item) return;
        await Engine.ApplyAsync(item.Module);
        await CheckAsync(true);
    }
}
