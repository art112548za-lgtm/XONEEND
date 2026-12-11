using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace XoneUncrownedKings;

public sealed class GameConfig
{
    public bool CloseApps { get; set; } = true;
    public bool ClearRam { get; set; } = true;
    public bool AutoBoost { get; set; } = false;
}

public sealed class CustomGame
{
    public string Name { get; set; } = "";
    public string ExePath { get; set; } = "";
}

public sealed class GameDef
{
    public GameDef(string id, string name, string glyph, string[] procs)
    {
        Id = id; Name = name; Glyph = glyph; Procs = procs;
    }

    public string Id { get; }
    public string Name { get; }
    public string Glyph { get; }
    public string[] Procs { get; }

    public bool AntiCheat { get; init; }
    public bool IsCustom { get; init; }
    public bool UsesCatalog { get; init; }          // FiveM keeps its own module list
    public Func<string, bool>? Matcher { get; init; }
    public string[] RelPaths { get; init; } = Array.Empty<string>();      // under drive roots / Program Files
    public string[] SteamRel { get; init; } = Array.Empty<string>();      // under <steam library>\steamapps\common
    public Func<List<string>>? PathFinder { get; init; }
    public string? LaunchUri { get; init; }
    public string[] LaunchExeRel { get; init; } = Array.Empty<string>();
    public string LaunchOptions { get; init; } = "";
    public Func<string>? OptionsFunc { get; init; }
    public string TipEn { get; init; } = "";
    public string TipTh { get; init; } = "";

    public string Tip => Loc.I.Lang == "th" ? TipTh : TipEn;
    public string Options => OptionsFunc != null ? OptionsFunc() : LaunchOptions;
    public bool CanLaunch => LaunchUri != null || LaunchExeRel.Length > 0;
    public IEnumerable<string> ExeNames => Procs.Select(p => p + ".exe");

    public bool Matches(string processName) =>
        Matcher != null ? Matcher(processName) : Procs.Any(p => p.Equals(processName, StringComparison.OrdinalIgnoreCase));
}

public sealed class GameVm : ObservableObject
{
    public GameVm(GameDef def)
    {
        Def = def;
        Loc.Changed += () =>
        {
            Raise(nameof(Tip)); Raise(nameof(RunningText)); Raise(nameof(AntiCheatText)); Raise(nameof(Options));
        };
    }

    public GameDef Def { get; }
    public string Name => Def.Name;
    public string Glyph => Def.Glyph;
    public string Tip => Def.Tip;
    public string Options => Def.Options;
    public bool HasOptions => Options.Length > 0;
    public bool CanLaunch => Def.CanLaunch;
    public bool IsCustom => Def.IsCustom;
    public bool IsFiveM => Def.UsesCatalog;
    public bool HasAntiCheat => Def.AntiCheat;
    public string AntiCheatText => Def.AntiCheat ? Loc.T("gm_ac") : "";

    bool _sel;
    public bool IsSelected { get => _sel; set => Set(ref _sel, value); }

    bool _run;
    public bool IsRunning { get => _run; set { if (Set(ref _run, value)) Raise(nameof(RunningText)); } }
    public string RunningText => Loc.T(_run ? "app_running" : "app_not");

    GameConfig Cfg => GameManager.Cfg(Def.Id);
    public bool CloseApps { get => Cfg.CloseApps; set { Cfg.CloseApps = value; AppState.Current.Save(); Raise(); } }
    public bool ClearRam { get => Cfg.ClearRam; set { Cfg.ClearRam = value; AppState.Current.Save(); Raise(); } }
    public bool AutoBoost { get => Cfg.AutoBoost; set { Cfg.AutoBoost = value; AppState.Current.Save(); Raise(); } }
}

public static class GamePaths
{
    static readonly string[] SubRoots = { "", "Program Files", "Program Files (x86)", "Games", "Epic Games" };

    static IEnumerable<string> Drives()
    {
        var list = new List<string>();
        try
        {
            foreach (var d in DriveInfo.GetDrives())
                if (d.DriveType == DriveType.Fixed && d.IsReady) list.Add(d.RootDirectory.FullName);
        }
        catch { }
        return list;
    }

