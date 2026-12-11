using System.Windows;
using System.Windows.Controls;

namespace XoneUncrownedKings;

public partial class ProfilesPage : UserControl
{
    readonly List<ProfileCard> _cards;
    bool _busy;

    public ProfilesPage()
    {
        InitializeComponent();
        _cards = new List<ProfileCard>
        {
            new ProfileCard("max", "prof_max_t", "prof_max_d", new List<string>
            {
                "pc.input", "pc.cpu", "pc.priority", "pc.timer", "pc.power", "pc.devpower", "pc.gpu", "pc.bgapps", "pc.visual",
                "net.tcp", "net.nagle", "net.adapter", "net.qos", "net.do",
                "sys.clean", "sys.startdelay", "sys.telemetry", "sys.tips",
                "fivem.priority", "fivem.fso"
            }),
            new ProfileCard("bal", "prof_bal_t", "prof_bal_d", new List<string>
            {
                "pc.input", "pc.cpu", "pc.priority", "pc.gpu", "pc.bgapps",
                "net.tcp", "net.adapter", "net.do", "sys.clean", "sys.tips"
            }),
            new ProfileCard("lap", "prof_lap_t", "prof_lap_d", new List<string>
            {
                "pc.input", "pc.bgapps", "net.adapter", "net.do",
                "sys.clean", "sys.startdelay", "sys.telemetry", "sys.tips"
            }),
            new ProfileCard("cus", "prof_cus_t", "prof_cus_d", new List<string>(AppState.Current.CustomProfile), true),
        };
        Cards.ItemsSource = _cards;
    }

    async void ApplyProfile_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || (sender as FrameworkElement)?.DataContext is not ProfileCard card) return;
        if (card.Ids.Count == 0)
        {
            Logger.Warn("This profile is empty. Press 'Save current' first.");
            Toast.Warn(card.Title, Loc.T("t_profile_empty"));
            return;
        }

        var toApply = Catalog.Core.Where(m => card.Ids.Contains(m.Id) && (m.OneShot || !m.IsActive)).ToList();
        var toRevert = Catalog.Core.Where(m => !card.Ids.Contains(m.Id) && m.IsActive).ToList();

        var msg = string.Format(Loc.T("msg_profile_q"), card.Title, toApply.Count, toRevert.Count);
        if (MessageBox.Show(msg, card.Title, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

        _busy = true;
        int total = toRevert.Count + toApply.Count, i = 0, ok = 0, fail = 0;
        var toast = Toast.Busy(card.Title, $"0/{total}");
        Engine.EnterBatch();
        try
        {
            Logger.Info($"Profile '{card.Title}': reverting {toRevert.Count}, applying {toApply.Count}...");
            foreach (var m in toRevert)
            {
                toast.Update(card.Title, $"{++i}/{total}: {m.Title}");
                if (await Engine.RevertAsync(m, true)) ok++; else fail++;
            }
            foreach (var m in toApply)
            {
                toast.Update(card.Title, $"{++i}/{total}: {m.Title}");
                if (await Engine.ApplyAsync(m, true)) ok++; else fail++;
            }
            Logger.Ok($"Profile '{card.Title}' applied.");
        }
        finally
        {
            Engine.ExitBatch();
            _busy = false;
        }
        var result = string.Format(Loc.T("toast_batch_result"), ok, fail);
        if (fail == 0) toast.Done(card.Title + " · " + Loc.T("t_profile_done"), result);
        else if (ok == 0) toast.Fail(card.Title, result);
        else toast.Warn(card.Title, result);
    }

    void Save_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not ProfileCard card) return;
        card.Ids = Catalog.Core.Where(m => m.IsActive).Select(m => m.Id).ToList();
        AppState.Current.CustomProfile = new List<string>(card.Ids);
        AppState.Current.Save();
        card.RefreshCount();
        Logger.Ok($"Saved {card.Ids.Count} active module(s) to 'My Profile'.");
        Toast.Ok(card.Title, string.Format(Loc.T("t_profile_saved"), card.Ids.Count));
    }
}
