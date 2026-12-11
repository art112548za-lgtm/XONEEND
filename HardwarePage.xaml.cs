using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace XoneUncrownedKings;

public partial class HardwarePage : UserControl
{
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(3) };
    bool _busy;

    public HardwarePage()
    {
        InitializeComponent();
        _timer.Tick += async (_, _) => await RefreshAsync();
        IsVisibleChanged += async (_, e) =>
        {
            if (e.NewValue is true) { await RefreshAsync(); _timer.Start(); }
            else _timer.Stop();
        };
    }

    async Task<bool> RefreshAsync()
    {
        if (_busy) return false;
        _busy = true;
        try
        {
            var data = await HardwareInfo.CollectAsync();
            Items.ItemsSource = data.Select(d => new HwItem(d.Key, d.Value)).ToList();
            return true;
        }
        catch (Exception ex) { Logger.Error("Hardware: " + ex.Message); return false; }
        finally { _busy = false; }
    }

    async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        if (await RefreshAsync()) Toast.Info(Loc.T("nav_hw"), Loc.T("t_refreshed"));
    }
}