    public static List<string> SteamLibraries()
    {
        var libs = new List<string>();
        try
        {
            var sp = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            if (!string.IsNullOrEmpty(sp))
            {
                sp = sp.Replace('/', '\\');
                libs.Add(sp);
                var vdf = Path.Combine(sp, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdf))
                {
                    foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                        libs.Add(m.Groups[1].Value.Replace("\\\\", "\\"));
                }
            }
        }
        catch { }
        foreach (var d in Drives()) libs.Add(Path.Combine(d, "SteamLibrary"));
        return libs.Distinct().ToList();
    }

    public static string? FindOne(string rel)
    {
        if (Path.IsPathRooted(rel)) return File.Exists(rel) ? rel : null;
        foreach (var drive in Drives())
            foreach (var sub in SubRoots)
            {
                var p = Path.Combine(drive, sub, rel);
                if (File.Exists(p)) return p;
            }
        return null;
    }

    public static List<string> Find(GameDef g)
    {
        var res = new List<string>();
        foreach (var rel in g.RelPaths)
        {
            var p = FindOne(rel);
            if (p != null) res.Add(p);
        }
        if (g.SteamRel.Length > 0)
        {
            foreach (var lib in SteamLibraries())
                foreach (var rel in g.SteamRel)
                {
                    var p = Path.Combine(lib, "steamapps", "common", rel);
                    if (File.Exists(p)) res.Add(p);
                }
        }
        if (g.PathFinder != null)
        {
            try { res.AddRange(g.PathFinder()); } catch { }
        }
        // currently running copy of the game (works for unusual install locations)
        foreach (var proc in Process.GetProcesses())
        {
            try
            {
                if (g.Matches(proc.ProcessName))
                {
                    var f = proc.MainModule?.FileName;
                    if (!string.IsNullOrEmpty(f)) res.Add(f);
                }
            }
            catch { }
            finally { proc.Dispose(); }
        }
        return res.Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }
}

public static class GameManager
{
    static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static readonly string Roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

    public static List<GameDef> Games { get; } = BuildGames();
    static readonly Dictionary<string, bool> RunningState = new();
    static bool _checking;

    public static GameConfig Cfg(string id)
    {
        var d = AppState.Current.GameConfigs;
        if (!d.TryGetValue(id, out var c)) { c = new GameConfig(); d[id] = c; }
        return c;
    }

    static string McJvmArgs()
    {
        double total = Sys.Memory().TotalGb;
        int a = (int)Math.Clamp(Math.Floor(total / 2), 2, 8);
        return $"-Xms{a}G -Xmx{a}G -XX:+UseG1GC -XX:+ParallelRefProcEnabled -XX:MaxGCPauseMillis=200 -XX:+DisableExplicitGC -XX:+AlwaysPreTouch";
    }

