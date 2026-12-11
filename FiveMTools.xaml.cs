using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;

namespace XoneUncrownedKings;

public partial class FiveMTools : UserControl
{
    public FiveMTools() { InitializeComponent(); }

    static string FiveMRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FiveM");
    static string LogsDir => Path.Combine(Sys.FiveMAppDir, "logs");
    static string GtaDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Rockstar Games", "GTA V");
    static string GtaSettings => Path.Combine(GtaDir, "settings.xml");

    void Launch_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var exe = Path.Combine(FiveMRoot, "FiveM.exe");
            if (!File.Exists(exe))
            {
                Logger.Warn("FiveM.exe not found. Install FiveM first.");
                Toast.Err("FiveM", string.Format(Loc.T("t_launch_fail"), "FiveM"));
                return;
            }
            // started through Explorer so the game runs with normal (non-admin) rights
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{exe}\"") { UseShellExecute = true });
            Logger.Ok("FiveM launched.");
            Toast.Ok("FiveM", string.Format(Loc.T("t_launching"), "FiveM"));
        }
        catch (Exception ex) { Logger.Error("Launch FiveM: " + ex.Message); Toast.Err("FiveM", ex.Message); }
    }

    void Logs_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!Directory.Exists(LogsDir)) { Logger.Warn("FiveM logs folder not found."); Toast.Warn(Loc.T("btn_logs"), Loc.T("t_not_found")); return; }
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{LogsDir}\"") { UseShellExecute = true });
            Toast.Info(Loc.T("btn_logs"), Loc.T("t_opened"));
        }
        catch (Exception ex) { Logger.Error(ex.Message); Toast.Err(Loc.T("btn_logs"), ex.Message); }
    }

    void LastLog_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!Directory.Exists(LogsDir)) { Logger.Warn("FiveM logs folder not found."); Toast.Warn(Loc.T("btn_lastlog"), Loc.T("t_not_found")); return; }
            var newest = new DirectoryInfo(LogsDir).GetFiles().OrderByDescending(f => f.LastWriteTime).FirstOrDefault();
            if (newest == null) { Logger.Warn("No FiveM logs yet."); Toast.Warn(Loc.T("btn_lastlog"), Loc.T("t_not_found")); return; }
            Process.Start(new ProcessStartInfo(newest.FullName) { UseShellExecute = true });
            Toast.Info(Loc.T("btn_lastlog"), newest.Name);
        }
        catch (Exception ex) { Logger.Error(ex.Message); Toast.Err(Loc.T("btn_lastlog"), ex.Message); }
    }

    void Backup_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!File.Exists(GtaSettings)) { Logger.Warn("GTA V settings.xml not found: " + GtaSettings); Toast.Warn(Loc.T("btn_bak"), Loc.T("t_not_found")); return; }
            var dest = GtaSettings + ".xone-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".bak";
            File.Copy(GtaSettings, dest, true);
            Logger.Ok("GTA V settings backed up: " + Path.GetFileName(dest));
            Toast.Ok(Loc.T("btn_bak"), Loc.T("t_backup_done"));
        }
        catch (Exception ex) { Logger.Error("Backup: " + ex.Message); Toast.Err(Loc.T("btn_bak"), ex.Message); }
    }

    void Restore_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!Directory.Exists(GtaDir)) { Logger.Warn("GTA V settings folder not found."); Toast.Warn(Loc.T("btn_rest_bak"), Loc.T("t_not_found")); return; }
            var latest = new DirectoryInfo(GtaDir).GetFiles("settings.xml.xone-*.bak")
                .OrderByDescending(f => f.LastWriteTime).FirstOrDefault();
            if (latest == null) { Logger.Warn("No XONE backup found. Press 'Backup GTA settings' first."); Toast.Warn(Loc.T("btn_rest_bak"), Loc.T("t_not_found")); return; }
            if (File.Exists(GtaSettings))
                File.Copy(GtaSettings, GtaSettings + ".xone-prerestore.bak", true);
            File.Copy(latest.FullName, GtaSettings, true);
            Logger.Ok("GTA V settings restored from " + latest.Name);
            Toast.Ok(Loc.T("btn_rest_bak"), Loc.T("t_restore_done"));
        }
        catch (Exception ex) { Logger.Error("Restore: " + ex.Message); Toast.Err(Loc.T("btn_rest_bak"), ex.Message); }
    }

    async void Clean_Click(object sender, RoutedEventArgs e)
    {
        var name = (string)((FrameworkElement)sender).Tag;
        var dir = Path.Combine(Sys.FiveMAppDir, "data", name);
        if (!Directory.Exists(dir))
        {
            Logger.Warn($"{name}: folder not found (nothing to clean).");
            Toast.Warn(name, Loc.T("t_not_found"));
            return;
        }
        var toast = Toast.Busy(name, "...");
        long freed = await Task.Run(() => Sys.CleanDir(dir));
        Logger.Ok($"{name} cleaned: {freed / 1048576.0:0.0} MB.");
        toast.Done(name, string.Format(Loc.T("t_cache_cleaned"), name, $"{freed / 1048576.0:0.0}"));
    }
}
