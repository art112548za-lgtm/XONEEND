using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace XoneUncrownedKings;

public enum VerifyState { Ok, Drift, Unknown }

public sealed class HealthItem : ObservableObject
{
    public HealthItem(TweakModule module, VerifyState state, string detail)
    {
        Module = module; State = state; Detail = detail;
        Loc.Changed += () => { Raise(nameof(Title)); Raise(nameof(StateText)); Raise(nameof(DetailText)); };
    }
    public TweakModule Module { get; }
    public VerifyState State { get; }
    public string Detail { get; }
    public string Title => Module.Title;
    public bool IsOk => State == VerifyState.Ok;
    public bool IsDrift => State == VerifyState.Drift;
    public string StateText => Loc.T(State switch { VerifyState.Ok => "hc_ok", VerifyState.Drift => "hc_reset", _ => "hc_unknown" });
    public string DetailText => State == VerifyState.Unknown && Detail.Length == 0 ? Loc.T("hc_noverify") : Detail;
    public bool HasDetail => DetailText.Length > 0;
}

/// <summary>Reads the real value from this PC and compares it with what the module should have set.</summary>
public static class Verifier
{
    const string GuidRx = @"[0-9a-fA-F]{8}-([0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}";
    const string HighPerf = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";

    static RegistryKey Root(string hive) => RegistryKey.OpenBaseKey(
        hive == "HKLM" ? RegistryHive.LocalMachine : RegistryHive.CurrentUser, RegistryView.Registry64);

    static (bool? Ok, string Detail) CheckRegistry(List<RegOp> ops)
    {
        int bad = 0;
        string first = "";
        foreach (var op in ops)
        {
            object? cur = null;
            try
            {
                using var root = Root(op.Hive);
                using var k = root.OpenSubKey(op.Path);
                cur = k?.GetValue(op.Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            }
            catch { }
            bool same = cur != null && (op.Kind == RegKind.DWord
                ? cur is int ci && op.Value is int ei && ci == ei
                : string.Equals(cur.ToString(), op.Value.ToString(), StringComparison.OrdinalIgnoreCase));
            if (!same)
            {
                bad++;
                if (first.Length == 0) first = $"{op.Name}: expected {op.Value}, found {cur ?? "(missing)"}";
            }
        }
        return bad == 0 ? (true, "") : (false, $"{bad}/{ops.Count} · {first}");
    }

    static async Task<(bool? Ok, string Detail)> PsCheck(string script, string badMessage)
    {
        var r = await Sys.PsAsync(script);
        if (r.Code != 0) return (null, "cannot query this setting");
        return r.Output.Contains("OK") ? (true, "") : (false, badMessage);
    }

    static readonly Dictionary<string, Func<AppState, Task<(bool? Ok, string Detail)>>> Custom = new()
    {
        ["pc.power"] = async s =>
        {
            var r = await Sys.RunAsync("powercfg", "/getactivescheme");
            var m = Regex.Match(r.Output, GuidRx);
            if (!m.Success) return (null, "cannot read the active power plan");
            bool ok = s.Data.TryGetValue("xonePowerScheme", out var ours)
                ? m.Value.Equals(ours, StringComparison.OrdinalIgnoreCase)
                : m.Value.Equals(HighPerf, StringComparison.OrdinalIgnoreCase);
            return (ok, ok ? "" : "a different power plan is active now");
        },
        ["pc.devpower"] = async s =>
        {
            var r = await Sys.RunAsync("powercfg",
                "/query SCHEME_CURRENT 2a737441-1930-4402-8d77-b2bebba308a3 48e6b7a6-50f5-4782-a5d4-53bb8f07e226");
            var mm = Regex.Matches(r.Output, "0x([0-9a-fA-F]{8})");
            if (r.Code != 0 || mm.Count < 2) return (null, "cannot read the USB power setting");
            // second to last value is "Current AC Power Setting Index"
            int ac = Convert.ToInt32(mm[mm.Count - 2].Groups[1].Value, 16);
            return (ac == 0, ac == 0 ? "" : "USB selective suspend is on again");
        },
        ["net.adapter"] = s => PsCheck(
            "$global:bad=0; Get-NetAdapter | Where-Object { $_.Status -eq 'Up' } | ForEach-Object { " +
            "$d=(Get-DnsClientServerAddress -InterfaceIndex $_.ifIndex -AddressFamily IPv4).ServerAddresses; " +
            "if ($d -notcontains '1.1.1.1') { $global:bad++ } }; if ($global:bad -eq 0) { 'OK' } else { 'BAD' }",
            "DNS is no longer 1.1.1.1 on an active adapter"),
        ["net.qos"] = s => PsCheck(
            "if (Get-NetQosPolicy -Name 'XONE FiveM' -ErrorAction SilentlyContinue) { 'OK' } else { 'BAD' }",
            "the QoS policy is missing"),
        ["sys.hibernate"] = s => Task.FromResult<(bool? Ok, string Detail)>(
            Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Power", "HibernateEnabled", null) is int h
                ? (h == 0, h == 0 ? "" : "hibernation is enabled again")
                : (null, "cannot read hibernation state")),
        ["sys.reserved"] = s => Task.FromResult<(bool? Ok, string Detail)>(
            Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\ReserveManager", "ShippedWithReserves", null) is int v
                ? (v == 0, v == 0 ? "" : "reserved storage is enabled again")
                : (null, "cannot read reserved storage state")),
        ["game.minecraft.options"] = s => Task.Run<(bool? Ok, string Detail)>(() =>
        {
            var f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft", "options.txt");
            if (!File.Exists(f)) return (null, "options.txt not found");
            var lines = File.ReadAllLines(f);
            bool ok = lines.Contains("maxFps:260") && lines.Contains("enableVsync:false") && lines.Contains("graphicsMode:0");
            return (ok, ok ? "" : "Minecraft rewrote options.txt");
        }),
    };

    public static async Task<(VerifyState State, string Detail)> CheckAsync(TweakModule m)
    {
        var parts = new List<(bool? Ok, string Detail)>();

        if (m.RegOps.Count > 0 || m.DynamicRegOps != null)
        {
            try
            {
                var ops = await Task.Run(() => m.GetRegOps());
                if (ops.Count > 0) parts.Add(await Task.Run(() => CheckRegistry(ops)));
            }
            catch (Exception ex) { parts.Add((null, ex.Message)); }
        }

        if (Custom.TryGetValue(m.Id, out var f))
        {
            try { parts.Add(await f(AppState.Current)); }
            catch (Exception ex) { parts.Add((null, ex.Message)); }
        }

        var bad = parts.Where(p => p.Ok == false).ToList();
        if (bad.Count > 0) return (VerifyState.Drift, string.Join(" · ", bad.Select(b => b.Detail)));
        if (parts.Any(p => p.Ok == true)) return (VerifyState.Ok, "");
        return (VerifyState.Unknown, parts.Select(p => p.Detail).FirstOrDefault(d => d.Length > 0) ?? "");
    }
}

public static class HealthService
{
    public static async Task<List<HealthItem>> RunAsync(Action<int, int, string>? progress = null)
    {
        var list = Catalog.All.Where(m => m.IsActive && !m.OneShot).ToList();
        var res = new List<HealthItem>();
        for (int i = 0; i < list.Count; i++)
        {
            progress?.Invoke(i + 1, list.Count, list[i].Title);
            var (state, detail) = await Verifier.CheckAsync(list[i]);
            res.Add(new HealthItem(list[i], state, detail));
        }
        return res.OrderBy(r => r.State == VerifyState.Drift ? 0 : r.State == VerifyState.Unknown ? 1 : 2).ToList();
    }
}