    static GameDef MakeCustom(CustomGame cg)
    {
        string proc = Path.GetFileNameWithoutExtension(cg.ExePath);
        string id = "custom_" + new string(cg.Name.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        return new GameDef(id, cg.Name, "\uE7FC", new[] { proc })
        {
            IsCustom = true,
            PathFinder = () => new List<string> { cg.ExePath },
            LaunchExeRel = new[] { cg.ExePath },
            TipEn = "Custom game: XONE sets High CPU priority and graphics preferences for this program only.",
            TipTh = "เกมที่เพิ่มเอง: XONE ตั้ง CPU priority สูงและค่ากราฟิกให้เฉพาะโปรแกรมนี้เท่านั้น",
        };
    }

    static List<GameDef> BuildGames()
    {
        var list = new List<GameDef>
        {
            new GameDef("fivem", "FiveM", "\uE7FC", new[] { "FiveM" })
            {
                UsesCatalog = true,
                Matcher = GameTools.IsGameName,
                LaunchExeRel = new[] { Path.Combine(Local, "FiveM", "FiveM.exe") },
                TipEn = "Use the tools below to clean cache and open logs. In-game: lower Extended Distance Scaling and Population Density for steadier FPS.",
                TipTh = "ใช้เครื่องมือด้านล่างล้างแคชและเปิด log ในเกมลด Extended Distance Scaling และ Population Density เพื่อเฟรมนิ่งขึ้น",
            },
            new GameDef("valorant", "Valorant", "\uE7FC", new[] { "VALORANT-Win64-Shipping", "VALORANT" })
            {
                AntiCheat = true,
                RelPaths = new[] { @"Riot Games\VALORANT\live\ShooterGame\Binaries\Win64\VALORANT-Win64-Shipping.exe" },
                LaunchExeRel = new[] { @"Riot Games\Riot Client\RiotClientServices.exe" },
                TipEn = "In-game: Fullscreen, Multithreaded Rendering ON, VSync OFF, FPS limit near your refresh rate. Keep TPM / Secure Boot on (Vanguard needs them). Launch opens the Riot Client; press Play there.",
                TipTh = "ในเกม: Fullscreen, Multithreaded Rendering เปิด, VSync ปิด, ตั้งลิมิตเฟรมใกล้รีเฟรชเรตจอ ห้ามปิด TPM / Secure Boot (Vanguard ต้องใช้) ปุ่มเปิดเกมจะเปิด Riot Client แล้วกด Play เอง",
            },
            new GameDef("cs2", "CS2 (Counter-Strike)", "\uE7FC", new[] { "cs2" })
            {
                AntiCheat = true,
                SteamRel = new[] { @"Counter-Strike Global Offensive\game\bin\win64\cs2.exe" },
                LaunchUri = "steam://rungameid/730",
                LaunchOptions = "-novid -high +fps_max 0",
                TipEn = "Paste the launch options in Steam > CS2 > Properties > Launch Options. In-game: Fullscreen, VSync off, NVIDIA Reflex enabled if available.",
                TipTh = "วางตัวเลือกเปิดเกมที่ Steam > CS2 > Properties > Launch Options ในเกม: Fullscreen, ปิด VSync, เปิด NVIDIA Reflex ถ้ามี",
            },
            new GameDef("minecraft", "Minecraft", "\uE7FC", new[] { "javaw", "Minecraft.Windows", "Minecraft" })
            {
                PathFinder = () =>
                {
                    var rt = Path.Combine(Roaming, ".minecraft", "runtime");
                    if (!Directory.Exists(rt)) return new List<string>();
                    var opt = new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = true };
                    return Directory.EnumerateFiles(rt, "javaw.exe", opt).ToList();
                },
                LaunchExeRel = new[] { @"Program Files (x86)\Minecraft Launcher\MinecraftLauncher.exe", @"Program Files\Minecraft Launcher\MinecraftLauncher.exe" },
                OptionsFunc = McJvmArgs,
                TipEn = "Copy the JVM arguments into the launcher (Installations > Edit > More options > JVM arguments). Close Minecraft before using the FPS settings card. 'javaw' covers every Java app, so priority applies to all of them. Sodium (Fabric) gives big FPS gains.",
                TipTh = "คัดลอก JVM arguments ไปวางในตัวเปิดเกม (Installations > Edit > More options > JVM arguments) ปิด Minecraft ก่อนใช้การ์ดตั้งค่า FPS 'javaw' ครอบคลุมทุกแอป Java ดังนั้น priority จะมีผลกับทุกตัว มอด Sodium (Fabric) ช่วยเพิ่ม FPS ได้มาก",
            },
            new GameDef("roblox", "Roblox", "\uE7FC", new[] { "RobloxPlayerBeta" })
            {
                PathFinder = () =>
                {
                    var v = Path.Combine(Local, "Roblox", "Versions");
                    var res = new List<string>();
                    if (Directory.Exists(v))
                        foreach (var d in Directory.EnumerateDirectories(v, "version-*"))
                        {
                            var f = Path.Combine(d, "RobloxPlayerBeta.exe");
                            if (File.Exists(f)) res.Add(f);
                        }
                    return res;
                },
                TipEn = "Set Graphics Quality manually (Esc > Settings) and cap FPS. The graphics card is tied to the current Roblox version; re-apply it after Roblox updates. XONE never edits Roblox engine flags (FFlags), because that can get accounts banned.",
                TipTh = "ตั้ง Graphics Quality เองที่ Esc > Settings และจำกัดเฟรม การ์ดกราฟิกผูกกับ Roblox เวอร์ชันปัจจุบัน ต้องกดใช้ใหม่หลัง Roblox อัปเดต XONE ไม่แก้ engine flags (FFlags) ของ Roblox เพราะอาจโดนแบนบัญชี",
            },
            new GameDef("fortnite", "Fortnite", "\uE7FC", new[] { "FortniteClient-Win64-Shipping" })
            {
                AntiCheat = true,
                RelPaths = new[] { @"Epic Games\Fortnite\FortniteGame\Binaries\Win64\FortniteClient-Win64-Shipping.exe" },
                LaunchUri = "com.epicgames.launcher://apps/Fortnite?action=launch&silent=true",
                TipEn = "In-game: Settings > Video > Rendering Mode: Performance, Fullscreen, NVIDIA Reflex On (if available).",
                TipTh = "ในเกม: Settings > Video > Rendering Mode: Performance, Fullscreen, เปิด NVIDIA Reflex (ถ้ามี)",
            },
            new GameDef("apex", "Apex Legends", "\uE7FC", new[] { "r5apex", "r5apex_dx12" })
            {
                AntiCheat = true,
                RelPaths = new[] { @"EA Games\Apex\r5apex.exe" },
                SteamRel = new[] { @"Apex Legends\r5apex.exe" },
                LaunchUri = "steam://rungameid/1172470",
                LaunchOptions = "-novid -high +fps_max unlimited",
                TipEn = "Steam: paste the launch options in Properties > Launch Options. In-game: VSync off, cap FPS a few below your refresh rate if you see tearing.",
                TipTh = "Steam: วางตัวเลือกเปิดเกมที่ Properties > Launch Options ในเกม: ปิด VSync และถ้าภาพฉีกให้จำกัดเฟรมต่ำกว่ารีเฟรชเรตเล็กน้อย",
            },
            new GameDef("lol", "League of Legends", "\uE7FC", new[] { "League of Legends" })
            {
                AntiCheat = true,
                RelPaths = new[] { @"Riot Games\League of Legends\Game\League of Legends.exe" },
                LaunchExeRel = new[] { @"Riot Games\Riot Client\RiotClientServices.exe" },
                TipEn = "In-game: cap FPS to your refresh rate, lower Shadows and Effects if needed. Launch opens the Riot Client; press Play there.",
                TipTh = "ในเกม: จำกัดเฟรมเท่ารีเฟรชเรตจอ ลด Shadows และ Effects ถ้าจำเป็น ปุ่มเปิดเกมจะเปิด Riot Client แล้วกด Play เอง",
            },
            new GameDef("ow2", "Overwatch 2", "\uE7FC", new[] { "Overwatch" })
            {
                AntiCheat = true,
                RelPaths = new[] { @"Overwatch\_retail_\Overwatch.exe" },
                TipEn = "In-game: Reduce Buffering ON, Fullscreen, cap FPS, NVIDIA Reflex On (if available).",
                TipTh = "ในเกม: เปิด Reduce Buffering, Fullscreen, จำกัดเฟรม, เปิด NVIDIA Reflex (ถ้ามี)",
            },
        };
        foreach (var cg in AppState.Current.CustomGames)
            if (File.Exists(cg.ExePath)) list.Add(MakeCustom(cg));
        return list;
    }

