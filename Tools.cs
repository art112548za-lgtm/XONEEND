using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace XoneUncrownedKings;

/// <summary>Before / After measurements (~10 seconds).</summary>
public static class MeasureTools
{
    public static readonly string[] Keys = { "met_ping", "met_jitter", "met_ram", "met_procs", "met_startup", "met_cpu" };

    public static async Task<Dictionary<string, double>> TakeAsync()
    {
        var d = new Dictionary<string, double>();

        var times = new List<double>();
        using (var p = new Ping())
        {
            for (int i = 0; i < 5; i++)
            {
                try
                {
                    var r = await p.SendPingAsync("1.1.1.1", 1500);
                    if (r.Status == IPStatus.Success) times.Add(r.RoundtripTime);
                }
                catch { }
                await Task.Delay(120);
            }
        }
        d["met_ping"] = times.Count > 0 ? Math.Round(times.Average(), 1) : -1;
        d["met_jitter"] = times.Count > 1 ? times.Max() - times.Min() : 0;
        d["met_ram"] = Math.Round(Sys.Memory().UsedGb, 2);

        var procs = Process.GetProcesses();
        d["met_procs"] = procs.Length;
        foreach (var pr in procs) pr.Dispose();

        d["met_startup"] = await Task.Run(() => StartupManager.Load().Count(i => i.IsEnabled));

        double sum = 0; int n = 0;
        try
        {
            using var c = new PerformanceCounter("Processor", "% Processor Time", "_Total");
            c.NextValue();
            for (int i = 0; i < 5; i++)
            {
                await Task.Delay(1000);
                sum += c.NextValue();
                n++;
            }
        }
        catch { }
        d["met_cpu"] = n > 0 ? Math.Round(sum / n, 1) : -1;
        return d;
    }

    public static string Fmt(double v) => v < 0 ? Loc.T("hw_na") : v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    public static string Change(double before, double after)
    {
        if (before < 0 || after < 0) return "—";
        double diff = after - before;
        if (Math.Abs(diff) < 0.005) return "＝ 0";
        string arrow = diff < 0 ? "▼" : "▲";
        string txt = before > 0
            ? $"{Math.Abs(diff / before * 100):0.#}%"
            : Math.Abs(diff).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        return $"{arrow} {txt}";
    }
}

public static class HardwareInfo
{
    static PerformanceCounter? _perf;
    static bool _perfFailed;
    static string _cpuTemp = "";
    static DateTime _cpuTempAt = DateTime.MinValue;
    static string _plan = "";
    static DateTime _planAt = DateTime.MinValue;
    static List<(string Key, string Value)>? _static;

    static double BaseMhz()
    {
        try
        {
            var v = Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "~MHz", null);
            return v is int i ? i : 0;
        }
        catch { return 0; }
    }

    static List<(string Key, string Value)> BuildStatic()
    {
        var list = new List<(string, string)>();
        list.Add(("hw_cpu", Sys.CpuName()));
        list.Add(("hw_threads", Environment.ProcessorCount.ToString()));

        var names = new List<string>();
        long vram = 0;
        try
        {
            using var root = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            if (root != null)
            {
                foreach (var sub in root.GetSubKeyNames())
                {
                    if (!int.TryParse(sub, out _)) continue;
                    using var k = root.OpenSubKey(sub);
                    var desc = k?.GetValue("DriverDesc") as string;
                    if (string.IsNullOrWhiteSpace(desc) || desc.Contains("Basic Display", StringComparison.OrdinalIgnoreCase)) continue;
                    names.Add(desc);
                    var v = k!.GetValue("HardwareInformation.qwMemorySize");
                    long mem = v is long l ? l : v is byte[] b && b.Length >= 8 ? BitConverter.ToInt64(b, 0) : 0;
                    vram = Math.Max(vram, mem);
                }
            }
        }
        catch { }
        list.Add(("hw_gpu", names.Count > 0 ? string.Join(" / ", names) : Loc.T("hw_na")));
        list.Add(("hw_vram", vram > 0 ? $"{vram / 1073741824.0:0.#} GB" : Loc.T("hw_na")));
        list.Add(("hw_os", RuntimeInformation.OSDescription));
        return list;
    }

    static double ReadClockMhz()
    {
        if (_perfFailed) return 0;
        try
        {
            _perf ??= new PerformanceCounter("Processor Information", "% Processor Performance", "_Total");
            _perf.NextValue();
            Thread.Sleep(250);
            return _perf.NextValue() / 100.0 * BaseMhz();
        }
        catch { _perfFailed = true; return 0; }
    }

    public static async Task<List<(string Key, string Value)>> CollectAsync()
    {
        _static ??= BuildStatic();
        var res = new List<(string Key, string Value)>();
        string na = Loc.T("hw_na");

        res.Add(_static.First(x => x.Key == "hw_cpu"));
        res.Add(_static.First(x => x.Key == "hw_threads"));

        double clock = await Task.Run(ReadClockMhz);
        double baseMhz = BaseMhz();
        res.Add(("hw_clock", clock > 0 ? $"{clock / 1000.0:0.00} GHz (base {baseMhz / 1000.0:0.00})" : (baseMhz > 0 ? $"base {baseMhz / 1000.0:0.00} GHz" : na)));

        if (DateTime.UtcNow - _cpuTempAt > TimeSpan.FromSeconds(20))
        {
            _cpuTempAt = DateTime.UtcNow;
            _cpuTemp = na;
            try
            {
                var r = await Sys.PsAsync("(Get-CimInstance -Namespace root/wmi -ClassName MSAcpi_ThermalZoneTemperature | Select-Object -First 1).CurrentTemperature");
                if (r.Code == 0 && double.TryParse(r.Output.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var dk) && dk > 0)
                    _cpuTemp = $"{dk / 10.0 - 273.15:0.#} °C";
            }
            catch { }
        }
        res.Add(("hw_cputemp", _cpuTemp));

        res.Add(_static.First(x => x.Key == "hw_gpu"));
        res.Add(_static.First(x => x.Key == "hw_vram"));

        string load = na, temp = na, gclock = na;
        try
        {
            var r = await Sys.RunAsync("nvidia-smi", "--query-gpu=utilization.gpu,temperature.gpu,clocks.gr --format=csv,noheader,nounits");
            if (r.Code == 0)
            {
                var parts = r.Output.Split('\n')[0].Split(',').Select(x => x.Trim()).ToArray();
                if (parts.Length >= 3) { load = parts[0] + " %"; temp = parts[1] + " °C"; gclock = parts[2] + " MHz"; }
            }
        }
        catch { }
        res.Add(("hw_gpuload", load));
        res.Add(("hw_gputemp", temp));
        res.Add(("hw_gpuclock", gclock));

        var mem = Sys.Memory();
        res.Add(("hw_ram", $"{mem.UsedGb:0.0} / {mem.TotalGb:0.0} GB"));
        res.Add(_static.First(x => x.Key == "hw_os"));

        var drives = new List<string>();
        try
        {
            foreach (var di in DriveInfo.GetDrives())
                if (di.DriveType == DriveType.Fixed && di.IsReady)
                    drives.Add($"{di.Name.TrimEnd('\\')} {di.AvailableFreeSpace / 1073741824.0:0} / {di.TotalSize / 1073741824.0:0} GB");
        }
        catch { }
        res.Add(("hw_disks", drives.Count > 0 ? string.Join("   ", drives) : na));

        var up = TimeSpan.FromMilliseconds(Environment.TickCount64);
        res.Add(("hw_uptime", $"{(int)up.TotalDays}d {up.Hours}h {up.Minutes}m"));

        if (DateTime.UtcNow - _planAt > TimeSpan.FromSeconds(20))
        {
            _planAt = DateTime.UtcNow;
            try
            {
                var r = await Sys.RunAsync("powercfg", "/getactivescheme");
                var m = Regex.Match(r.Output, @"\(([^)]+)\)");
                _plan = m.Success ? m.Groups[1].Value : na;
            }
            catch { _plan = na; }
        }
        res.Add(("hw_plan", _plan));
        return res;
    }
}

