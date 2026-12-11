using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace XoneUncrownedKings;

public static class Catalog
{
    public static List<TweakModule> PcTweaks { get; } = new();
    public static List<TweakModule> Network { get; } = new();
    public static List<TweakModule> SystemTools { get; } = new();
    public static List<TweakModule> FiveM { get; } = new();
    public static List<TweakModule> GameModules { get; } = new();
    /// <summary>The original tweak modules (used by Profiles). Per-game modules are separate.</summary>
    public static IEnumerable<TweakModule> Core => PcTweaks.Concat(Network).Concat(SystemTools).Concat(FiveM);
    public static IEnumerable<TweakModule> All => Core.Concat(GameModules);

    public static List<TweakModule> AddGameModules(GameDef g)
    {
        var mods = GameManager.BuildModules(g);
        var active = AppState.Current.Active;
        foreach (var m in mods)
        {
            m.IsSelected = true;
            m.IsActive = active.Contains(m.Id);
            m.LoadApplied();
            GameModules.Add(m);
        }
        return mods;
    }

    public static void RemoveGameModules(string gameId) =>
        GameModules.RemoveAll(m => m.Id.StartsWith($"game.{gameId}."));

    const string SysProfile = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile";
    const string UltimatePerf = "e9a42b02-d5df-448d-aa00-03f14749eb61";
    const string HighPerf = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
    const string GuidRx = @"[0-9a-fA-F]{8}-([0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}";

    static RegOp D(string hive, string path, string name, int v) => new(hive, path, name, v, RegKind.DWord);
    static RegOp S(string hive, string path, string name, string v) => new(hive, path, name, v, RegKind.String);

    static TweakModule With(this TweakModule m, Action<TweakModule> setup)
    {
        setup(m);
        return m;
    }