    // ---------------- modules per game ----------------

    static string McOptionsFile => Path.Combine(Roaming, ".minecraft", "options.txt");

    static void SetOpt(List<string> lines, string key, string val)
    {
        int i = lines.FindIndex(l => l.StartsWith(key + ":", StringComparison.Ordinal));
        if (i >= 0) lines[i] = key + ":" + val; else lines.Add(key + ":" + val);
    }

    public static List<TweakModule> BuildModules(GameDef g)
    {
        var list = new List<TweakModule>();
        if (g.UsesCatalog) return list;

        var prio = new TweakModule($"game.{g.Id}.prio", $"{g.Name} · High CPU priority",
            "Starts the game with High CPU priority every time.", false, "\uE945")
        {
            InOptimizeAll = false,
            TitleFunc = () => $"{g.Name} · {Loc.T("gm_prio_t")}",
            DescFunc = () => Loc.T("gm_prio_d"),
        };
        foreach (var exe in g.ExeNames)
            prio.RegOps.Add(new RegOp("HKLM",
                $@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\{exe}\PerfOptions",
                "CpuPriorityClass", 3, RegKind.DWord));
        list.Add(prio);

        list.Add(new TweakModule($"game.{g.Id}.gfx", $"{g.Name} · Graphics",
            "Fullscreen optimizations off and GPU set to high performance for this game.", false, "\uE7F4")
        {
            InOptimizeAll = false,
            TitleFunc = () => $"{g.Name} · {Loc.T("gm_gfx_t")}",
            DescFunc = () => Loc.T("gm_gfx_d"),
            DynamicRegOps = () =>
            {
                var paths = GamePaths.Find(g);
                if (paths.Count == 0) throw new InvalidOperationException(Loc.T("gm_notfound"));
                var ops = new List<RegOp>();
                foreach (var p in paths)
                {
                    ops.Add(new RegOp("HKCU", @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers", p,
                        "~ DISABLEDXMAXIMIZEDWINDOWEDMODE", RegKind.String));
                    ops.Add(new RegOp("HKCU", @"Software\Microsoft\DirectX\UserGpuPreferences", p,
                        "GpuPreference=2;", RegKind.String));
                }
                return ops;
            },
        });

        if (g.Id == "minecraft")
        {
            list.Add(new TweakModule("game.minecraft.options", "Minecraft · FPS settings",
                "Edits options.txt for more FPS.", false, "\uE713")
            {
                InOptimizeAll = false,
                TitleFunc = () => "Minecraft · " + Loc.T("gm_mc_t"),
                DescFunc = () => Loc.T("gm_mc_d"),
                ApplyAction = s =>
                {
                    var f = McOptionsFile;
                    if (!File.Exists(f)) throw new InvalidOperationException("options.txt not found: " + f);
                    var bak = f + ".xone.bak";
                    if (!File.Exists(bak)) File.Copy(f, bak);
                    var lines = File.ReadAllLines(f).ToList();
                    foreach (var kv in new[] { ("maxFps", "260"), ("enableVsync", "false"), ("graphicsMode", "0"),
                                               ("fancyGraphics", "false"), ("particles", "2"), ("entityShadows", "false"),
                                               ("renderDistance", "10") })
                        SetOpt(lines, kv.Item1, kv.Item2);
                    File.WriteAllLines(f, lines);
                    return Task.CompletedTask;
                },
                RevertAction = s =>
                {
                    var f = McOptionsFile;
                    var bak = f + ".xone.bak";
                    if (File.Exists(bak)) { File.Copy(bak, f, true); File.Delete(bak); }
                    return Task.CompletedTask;
                },
            });
        }
        return list;
    }

