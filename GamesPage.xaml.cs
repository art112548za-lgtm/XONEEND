using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;

namespace XoneUncrownedKings;

public partial class GamesPage : UserControl
{
    readonly List<GameVm> _vms = new();
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    GameVm? _cur;
    bool _busy, _boosting;

    public GamesPage()
    {
        InitializeComponent();
        foreach (var g in GameManager.Games) _vms.Add(new GameVm(g));
        GameList.ItemsSource = _vms;

        var saved = AppState.Current.SelectedGame;
        Select(_vms.FirstOrDefault(v => v.Def.Id == saved) ?? _vms[0]);

        _timer.Tick += async (_, _) => await RefreshRunningAsync();
        IsVisibleChanged += async (_, e) =>
        {
            if (e.NewValue is true) { await RefreshRunningAsync(); _timer.Start(); }
            else _timer.Stop();
        };
    }

    void Select(GameVm vm)
    {
        foreach (var v in _vms) v.IsSelected = v == vm;
        _cur = vm;
        InfoCard.DataContext = vm;
        ModulesPage.DataContext = new TweakPageModel(() => vm.Name, () => Loc.T("gm_sub"), GameManager.ModulesFor(vm.Def));
        FiveMPanel.Visibility = vm.IsFiveM ? Visibility.Visible : Visibility.Collapsed;
        AppState.Current.SelectedGame = vm.Def.Id;
        AppState.Current.Save();
    }

    async Task RefreshRunningAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            var names = await Task.Run(GameManager.GetProcessNames);
            foreach (var v in _vms) v.IsRunning = names.Any(v.Def.Matches);
        }
        catch { }
        finally { _busy = false; }
    }

    void ResetList()
    {
        GameList.ItemsSource = null;
        GameList.ItemsSource = _vms;
    }

    void GameBtn_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is GameVm vm) Select(vm);
    }

    async void Boost_Click(object sender, RoutedEventArgs e)
    {
        if (_cur == null) return;
        if (_boosting) { Toast.Warn(Loc.T("toast_busy"), Loc.T("toast_busy_m")); return; }
        _boosting = true;
        var def = _cur.Def;
        string title = $"{Loc.T("gm_boost")} · {def.Name}";
        var toast = Toast.Busy(title, "...");
        try
        {
            var summary = await GameManager.BoostAsync(def);
            toast.Done(title, summary);
        }
        catch (Exception ex) { Logger.Error("Boost: " + ex.Message); toast.Fail(title, ex.Message); }
        finally { _boosting = false; }
    }

    void Launch_Click(object sender, RoutedEventArgs e)
    {
        if (_cur == null) return;
        if (GameManager.Launch(_cur.Def)) Toast.Ok(_cur.Name, string.Format(Loc.T("t_launching"), _cur.Name));
        else Toast.Err(_cur.Name, string.Format(Loc.T("t_launch_fail"), _cur.Name));
    }

    void CopyOpts_Click(object sender, RoutedEventArgs e)
    {
        if (_cur == null) return;
        try
        {
            Clipboard.SetText(_cur.Options);
            Logger.Ok("Copied: " + _cur.Options);
            Toast.Ok(Loc.T("gm_copy"), Loc.T("t_copied"));
        }
        catch (Exception ex) { Logger.Warn("Clipboard: " + ex.Message); Toast.Err(Loc.T("gm_copy"), ex.Message); }
    }

    void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (_cur == null || !_cur.IsCustom) return;
        var name = _cur.Name;
        if (!GameManager.RemoveCustom(_cur.Def))
        {
            Toast.Warn(name, Loc.T("gm_remove_blocked"));
            return;
        }
        _vms.Remove(_cur);
        ResetList();
        Select(_vms[0]);
        Toast.Info(string.Format(Loc.T("t_game_removed"), name));
    }

    void Add_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Game (*.exe)|*.exe" };
        if (dlg.ShowDialog() != true) return;
        var def = GameManager.AddCustom(dlg.FileName);
        if (def == null) { Toast.Warn(Path.GetFileNameWithoutExtension(dlg.FileName), Loc.T("gm_exists")); return; }
        var vm = new GameVm(def);
        _vms.Add(vm);
        ResetList();
        Select(vm);
        Toast.Ok(string.Format(Loc.T("t_game_added"), def.Name));
    }
}
