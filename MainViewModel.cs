namespace XoneUncrownedKings;

public sealed class MainViewModel : ObservableObject
{
    string _pageKey = "nav_dashboard";
    public string Breadcrumb => Loc.T("sys_control") + " / " + Loc.T(_pageKey).ToUpperInvariant();
    public void SetPage(string locKey) { _pageKey = locKey; Raise(nameof(Breadcrumb)); }

    string _headline = "";
    public string StatusHeadline { get => _headline; set => Set(ref _headline, value); }
    string _detail = "";
    public string StatusDetail { get => _detail; set => Set(ref _detail, value); }

    bool _idle = true;
    public bool IsIdle { get => _idle; set => Set(ref _idle, value); }

    bool _restart;
    public bool RestartPending { get => _restart; set => Set(ref _restart, value); }

    double _cpu; public double Cpu { get => _cpu; set => Set(ref _cpu, value); }
    string _cpuText = "--"; public string CpuText { get => _cpuText; set => Set(ref _cpuText, value); }
    string _cpuName = Sys.CpuName(); public string CpuName { get => _cpuName; set => Set(ref _cpuName, value); }

    double _ram; public double Ram { get => _ram; set => Set(ref _ram, value); }
    string _ramText = "--"; public string RamText { get => _ramText; set => Set(ref _ramText, value); }
    string _ramDetail = ""; public string RamDetail { get => _ramDetail; set => Set(ref _ramDetail, value); }

    double _gpu; public double Gpu { get => _gpu; set => Set(ref _gpu, value); }
    string _gpuText = "--"; public string GpuText { get => _gpuText; set => Set(ref _gpuText, value); }
    string _gpuDetail = "3D engine load"; public string GpuDetail { get => _gpuDetail; set => Set(ref _gpuDetail, value); }

    double _netPct; public double NetPct { get => _netPct; set => Set(ref _netPct, value); }
    string _netText = "--"; public string NetText { get => _netText; set => Set(ref _netText, value); }
    string _netDetail = ""; public string NetDetail { get => _netDetail; set => Set(ref _netDetail, value); }

    readonly bool _isAdmin = Sys.IsAdmin();
    public string AdminText => Loc.T(_isAdmin ? "admin_ok" : "admin_no");

    public MainViewModel()
    {
        Refresh();
        Loc.Changed += () => { Raise(nameof(Breadcrumb)); Raise(nameof(AdminText)); Refresh(); };
        Engine.BusyChanged += () => IsIdle = !Engine.IsBatchBusy;
    }

    public void Refresh()
    {
        var rec = Catalog.All.Where(m => m.InOptimizeAll && !m.OneShot).ToList();
        int recTotal = rec.Count;
        int recActive = rec.Count(m => m.IsActive);
        int extra = Catalog.All.Count(m => m.IsActive && !rec.Contains(m));
        bool pending = Engine.RestartPending;
        RestartPending = pending;
        bool any = recActive > 0 || extra > 0;
        StatusHeadline = Loc.T(pending ? "st_restartneeded"
            : recTotal > 0 && recActive >= recTotal ? "st_optimized"
            : any ? "st_partial" : "st_ready");
        var detail = string.Format(Loc.T("st_detail_a"), recActive, recTotal);
        if (extra > 0) detail += string.Format(Loc.T("st_detail_x"), extra);
        StatusDetail = detail + Loc.T(pending ? "st_detail_c" : "st_detail_b");
    }

    public void Apply(Snapshot s)
    {
        Cpu = s.Cpu; CpuText = $"{s.Cpu:0}%";
        Ram = s.RamPct; RamText = $"{s.RamPct:0}%"; RamDetail = $"{s.UsedGb:0.0} / {s.TotalGb:0.0} GB used";
        if (s.Gpu is double g) { Gpu = g; GpuText = $"{g:0}%"; GpuDetail = "3D engine load"; }
        else { Gpu = 0; GpuText = "N/A"; GpuDetail = "No GPU counters available"; }
        NetText = $"↓ {s.DownMbps:0.0}  ↑ {s.UpMbps:0.0} Mb/s";
        NetPct = s.LinkMbps > 0 ? Math.Min(100, (s.DownMbps + s.UpMbps) / s.LinkMbps * 100) : 0;
        NetDetail = s.PingMs is long p ? $"Ping 1.1.1.1: {p} ms" : "Ping 1.1.1.1: --";
    }
}