    // ---------------- runtime actions ----------------

    public static List<TweakModule> ModulesFor(GameDef g) =>
        g.UsesCatalog ? Catalog.FiveM : Catalog.GameModules.Where(m => m.Id.StartsWith($"game.{g.Id}.")).ToList();

    public static HashSet<string> GetProcessNames()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in Process.GetProcesses())
        {
            try { set.Add(p.ProcessName); } catch { }
            finally { p.Dispose(); }
        }
        return set;
    }

    public static int SetPriority(GameDef g)
    {
        int n = 0;
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (g.Matches(p.ProcessName) && p.PriorityClass != ProcessPriorityClass.High)
                {
                    p.PriorityClass = ProcessPriorityClass.High;
                    n++;
                }
            }
            catch { }
            finally { p.Dispose(); }
        }
        return n;
    }

    public static async Task<string> BoostAsync(GameDef g)
    {
        Logger.Info($"{g.Name}: boosting...");
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\GameBar", true);
            k.SetValue("AutoGameModeEnabled", 1, RegistryValueKind.DWord);
            k.SetValue("AllowAutoGameMode", 1, RegistryValueKind.DWord);
        }
        catch (Exception ex) { Logger.Warn("Game Mode: " + ex.Message); }

        var cfg = Cfg(g.Id);
        int closedN = 0;
        double ramMb = 0;
        if (cfg.CloseApps)
        {
            var defaults = Boost.Apps.Where(a => a.DefaultChecked).ToList();
            closedN = await Task.Run(() => Boost.Close(defaults));
            Logger.Ok($"{g.Name}: closed {closedN} background process(es).");
        }
        if (cfg.ClearRam)
        {
            var r = await Task.Run(Sys.ClearRam);
            ramMb = r.Item2;
            Logger.Ok($"{g.Name}: RAM trimmed, ~{ramMb:0} MB made available.");
        }
        int boosted = await Task.Run(() => SetPriority(g));
        Logger.Info(boosted > 0
            ? $"{g.Name}: {boosted} process(es) set to High priority."
            : $"{g.Name}: not running yet. Start the game; enable 'Auto-boost' to do this automatically.");
        return string.Format(Loc.T("t_gb_m"), closedN, ramMb.ToString("0"), boosted);
    }

    /// <summary>Called every few seconds: auto-boosts games that just started.</summary>
    public static async Task CheckAsync()
    {
        if (_checking) return;
        _checking = true;
        try
        {
            var names = await Task.Run(GetProcessNames);
            foreach (var g in Games.ToList())
            {
                bool run = names.Any(g.Matches);
                RunningState.TryGetValue(g.Id, out bool was);
                if (run && !was)
                {
                    RunningState[g.Id] = true;
                    Logger.Ok($"{g.Name} detected.");
                    if (Cfg(g.Id).AutoBoost)
                    {
                        var summary = await BoostAsync(g);
                        Toast.Info(string.Format(Loc.T("t_auto_boost"), g.Name), summary);
                    }
                }
                else if (!run && was)
                {
                    RunningState[g.Id] = false;
                    Logger.Info($"{g.Name} closed.");
                }
            }
        }
        catch { }
        finally { _checking = false; }
    }

    public static bool Launch(GameDef g)
    {
        try
        {
            string? target = g.LaunchUri;
            if (target == null)
                foreach (var rel in g.LaunchExeRel)
                {
                    var f = GamePaths.FindOne(rel);
                    if (f != null) { target = f; break; }
                }
            if (target == null) { Logger.Warn($"{g.Name}: launcher not found. Start it manually once."); return false; }
            // started through Explorer so the game runs with normal (non-admin) rights
            var arg = target.Contains("://") ? target : $"\"{target}\"";
            Process.Start(new ProcessStartInfo("explorer.exe", arg) { UseShellExecute = true });
            Logger.Ok($"{g.Name}: launching...");
            return true;
        }
        catch (Exception ex) { Logger.Error($"Launch {g.Name}: {ex.Message}"); return false; }
    }

    public static GameDef? AddCustom(string exePath)
    {
        var name = Path.GetFileNameWithoutExtension(exePath);
        var cg = new CustomGame { Name = name, ExePath = exePath };
        var def = MakeCustom(cg);
        if (Games.Any(x => x.Id == def.Id)) { Logger.Warn($"{name} is already in the list."); return null; }
        AppState.Current.CustomGames.Add(cg);
        AppState.Current.Save();
        Games.Add(def);
        Catalog.AddGameModules(def);
        Logger.Ok($"Game added: {name}");
        return def;
    }

    public static bool RemoveCustom(GameDef def)
    {
        if (ModulesFor(def).Any(m => m.IsActive))
        {
            Logger.Warn($"{def.Name}: revert its active modules first, then remove the game.");
            return false;
        }
        Games.Remove(def);
        AppState.Current.CustomGames.RemoveAll(c => "custom_" + new string(c.Name.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant() == def.Id);
        AppState.Current.Save();
        Catalog.RemoveGameModules(def.Id);
        Logger.Info($"Game removed: {def.Name}");
        return true;
    }
}