public static class JunkScanner
{
    public static List<JunkItem> Build()
    {
        var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var common = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        return new List<JunkItem>
        {
            new JunkItem("jk_temp", new[] { Path.GetTempPath() }),
            new JunkItem("jk_wtemp", new[] { Path.Combine(win, "Temp") }),
            new JunkItem("jk_dumps", new[]
            {
                Path.Combine(win, "Minidump"),
                Path.Combine(local, "CrashDumps"),
                Path.Combine(common, @"Microsoft\Windows\WER\ReportArchive"),
                Path.Combine(common, @"Microsoft\Windows\WER\ReportQueue")
            }),
            new JunkItem("jk_wu", new[] { Path.Combine(win, @"SoftwareDistribution\Download") }) { NeedsWuStop = true },
            new JunkItem("jk_bin", Array.Empty<string>()) { IsRecycle = true, IsSelected = false },
        };
    }

    public static long DirSize(string dir)
    {
        long total = 0;
        if (!Directory.Exists(dir)) return 0;
        try
        {
            var opt = new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
            foreach (var f in Directory.EnumerateFiles(dir, "*", opt))
            {
                try { total += new FileInfo(f).Length; } catch { }
            }
        }
        catch { }
        return total;
    }

    public static long Scan(JunkItem item) => item.Paths.Sum(DirSize);

    public static async Task<long> CleanAsync(IEnumerable<JunkItem> items)
    {
        var list = items.ToList();
        long freed = 0;
        bool wu = list.Any(i => i.NeedsWuStop);
        if (wu)
        {
            await Sys.TryAsync("net.exe", "stop wuauserv", "Stop Windows Update service");
            await Sys.TryAsync("net.exe", "stop bits", "Stop BITS service");
        }
        foreach (var it in list)
        {
            foreach (var path in it.Paths)
            {
                var p = path;
                freed += await Task.Run(() => Sys.CleanDir(p));
            }
            if (it.IsRecycle) Sys.EmptyRecycleBin();
        }
        if (wu)
        {
            await Sys.TryAsync("net.exe", "start bits", "Start BITS service");
            await Sys.TryAsync("net.exe", "start wuauserv", "Start Windows Update service");
        }
        return freed;
    }
}

public static class StartupTask
{
    const string TaskName = "XONE UNCROWNED KINGS";

    public static async Task<bool> SetAsync(bool enable)
    {
        try
        {
            if (enable)
            {
                var exe = Environment.ProcessPath;
                if (string.IsNullOrEmpty(exe)) return false;
                var r = await Sys.RunAsync("schtasks.exe",
                    $"/Create /TN \"{TaskName}\" /TR \"\\\"{exe}\\\" --minimized\" /SC ONLOGON /RL HIGHEST /F");
                return r.Code == 0;
            }
            var d = await Sys.RunAsync("schtasks.exe", $"/Delete /TN \"{TaskName}\" /F");
            return d.Code == 0;
        }
        catch (Exception ex)
        {
            Logger.Error("Start with Windows: " + ex.Message);
            return false;
        }
    }
}
