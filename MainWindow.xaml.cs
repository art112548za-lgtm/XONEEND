using System.Collections.Specialized;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;

namespace XoneUncrownedKings;

public partial class MainWindow : Window
{
    readonly MainViewModel _vm = new();
    readonly SystemMonitor _monitor = new();
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly Dictionary<string, FrameworkElement> _pages;
    readonly List<double> _cpuHist = new();
    readonly List<double> _ramHist = new();
    readonly TrayService _tray;
    readonly bool _startMinimized;

    static readonly Dictionary<string, string> NavKeys = new()
    {
        ["Dashboard"] = "nav_dashboard", ["PcTweaks"] = "nav_pc", ["Network"] = "nav_net",
        ["SystemTools"] = "nav_sys", ["Games"] = "nav_games", ["Boost"] = "nav_boost",
        ["Profiles"] = "nav_profiles", ["Report"] = "nav_report", ["Hardware"] = "nav_hw", ["Health"] = "nav_health",
        ["Settings"] = "nav_settings",
    };

    GifPlayer? _heroGif;
    Brush? _heroDefaultBrush;
    HashSet<int> _seenGames = new();
    int _tick;
    bool _sampling, _busy, _gameOn, _gameChecking;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _vm;
        _heroDefaultBrush = HeroArt.Background;

        PagePcTweaks.DataContext = new TweakPageModel("nav_pc", "pc_sub", Catalog.PcTweaks);
        PageNetwork.DataContext = new TweakPageModel("nav_net", "net_sub", Catalog.Network);
        PageSystemToolsTweaks.DataContext = new TweakPageModel("nav_sys", "sys_sub", Catalog.SystemTools);

        _pages = new Dictionary<string, FrameworkElement>
        {
            ["Dashboard"] = PageDashboard,
            ["PcTweaks"] = PagePcTweaks,
            ["Network"] = PageNetwork,
            ["SystemTools"] = PageSystemTools,
            ["Games"] = PageGames,
            ["Boost"] = PageBoost,
            ["Profiles"] = PageProfiles,
            ["Report"] = PageReport,
            ["Hardware"] = PageHardware,
            ["Health"] = PageHealth,
            ["Settings"] = PageSettings,
        };

        LogList.ItemsSource = Logger.Entries;
        ((INotifyCollectionChanged)Logger.Entries).CollectionChanged += (_, _) =>
        {
            if (LogList.Items.Count > 0) LogList.ScrollIntoView(LogList.Items[LogList.Items.Count - 1]);
        };

        var st = AppState.Current;
        RestorePointToggle.IsChecked = st.RestorePointEnabled;
        GameWatcherToggle.IsChecked = st.GameWatcher;
        AutoProfileToggle.IsChecked = st.AutoGameProfile;
        TrayToggle.IsChecked = st.MinimizeToTray;
        SplashToggle.IsChecked = st.ShowSplash;
        StartToggle.IsChecked = st.StartWithWindows;
        Engine.Changed += _vm.Refresh;

        _startMinimized = Environment.GetCommandLineArgs().Any(a => a == "--minimized");
        _tray = new TrayService(ShowFromTray, ExitApp);

        Logger.Info($"engine ready · {Catalog.All.Count()} modules loaded");
        if (!Sys.IsAdmin()) Logger.Warn("not running as administrator; most tweaks will fail.");

        ApplyBackground();
        StateChanged += (_, _) => UpdateParticles();
        IsVisibleChanged += (_, _) => UpdateParticles();

        Loaded += (_, _) =>
        {
            RootBorder.BeginAnimation(OpacityProperty,
                new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(380)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            if (_startMinimized && _tray.Available) { Hide(); _tray.ShowIcon(); }
            ApplyHero();
            _ = StartupHealthAsync();
        };

        _timer.Tick += Timer_Tick;
        _timer.Start();
        _ = _monitor.PingAsync();
    }

    protected override void OnClosed(EventArgs e)
    {
        _tray.Dispose();
        base.OnClosed(e);
    }

    // ---------------- window / tray ----------------

    void Drag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    void Min_Click(object sender, RoutedEventArgs e)
    {
        if (AppState.Current.MinimizeToTray && _tray.Available)
        {
            Hide();
            _tray.ShowIcon();
        }
        else WindowState = WindowState.Minimized;
    }

    void Close_Click(object sender, RoutedEventArgs e) => Close();