    static Catalog()
    {
        // =============== PC TWEAKS ===============
        PcTweaks.Add(new TweakModule("pc.input", "Input Lag",
            "Mouse moves 1:1 (pointer acceleration off) and keyboard repeat is set to the fastest delay.", true, "\uE962")
            .With(m =>
            {
                m.RegOps.Add(S("HKCU", @"Control Panel\Mouse", "MouseSpeed", "0"));
                m.RegOps.Add(S("HKCU", @"Control Panel\Mouse", "MouseThreshold1", "0"));
                m.RegOps.Add(S("HKCU", @"Control Panel\Mouse", "MouseThreshold2", "0"));
                m.RegOps.Add(S("HKCU", @"Control Panel\Keyboard", "KeyboardDelay", "0"));
                m.RegOps.Add(S("HKCU", @"Control Panel\Keyboard", "KeyboardSpeed", "31"));
            }));

        PcTweaks.Add(new TweakModule("pc.cpu", "CPU / Scheduler",
            "Gives games top priority for CPU time and multimedia scheduling (MMCSS).", true, "\uE950")
            .With(m =>
            {
                m.RegOps.Add(D("HKLM", SysProfile, "SystemResponsiveness", 0));
                m.RegOps.Add(D("HKLM", SysProfile + @"\Tasks\Games", "GPU Priority", 8));
                m.RegOps.Add(D("HKLM", SysProfile + @"\Tasks\Games", "Priority", 6));
                m.RegOps.Add(S("HKLM", SysProfile + @"\Tasks\Games", "Scheduling Category", "High"));
                m.RegOps.Add(S("HKLM", SysProfile + @"\Tasks\Games", "SFIO Priority", "High"));
            }));

        PcTweaks.Add(new TweakModule("pc.priority", "Priority Control",
            "Gives the foreground game more CPU time than background apps.", true, "\uE9D9")
            .With(m => m.RegOps.Add(D("HKLM", @"SYSTEM\CurrentControlSet\Control\PriorityControl", "Win32PrioritySeparation", 38))));

        PcTweaks.Add(new TweakModule("pc.timer", "Timer / Boot",
            "Requests a finer system timer resolution for steadier frame pacing and lower input latency.", true, "\uE916")
        .With(m => m.RegOps.Add(D("HKLM", @"SYSTEM\CurrentControlSet\Control\Session Manager\kernel", "GlobalTimerResolutionRequests", 1))));

        PcTweaks.Add(new TweakModule("pc.power", "Power Plan",
            "Activates the Ultimate Performance plan (falls back to High Performance). Your previous plan is restored on revert.", false, "\uE945")
        {
            ApplyAction = PowerApply,
            RevertAction = PowerRevert
        });

        PcTweaks.Add(new TweakModule("pc.devpower", "Device Power",
            "Stops USB devices from power-saving and sleeping to prevent input drops and micro-stutter.", false, "\uE88E")
        {
            ApplyAction = async s =>
            {
                Sys.Ensure(await Sys.RunAsync("powercfg", "/setacvalueindex SCHEME_CURRENT 2a737441-1930-4402-8d77-b2bebba308a3 48e6b7a6-50f5-4782-a5d4-53bb8f07e226 0"), "powercfg");
                Sys.Ensure(await Sys.RunAsync("powercfg", "/setactive SCHEME_CURRENT"), "powercfg");
            },
            RevertAction = async s =>
            {
                Sys.Ensure(await Sys.RunAsync("powercfg", "/setacvalueindex SCHEME_CURRENT 2a737441-1930-4402-8d77-b2bebba308a3 48e6b7a6-50f5-4782-a5d4-53bb8f07e226 1"), "powercfg");
                Sys.Ensure(await Sys.RunAsync("powercfg", "/setactive SCHEME_CURRENT"), "powercfg");
            }
        });

        PcTweaks.Add(new TweakModule("pc.gpu", "GPU / Display",
            "Hardware GPU scheduling on, Game Bar / DVR recording off, and fullscreen-optimization behaviour set for games.", true, "\uE7F4")
            .With(m =>
            {
                m.RegOps.Add(D("HKLM", @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 2));
                m.RegOps.Add(D("HKCU", @"System\GameConfigStore", "GameDVR_Enabled", 0));
                m.RegOps.Add(D("HKCU", @"System\GameConfigStore", "GameDVR_FSEBehaviorMode", 2));
                m.RegOps.Add(D("HKCU", @"System\GameConfigStore", "GameDVR_HonorUserFSEBehaviorMode", 1));
                m.RegOps.Add(D("HKCU", @"System\GameConfigStore", "GameDVR_DXGIHonorFSEWindowsCompatible", 1));
                m.RegOps.Add(D("HKCU", @"System\GameConfigStore", "GameDVR_EFSEFeatureFlags", 0));
                m.RegOps.Add(D("HKCU", @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0));
                m.RegOps.Add(D("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR", 0));
                m.RegOps.Add(D("HKCU", @"Software\Microsoft\GameBar", "UseNexusForGameBarEnabled", 0));
            }));

        PcTweaks.Add(new TweakModule("pc.bgapps", "Background Apps Off",
            "Stops Microsoft Store apps from running in the background, freeing CPU, RAM and network.", false, "\uE7E8")
            .With(m =>
            {
                m.RegOps.Add(D("HKCU", @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", 1));
                m.RegOps.Add(D("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Search", "BackgroundAppGlobalToggle", 0));
            }));

        PcTweaks.Add(new TweakModule("pc.visual", "Visual Effects: Performance",
            "Turns off window animations, transparency and fades. Windows looks flatter but feels snappier.", true, "\uE790")
        {
            InOptimizeAll = false
        }.With(m =>
        {
            m.RegOps.Add(D("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting", 2));
            m.RegOps.Add(S("HKCU", @"Control Panel\Desktop", "MenuShowDelay", "0"));
            m.RegOps.Add(S("HKCU", @"Control Panel\Desktop\WindowMetrics", "MinAnimate", "0"));
            m.RegOps.Add(D("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 0));
            m.RegOps.Add(D("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAnimations", 0));
            m.RegOps.Add(D("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ListviewAlphaSelect", 0));
        }));

        PcTweaks.Add(new TweakModule("pc.mpo", "Disable MPO",
            "Turns off Multiplane Overlay. Only use it if you see flicker or stutter with some NVIDIA/AMD drivers.", true, "\uE7F4")
        {
            InOptimizeAll = false
        }.With(m => m.RegOps.Add(D("HKLM", @"SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode", 5))));

        // =============== NETWORK ===============
        Network.Add(new TweakModule("net.tcp", "Network / TCP",
            "Disables Windows network throttling and TCP heuristics; keeps auto-tuning and RSS on for lower latency.", true, "\uE774")
        {
            ApplyAction = async s =>
            {
                Sys.Ensure(await Sys.RunAsync("netsh", "int tcp set global rss=enabled"), "netsh rss");
                Sys.Ensure(await Sys.RunAsync("netsh", "int tcp set global autotuninglevel=normal"), "netsh autotuning");
                await Sys.TryAsync("netsh", "int tcp set heuristics disabled", "netsh heuristics");
            },
            RevertAction = async s => await Sys.TryAsync("netsh", "int tcp set heuristics enabled", "netsh heuristics")
        }.With(m => m.RegOps.Add(D("HKLM", SysProfile, "NetworkThrottlingIndex", -1))));

        Network.Add(new TweakModule("net.nagle", "Nagle / ACK Delay Off",
            "Sends small packets immediately on your active adapters (TCPNoDelay, TcpAckFrequency). Cuts online-game latency.", true, "\uE702")
        {
            DynamicRegOps = NagleOps
        });

        Network.Add(new TweakModule("net.adapter", "Adapter DNS",
            "Switches active adapters to fast Cloudflare DNS (1.1.1.1 / 1.0.0.1). Revert returns DNS to automatic.", false, "\uE839")
        {
            ApplyAction = async s => Sys.Ensure(await Sys.PsAsync(
                "Get-NetAdapter | Where-Object { $_.Status -eq 'Up' } | ForEach-Object { Set-DnsClientServerAddress -InterfaceIndex $_.ifIndex -ServerAddresses ('1.1.1.1','1.0.0.1') }; Clear-DnsClientCache"), "DNS change"),
            RevertAction = async s => Sys.Ensure(await Sys.PsAsync(
                "Get-NetAdapter | Where-Object { $_.Status -eq 'Up' } | ForEach-Object { Set-DnsClientServerAddress -InterfaceIndex $_.ifIndex -ResetServerAddresses }; Clear-DnsClientCache"), "DNS reset")
        });

        Network.Add(new TweakModule("net.qos", "XONE QoS",
            "Tags FiveM traffic with high-priority DSCP (QoS policy) so supported routers can prioritise it.", false, "\uE8D4")
        {
            ApplyAction = async s => Sys.Ensure(await Sys.PsAsync(
                "Remove-NetQosPolicy -Name 'XONE FiveM' -Confirm:$false -ErrorAction SilentlyContinue; " +
                "New-NetQosPolicy -Name 'XONE FiveM' -AppPathNameMatchCondition 'FiveM.exe' -DSCPAction 46 -NetworkProfile All | Out-Null; " +
                "Remove-NetQosPolicy -Name 'XONE FiveM GTA' -Confirm:$false -ErrorAction SilentlyContinue; " +
                "try { New-NetQosPolicy -Name 'XONE FiveM GTA' -AppPathNameMatchCondition 'FiveM*GTAProcess.exe' -DSCPAction 46 -NetworkProfile All | Out-Null } catch {}"), "QoS policy"),
            RevertAction = async s => Sys.Ensure(await Sys.PsAsync(
                "Remove-NetQosPolicy -Name 'XONE FiveM' -Confirm:$false -ErrorAction SilentlyContinue; " +
                "Remove-NetQosPolicy -Name 'XONE FiveM GTA' -Confirm:$false -ErrorAction SilentlyContinue"), "QoS removal")
        });

        Network.Add(new TweakModule("net.do", "Stop Update Sharing",
            "Stops Windows from uploading updates to other PCs over your connection (Delivery Optimization).", false, "\uE898")
            .With(m => m.RegOps.Add(D("HKLM", @"SOFTWARE\Microsoft\Windows\CurrentVersion\DeliveryOptimization\Config", "DODownloadMode", 0))));

        // =============== SYSTEM TOOLS ===============
        SystemTools.Add(new TweakModule("sys.clean", "Auto Clean Temp",
            "Clears user and Windows temp files that are not in use. Files in use are skipped.", false, "\uE74D")
        {
            OneShot = true,
            ApplyAction = s =>
            {
                long freed = Sys.CleanDir(Path.GetTempPath())
                           + Sys.CleanDir(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp"));
                Logger.Info($"Temp cleanup freed {freed / 1048576.0:0.0} MB.");
                Engine.LastInfo = $"{freed / 1048576.0:0.0} MB";
                return Task.CompletedTask;
            }
        });

        SystemTools.Add(new TweakModule("sys.deepclean", "Deep Clean",
            "Temp, crash dumps, error reports, Windows Update download cache AND empties the Recycle Bin (permanent). Don't run during updates.", false, "\uE74D")
        {
            OneShot = true,
            InOptimizeAll = false,
            ApplyAction = async s =>
            {
                long freed = await Sys.DeepCleanAsync();
                Logger.Info($"Deep clean freed about {freed / 1048576.0:0.0} MB (Recycle Bin not counted).");
                Engine.LastInfo = $"{freed / 1048576.0:0.0} MB";
            }
        });

        SystemTools.Add(new TweakModule("sys.hibernate", "Disable Hibernation",
            "Turns off hibernation and Fast Startup to free disk space and avoid wake issues. Revert re-enables it.", false, "\uE708")
        {
            InOptimizeAll = false,
            ApplyAction = async s => Sys.Ensure(await Sys.RunAsync("powercfg", "-h off"), "powercfg -h off"),
            RevertAction = async s => Sys.Ensure(await Sys.RunAsync("powercfg", "-h on"), "powercfg -h on")
        });

        SystemTools.Add(new TweakModule("sys.reserved", "Disable Reserved Storage",
            "Frees the disk space Windows keeps reserved for updates. Revert re-enables it.", false, "\uEDA2")
        {
            InOptimizeAll = false,
            ApplyAction = async s => Sys.Ensure(await Sys.RunAsync("dism.exe", "/Online /Set-ReservedStorageState /State:Disabled"), "DISM"),
            RevertAction = async s => Sys.Ensure(await Sys.RunAsync("dism.exe", "/Online /Set-ReservedStorageState /State:Enabled"), "DISM")
        });

        SystemTools.Add(new TweakModule("sys.startdelay", "Remove Startup Delay",
            "Removes the artificial delay Windows adds before launching startup apps after sign-in.", true, "\uE916")
            .With(m => m.RegOps.Add(D("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize", "StartupDelayInMSec", 0))));

        SystemTools.Add(new TweakModule("sys.telemetry", "Telemetry & Useless Services",
            "Disables telemetry (DiagTrack), Maps, Retail Demo and Error Reporting services that run in the background.", false, "\uE9D9")
        {
            DynamicRegOps = TelemetryOps,
            ApplyAction = async s =>
            {
                foreach (var svc in new[] { "DiagTrack", "dmwappushservice", "MapsBroker", "RetailDemo", "WerSvc" })
                    await Sys.TryAsync("sc.exe", "stop " + svc, "Stop " + svc);
            }
        });

        SystemTools.Add(new TweakModule("sys.tips", "Tips, Ads & Suggestions Off",
            "Turns off Start-menu suggestions, silent app installs and lock-screen tips.", false, "\uE7BA")
            .With(m =>
            {
                const string cdm = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
                foreach (var n in new[] { "SubscribedContent-338388Enabled", "SubscribedContent-338389Enabled", "SubscribedContent-353694Enabled",
                                          "SubscribedContent-353696Enabled", "SilentInstalledAppsEnabled", "SoftLandingEnabled",
                                          "OemPreInstalledAppsEnabled", "PreInstalledAppsEnabled", "SystemPaneSuggestionsEnabled" })
                    m.RegOps.Add(D("HKCU", cdm, n, 0));
            }));

        SystemTools.Add(new TweakModule("sys.netreset", "Network Reset (Repair)",
            "Resets Winsock and the IP stack and flushes DNS to fix connection problems. Restart afterwards.", false, "\uE72C")
        {
            OneShot = true,
            InOptimizeAll = false,
            ApplyAction = async s =>
            {
                Sys.Ensure(await Sys.RunAsync("netsh", "winsock reset"), "winsock reset");
                await Sys.TryAsync("netsh", "int ip reset", "ip reset");
                await Sys.TryAsync("ipconfig.exe", "/flushdns", "flush DNS");
                Logger.Warn("Network reset done. Restart your PC to finish.");
            }
        });

        // =============== FIVEM ===============
        FiveM.Add(new TweakModule("fivem.priority", "FiveM High CPU Priority",
            "Makes Windows start FiveM and its game process with High CPU priority every time. Revert removes it.", false, "\uE945")
        {
            DynamicRegOps = () =>
            {
                var names = new List<string> { "FiveM.exe" };
                names.AddRange(FiveMGameFiles().Select(f => Path.GetFileName(f)));
                return names.Distinct().Select(n => D("HKLM",
                    $@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\{n}\PerfOptions",
                    "CpuPriorityClass", 3)).ToList();
            }
        });

        FiveM.Add(new TweakModule("fivem.fso", "FiveM Fullscreen Optimizations Off",
            "Disables Windows fullscreen optimizations for FiveM and its game process for lower input latency.", false, "\uE7F4")
        {
            DynamicRegOps = () =>
            {
                var files = new List<string>(FiveMGameFiles());
                var launcher = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FiveM", "FiveM.exe");
                if (File.Exists(launcher)) files.Add(launcher);
                return files.Select(f => S("HKCU", @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers", f,
                    "~ DISABLEDXMAXIMIZEDWINDOWEDMODE")).ToList();
            }
        });

        FiveM.Add(new TweakModule("fivem.cache", "FiveM Cache Cleanup",
            "Clears FiveM's cache, server-cache and server-cache-priv folders to fix stale-resource issues. Close FiveM first.", false, "\uE74D")
        {
            OneShot = true,
            InOptimizeAll = false,
            ApplyAction = s =>
            {
                var root = Sys.FiveMAppDir;
                if (!Directory.Exists(root))
                    throw new InvalidOperationException("FiveM install not found. Launch FiveM once first.");
                if (Process.GetProcessesByName("FiveM").Length > 0)
                    Logger.Warn("FiveM is running; locked files will be skipped.");
                long freed = 0;
                foreach (var d in new[] { "cache", "server-cache", "server-cache-priv" })
                    freed += Sys.CleanDir(Path.Combine(root, "data", d));
                Logger.Info($"FiveM cache cleared: {freed / 1048576.0:0.0} MB.");
                Engine.LastInfo = $"{freed / 1048576.0:0.0} MB";
                return Task.CompletedTask;
            }
        });

        foreach (var gd in GameManager.Games) GameModules.AddRange(GameManager.BuildModules(gd));
        foreach (var m in All) m.IsSelected = m.InOptimizeAll;
        foreach (var m in GameModules) m.IsSelected = true;
        var active = AppState.Current.Active;
        foreach (var m in All) { m.IsActive = active.Contains(m.Id); m.LoadApplied(); }
    }

    // ---------------- dynamic registry operations ----------------

    static IEnumerable<string> FiveMGameFiles()
    {
        var root = Sys.FiveMAppDir;
        if (!Directory.Exists(root))
            throw new InvalidOperationException("FiveM install not found. Launch FiveM once first.");
        return Directory.EnumerateFiles(root, "FiveM*GTAProcess.exe").ToList();
    }

    static List<RegOp> NagleOps()
    {
        const string basePath = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces";
        var ops = new List<RegOp>();
        using var root = Registry.LocalMachine.OpenSubKey(basePath)
            ?? throw new InvalidOperationException("TCP/IP interface list not found.");
        foreach (var name in root.GetSubKeyNames())
        {
            using var k = root.OpenSubKey(name);
            if (k == null) continue;
            bool hasIp = false;
            if (k.GetValue("DhcpIPAddress") is string d && d != "" && d != "0.0.0.0") hasIp = true;
            if (k.GetValue("IPAddress") is string[] arr && arr.Length > 0 && arr[0] != "" && arr[0] != "0.0.0.0") hasIp = true;
            if (!hasIp) continue;
            ops.Add(D("HKLM", basePath + "\\" + name, "TcpAckFrequency", 1));
            ops.Add(D("HKLM", basePath + "\\" + name, "TCPNoDelay", 1));
        }
        if (ops.Count == 0) throw new InvalidOperationException("No active network adapter with an IP address was found.");
        return ops;
    }

    static List<RegOp> TelemetryOps()
    {
        var ops = new List<RegOp>();
        foreach (var svc in new[] { "DiagTrack", "dmwappushservice", "MapsBroker", "RetailDemo", "WerSvc" })
        {
            using var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + svc);
            if (k != null) ops.Add(D("HKLM", @"SYSTEM\CurrentControlSet\Services\" + svc, "Start", 4));
        }
        ops.Add(D("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 0));
        return ops;
    }

    // ---------------- power plan ----------------

    static async Task PowerApply(AppState s)
    {
        if (!s.Data.ContainsKey("prevPowerScheme"))
        {
            var cur = await Sys.RunAsync("powercfg", "/getactivescheme");
            var mm = Regex.Match(cur.Output, GuidRx);
            if (mm.Success) s.Data["prevPowerScheme"] = mm.Value;
            s.Save();
        }

        // reuse our Ultimate plan if we already created it
        if (s.Data.TryGetValue("xonePowerScheme", out var existing))
        {
            var r0 = await Sys.RunAsync("powercfg", "/setactive " + existing);
            if (r0.Code == 0) return;
            s.Data.Remove("xonePowerScheme");
        }

        var dup = await Sys.RunAsync("powercfg", "-duplicatescheme " + UltimatePerf);
        var m2 = Regex.Match(dup.Output, GuidRx);
        if (dup.Code == 0 && m2.Success)
        {
            await Sys.TryAsync("powercfg", $"/changename {m2.Value} \"XONE Ultimate\"", "rename power plan");
            Sys.Ensure(await Sys.RunAsync("powercfg", "/setactive " + m2.Value), "powercfg /setactive");
            s.Data["xonePowerScheme"] = m2.Value;
            s.Save();
            Logger.Info("Ultimate Performance plan created and activated.");
            return;
        }

        var r = await Sys.RunAsync("powercfg", "/setactive " + HighPerf);
        if (r.Code != 0)
        {
            var dup2 = await Sys.RunAsync("powercfg", "-duplicatescheme " + HighPerf);
            var m3 = Regex.Match(dup2.Output, GuidRx);
            if (!m3.Success) throw new InvalidOperationException("Could not create a performance power plan: " + dup2.Output.Trim());
            Sys.Ensure(await Sys.RunAsync("powercfg", "/setactive " + m3.Value), "powercfg /setactive");
        }
        Logger.Info("High Performance plan activated (Ultimate not available on this PC).");
    }

    static async Task PowerRevert(AppState s)
    {
        if (s.Data.TryGetValue("prevPowerScheme", out var prev))
        {
            Sys.Ensure(await Sys.RunAsync("powercfg", "/setactive " + prev), "powercfg /setactive");
            s.Data.Remove("prevPowerScheme");
        }
        if (s.Data.TryGetValue("xonePowerScheme", out var ours))
        {
            await Sys.TryAsync("powercfg", "/delete " + ours, "delete XONE power plan");
            s.Data.Remove("xonePowerScheme");
        }
        s.Save();
    }
}