    void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
        _tray.HideIcon();
        UpdateParticles();
    }

    void ExitApp()
    {
        _tray.Dispose();
        Application.Current.Shutdown();
    }

    // ---------------- background ----------------

    void UpdateParticles()
    {
        Particles.Running = AppState.Current.BackgroundMode == "particles"
                            && IsVisible && WindowState != WindowState.Minimized;
        UpdateHeroPlayback();
    }

    void ApplyBackground()
    {
        var st = AppState.Current;
        Particles.Visibility = st.BackgroundMode == "particles" ? Visibility.Visible : Visibility.Collapsed;
        UpdateParticles();

        if (st.BackgroundMode == "video")
        {
            if (File.Exists(st.BackgroundVideo))
            {
                try
                {
                    BgVideo.Source = new Uri(st.BackgroundVideo);
                    BgVideo.Visibility = Visibility.Visible;
                    BgVideo.Play();
                    return;
                }
                catch (Exception ex) { Logger.Warn("Background video: " + ex.Message); }
            }
            else Logger.Warn("Choose a background video first (Settings > Choose video...).");
        }
        try { BgVideo.Stop(); } catch { }
        BgVideo.Source = null;
        BgVideo.Visibility = Visibility.Collapsed;
    }

    void BgVideo_MediaEnded(object sender, RoutedEventArgs e)
    {
        BgVideo.Position = TimeSpan.Zero;
        BgVideo.Play();
    }

    void BgVideo_MediaFailed(object sender, ExceptionRoutedEventArgs e)
    {
        Logger.Warn("Background video could not be played: " + e.ErrorException?.Message);
        BgVideo.Visibility = Visibility.Collapsed;
    }

    // ---------------- dashboard banner (animated GIF / video / static) ----------------

    bool HeroShouldPlay => IsVisible && WindowState != WindowState.Minimized && PageDashboard.Visibility == Visibility.Visible;

    void UpdateHeroPlayback()
    {
        bool play = HeroShouldPlay;
        try
        {
            if (_heroGif != null) { if (play) _heroGif.Play(); else _heroGif.Pause(); }
            if (HeroVideo.Visibility == Visibility.Visible && HeroVideo.Source != null)
            {
                if (play) HeroVideo.Play(); else HeroVideo.Pause();
            }
        }
        catch { }
    }

    void StopHero()
    {
        _heroGif?.Dispose();
        _heroGif = null;
        HeroGif.Visibility = Visibility.Collapsed;
        try { HeroVideo.Stop(); } catch { }
        HeroVideo.Source = null;
        HeroVideo.Visibility = Visibility.Collapsed;
    }

    bool ApplyHero()
    {
        StopHero();
        var st = AppState.Current;
        HeroArt.Background = _heroDefaultBrush;
        try
        {
            if (st.HeroMode == "static") return true;

            if (st.HeroMode == "custom" && File.Exists(st.HeroMedia))
            {
                if (System.IO.Path.GetExtension(st.HeroMedia).Equals(".gif", StringComparison.OrdinalIgnoreCase))
                {
                    _heroGif = new GifPlayer(HeroGif);
                    _heroGif.LoadFile(st.HeroMedia);
                    HeroGif.Visibility = Visibility.Visible;
                }
                else
                {
                    HeroVideo.Source = new Uri(st.HeroMedia);
                    HeroVideo.Visibility = Visibility.Visible;
                    HeroVideo.Play();
                }
            }
            else
            {
                _heroGif = new GifPlayer(HeroGif);
                _heroGif.LoadResource("pack://application:,,,/Assets/hero.gif");
                HeroGif.Visibility = Visibility.Visible;
            }
            HeroArt.Background = Brushes.Transparent;
            UpdateHeroPlayback();
            return true;
        }
        catch (Exception ex)
        {
            Logger.Warn("Banner animation: " + ex.Message);
            StopHero();
            HeroArt.Background = _heroDefaultBrush;
            return false;
        }
    }

    void HeroVideo_MediaEnded(object sender, RoutedEventArgs e)
    {
        HeroVideo.Position = TimeSpan.Zero;
        HeroVideo.Play();
    }

    void HeroVideo_MediaFailed(object sender, ExceptionRoutedEventArgs e)
    {
        Logger.Warn("Banner video could not be played: " + e.ErrorException?.Message);
        Toast.Err(Loc.T("set_hero_t"), Loc.T("t_hero_fail"));
        AppState.Current.HeroMode = "default";
        AppState.Current.Save();
        ApplyHero();
    }

    async void ChooseHero_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Banner (GIF / MP4 / WMV / AVI / MOV)|*.gif;*.mp4;*.wmv;*.avi;*.mov|All files|*.*" };
        if (dlg.ShowDialog() != true) return;

        var src = dlg.FileName;
        var ext = System.IO.Path.GetExtension(src).ToLowerInvariant();
        long limit = ext == ".gif" ? 40L << 20 : 300L << 20;
        if (new FileInfo(src).Length > limit)
        {
            Toast.Warn(Loc.T("set_hero_t"), string.Format(Loc.T("t_hero_big"), limit >> 20));
            return;
        }

        string title = Loc.T("set_hero_t");
        var toast = Toast.Busy(title, System.IO.Path.GetFileName(src));
        try
        {
            StopHero();   // release the old file before replacing it
            var dir = System.IO.Path.Combine(Logger.DataDir, "hero");
            Directory.CreateDirectory(dir);
            var dest = System.IO.Path.Combine(dir, "hero_" + DateTime.Now.Ticks + ext);
            await Task.Run(() =>
            {
                foreach (var f in Directory.GetFiles(dir)) { try { File.Delete(f); } catch { } }
                File.Copy(src, dest, true);
            });

            AppState.Current.HeroMode = "custom";
            AppState.Current.HeroMedia = dest;
            AppState.Current.Save();
            if (ApplyHero())
            {
                Logger.Ok("Banner animation set: " + System.IO.Path.GetFileName(src));
                toast.Done(title, Loc.T("t_hero_set"));
            }
            else
            {
                AppState.Current.HeroMode = "default";
                AppState.Current.Save();
                ApplyHero();
                toast.Fail(title, Loc.T("t_hero_fail"));
            }
        }
        catch (Exception ex)
        {
            Logger.Error("Banner animation: " + ex.Message);
            toast.Fail(title, ex.Message);
            ApplyHero();
        }
    }

    void HeroMode_Click(object sender, RoutedEventArgs e)
    {
        var mode = (string)((FrameworkElement)sender).Tag;
        AppState.Current.HeroMode = mode;
        AppState.Current.Save();
        ApplyHero();
        Toast.Info(Loc.T("set_hero_t"), Loc.T(mode == "static" ? "btn_hero_static" : "btn_hero_anim"));
    }

    // ---------------- navigation ----------------

    void Nav_Click(object sender, RoutedEventArgs e)
    {
        var rb = (RadioButton)sender;
        Navigate(rb.Name.Substring(3));
    }

    void Navigate(string key)
    {
        foreach (var kv in _pages)
            if (kv.Key != key) kv.Value.Visibility = Visibility.Collapsed;

        var page = _pages[key];
        var slide = new TranslateTransform(0, 14);
        page.RenderTransform = slide;
        page.Opacity = 0;
        page.Visibility = Visibility.Visible;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
        slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(300)) { EasingFunction = ease });

        _vm.SetPage(NavKeys[key]);
        UpdateHeroPlayback();
    }

    // ---------------- timer: monitor + game watcher ----------------

    async void Timer_Tick(object? sender, EventArgs e)
    {
        _tick++;
        if (_tick % 3 == 0 && !_gameChecking) _ = CheckGameAsync();
        if (_tick % 3 == 1) _ = GameManager.CheckAsync();

        if (_sampling) return;
        if (!IsVisible || WindowState == WindowState.Minimized) return;
        _sampling = true;
        try
        {
            if (_tick % 5 == 0) _ = _monitor.PingAsync();
            var snap = await Task.Run(_monitor.Sample);
            _vm.Apply(snap);
            Push(_cpuHist, snap.Cpu);
            Push(_ramHist, snap.RamPct);
            UpdateChart();
        }
        catch { }
        finally { _sampling = false; }
    }

    async Task CheckGameAsync()
    {
        _gameChecking = true;
        try
        {
            bool running = await Task.Run(GameTools.IsGameRunning);
            var st = AppState.Current;
            if (running)
            {
                if (!_gameOn)
                {
                    _gameOn = true;
                    _seenGames = new HashSet<int>();
                    Logger.Ok("Game detected (FiveM / GTA V).");
                    if (st.AutoGameProfile)
                    {
                        var defaults = Boost.Apps.Where(a => a.DefaultChecked).ToList();
                        int closed = await Task.Run(() => Boost.Close(defaults));
                        var ram = await Task.Run(Sys.ClearRam);
                        Logger.Ok($"Auto game profile: closed {closed} process(es), ~{ram.Item2:0} MB RAM made available.");
                    }
                }
                if (st.GameWatcher)
                {
                    var seen = _seenGames;
                    await Task.Run(() => GameTools.BoostRunningGames(seen));
                }
            }
            else if (_gameOn)
            {
                _gameOn = false;
                Logger.Info("Game closed.");
            }
        }
        catch { }
        finally { _gameChecking = false; }
    }

    static void Push(List<double> list, double v)
    {
        list.Add(v);
        if (list.Count > 90) list.RemoveAt(0);
    }

    void Chart_SizeChanged(object sender, SizeChangedEventArgs e) => UpdateChart();

    void UpdateChart()
    {
        double w = Chart.ActualWidth, h = Chart.ActualHeight;
        if (w < 10 || h < 10) return;
        CpuLine.Points = BuildPoints(_cpuHist, w, h);
        MemLine.Points = BuildPoints(_ramHist, w, h);
    }

    static PointCollection BuildPoints(List<double> data, double w, double h)
    {
        var pc = new PointCollection();
        double step = w / 89.0;
        int offset = 90 - data.Count;
        for (int i = 0; i < data.Count; i++)
            pc.Add(new Point((offset + i) * step, h - 2 - Math.Clamp(data[i], 0, 100) / 100.0 * (h - 4)));
        return pc;
    }

    // ---------------- quick actions ----------------

    async Task StartupHealthAsync()
    {
        try
        {
            await Task.Delay(4500);
            if (!Catalog.All.Any(m => m.IsActive && !m.OneShot)) return;
            var res = await HealthService.RunAsync();
            int drift = res.Count(r => r.IsDrift);
            if (drift > 0)
            {
                Logger.Warn($"Health check: {drift} active setting(s) were reset.");
                Toast.Warn(Loc.T("hc_startup_t"), string.Format(Loc.T("hc_startup_m"), drift));
            }
            else Logger.Ok($"Health check: all {res.Count} active settings are still in place.");
        }
        catch (Exception ex) { Logger.Warn("Health check: " + ex.Message); }
    }

    async void Quick_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) { Toast.Warn(Loc.T("toast_busy"), Loc.T("toast_busy_m")); return; }
        _busy = true;
        Engine.EnterBatch();
        try
        {
            switch ((string)((FrameworkElement)sender).Tag)
            {
                case "OptimizeAll":
                {
                    Logger.Info("Optimize All: applying recommended modules...");
                    await Engine.ApplyManyAsync(Catalog.All.Where(m => m.InOptimizeAll), Loc.T("qa_optimize"));
                    Logger.Ok("Optimize All finished.");
                    break;
                }
                case "GameBoost":
                {
                    string title = Loc.T("qa_game");
                    var toast = Toast.Busy(title, "...");
                    try
                    {
                        Logger.Info("Game Boost: starting...");
                        try
                        {
                            using var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\GameBar", true);
                            k.SetValue("AutoGameModeEnabled", 1, RegistryValueKind.DWord);
                            k.SetValue("AllowAutoGameMode", 1, RegistryValueKind.DWord);
                            Logger.Ok("Windows Game Mode enabled.");
                        }
                        catch (Exception ex) { Logger.Warn("Game Mode: " + ex.Message); }
                        var defaults = Boost.Apps.Where(a => a.DefaultChecked).ToList();
                        int closed = await Task.Run(() => Boost.Close(defaults));
                        Logger.Ok($"Closed {closed} background process(es).");
                        var ram = await Task.Run(Sys.ClearRam);
                        Logger.Ok($"RAM trimmed: {ram.Item1} processes, ~{ram.Item2:0} MB made available.");
                        int boosted = await Task.Run(() => GameTools.BoostRunningGames(null));
                        Logger.Info(boosted > 0 ? $"{boosted} game process(es) set to High priority." : "No running game found (start FiveM/GTA V, then press Game Boost again).");
                        toast.Done(title, string.Format(Loc.T("t_gb_m"), closed, ram.Item2.ToString("0"), boosted));
                    }
                    catch (Exception ex) { Logger.Error("Game Boost: " + ex.Message); toast.Fail(title, ex.Message); }
                    break;
                }
                case "NetBoost":
                {
                    Logger.Info("Net Boost: applying network modules and flushing DNS...");
                    await Engine.ApplyManyAsync(Catalog.Network, Loc.T("qa_net"));
                    await FlushDns();
                    break;
                }
                case "FiveMBoost":
                {
                    Logger.Info("FiveM Boost: applying FiveM priority and fullscreen modules...");
                    await Engine.ApplyManyAsync(Catalog.FiveM.Where(m => m.InOptimizeAll), Loc.T("qa_fivem"));
                    break;
                }
                case "CleanJunk":
                {
                    await Engine.ApplyAsync(Catalog.SystemTools.First(m => m.Id == "sys.clean"));
                    break;
                }
                case "ClearRam":
                {
                    string title = Loc.T("qa_ram");
                    var toast = Toast.Busy(title, "...");
                    try
                    {
                        Logger.Info("Trimming process working sets...");
                        var r = await Task.Run(Sys.ClearRam);
                        Logger.Ok($"Trimmed {r.Item1} processes; ~{r.Item2:0} MB made available.");
                        toast.Done(title, string.Format(Loc.T("t_ram_m"), r.Item1, r.Item2.ToString("0")));
                    }
                    catch (Exception ex) { toast.Fail(title, ex.Message); }
                    break;
                }
                case "PingTest":
                {
                    string title = Loc.T("qa_ping");
                    var toast = Toast.Busy(title, "1.1.1.1 · 8.8.8.8 · google.com");
                    try
                    {
                        Logger.Info("Ping test: 4 packets each to 1.1.1.1, 8.8.8.8 and google.com...");
                        var summary = await Sys.PingTestAsync();
                        toast.Done(title, summary);
                    }
                    catch (Exception ex) { toast.Fail(title, ex.Message); }
                    break;
                }
                case "FlushDns":
                {
                    if (await FlushDns()) Toast.Ok(Loc.T("qa_dns"), Loc.T("t_dns_ok"));
                    else Toast.Err(Loc.T("qa_dns"), Loc.T("t_dns_fail"));
                    break;
                }
            }
        }
        finally
        {
            Engine.ExitBatch();
            _busy = false;
        }
    }

    static async Task<bool> FlushDns()
    {
        try
        {
            var r = await Sys.RunAsync("ipconfig.exe", "/flushdns");
            if (r.Code == 0) { Logger.Ok("DNS cache flushed."); return true; }
            Logger.Error("Flush DNS failed: " + r.Output.Trim());
            return false;
        }
        catch (Exception ex) { Logger.Error("Flush DNS: " + ex.Message); return false; }
    }

    // ---------------- settings ----------------

    void Lang_Click(object sender, RoutedEventArgs e)
    {
        var lang = (string)((FrameworkElement)sender).Tag;
        Loc.I.SetLanguage(lang);
        Toast.Ok(Loc.T("set_lang_t"), lang == "th" ? "ไทย" : "English");
    }

    void Bg_Click(object sender, RoutedEventArgs e)
    {
        var mode = (string)((FrameworkElement)sender).Tag;
        AppState.Current.BackgroundMode = mode;
        AppState.Current.Save();
        ApplyBackground();
        Toast.Info(Loc.T("set_bg_t"), Loc.T(mode switch { "particles" => "bg_particles", "video" => "bg_video", _ => "bg_off" }));
    }

    void ChooseVideo_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Video|*.mp4;*.wmv;*.avi;*.mov|All files|*.*" };
        if (dlg.ShowDialog() != true) return;
        AppState.Current.BackgroundVideo = dlg.FileName;
        AppState.Current.BackgroundMode = "video";
        AppState.Current.Save();
        ApplyBackground();
        Logger.Ok("Background video set: " + System.IO.Path.GetFileName(dlg.FileName));
        Toast.Ok(Loc.T("set_bg_t"), Loc.T("t_video_ok") + " · " + System.IO.Path.GetFileName(dlg.FileName));
    }

    void RestorePoint_Click(object sender, RoutedEventArgs e)
    {
        AppState.Current.RestorePointEnabled = RestorePointToggle.IsChecked == true;
        AppState.Current.Save();
        Logger.Info("set_rp_t: " + (AppState.Current.RestorePointEnabled ? "ON" : "OFF"));
        Toast.Info(Loc.T("set_rp_t"), Loc.T(AppState.Current.RestorePointEnabled ? "t_on" : "t_off"));
    }

    void GameWatcher_Click(object sender, RoutedEventArgs e)
    {
        AppState.Current.GameWatcher = GameWatcherToggle.IsChecked == true;
        AppState.Current.Save();
        Logger.Info("set_gw_t: " + (AppState.Current.GameWatcher ? "ON" : "OFF"));
        Toast.Info(Loc.T("set_gw_t"), Loc.T(AppState.Current.GameWatcher ? "t_on" : "t_off"));
    }

    void AutoProfile_Click(object sender, RoutedEventArgs e)
    {
        AppState.Current.AutoGameProfile = AutoProfileToggle.IsChecked == true;
        AppState.Current.Save();
        Logger.Info("set_agp_t: " + (AppState.Current.AutoGameProfile ? "ON" : "OFF"));
        Toast.Info(Loc.T("set_agp_t"), Loc.T(AppState.Current.AutoGameProfile ? "t_on" : "t_off"));
    }

    void Tray_Click(object sender, RoutedEventArgs e)
    {
        AppState.Current.MinimizeToTray = TrayToggle.IsChecked == true;
        AppState.Current.Save();
        Logger.Info("set_tray_t: " + (AppState.Current.MinimizeToTray ? "ON" : "OFF"));
        Toast.Info(Loc.T("set_tray_t"), Loc.T(AppState.Current.MinimizeToTray ? "t_on" : "t_off"));
    }

    void Splash_Click(object sender, RoutedEventArgs e)
    {
        AppState.Current.ShowSplash = SplashToggle.IsChecked == true;
        AppState.Current.Save();
        Logger.Info("set_splash_t: " + (AppState.Current.ShowSplash ? "ON" : "OFF"));
        Toast.Info(Loc.T("set_splash_t"), Loc.T(AppState.Current.ShowSplash ? "t_on" : "t_off"));
    }

    async void StartWin_Click(object sender, RoutedEventArgs e)
    {
        bool want = StartToggle.IsChecked == true;
        bool ok = await StartupTask.SetAsync(want);
        if (ok)
        {
            AppState.Current.StartWithWindows = want;
            AppState.Current.Save();
            Logger.Ok("Start with Windows: " + (want ? "ON" : "OFF"));
            Toast.Ok(Loc.T("set_start_t"), Loc.T(want ? "t_on" : "t_off"));
        }
        else
        {
            StartToggle.IsChecked = !want;
            Logger.Error("Could not change the startup task (needs administrator rights).");
            Toast.Err(Loc.T("set_start_t"), Loc.T("t_startwin_fail"));
        }
    }

    async void RestoreDefaults_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) { Toast.Warn(Loc.T("toast_busy"), Loc.T("toast_busy_m")); return; }
        var res = MessageBox.Show(Loc.T("msg_restore_q"), Loc.T("set_rd_t"), MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (res != MessageBoxResult.Yes) return;
        _busy = true;
        try { await Engine.RevertAllAsync(); }
        finally { _busy = false; }
    }

    void OpenData_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(Logger.DataDir);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{Logger.DataDir}\"") { UseShellExecute = true });
            Toast.Info(Loc.T("btn_open_data"), Loc.T("t_opened"));
        }
        catch (Exception ex) { Logger.Error(ex.Message); Toast.Err(Loc.T("btn_open_data"), ex.Message); }
    }

    void OpenLog_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (File.Exists(Logger.LogFile))
            {
                Process.Start(new ProcessStartInfo(Logger.LogFile) { UseShellExecute = true });
                Toast.Info(Loc.T("btn_open_log"), Loc.T("t_opened"));
            }
            else
            {
                Logger.Info("No log file yet.");
                Toast.Warn(Loc.T("btn_open_log"), Loc.T("t_not_found"));
            }
        }
        catch (Exception ex) { Logger.Error(ex.Message); Toast.Err(Loc.T("btn_open_log"), ex.Message); }
    }

    async void RestartExplorer_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await Sys.RunAsync("taskkill.exe", "/f /im explorer.exe");
            Logger.Ok("Explorer restarted (Windows relaunches it automatically).");
            Toast.Ok(Loc.T("btn_restart_explorer"), Loc.T("t_explorer"));
        }
        catch (Exception ex) { Logger.Error("Explorer: " + ex.Message); Toast.Err(Loc.T("btn_restart_explorer"), ex.Message); }
    }

    void RestartPc_Click(object sender, RoutedEventArgs e)
    {
        var res = MessageBox.Show(Loc.T("msg_restart_q"), Loc.T("btn_restart_pc"), MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (res == MessageBoxResult.Yes)
            Process.Start(new ProcessStartInfo("shutdown.exe", "/r /t 10") { CreateNoWindow = true, UseShellExecute = false });
    }
}
