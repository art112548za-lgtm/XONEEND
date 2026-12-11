using System.Windows;
using System.Windows.Controls;

namespace XoneUncrownedKings;

public partial class ReportPage : UserControl
{
    bool _busy;

    public ReportPage()
    {
        InitializeComponent();
        Build();
        Loc.Changed += Build;
    }

    void Build()
    {
        var st = AppState.Current;
        var rows = new List<ReportRow>();
        foreach (var key in MeasureTools.Keys)
        {
            bool hb = st.ReportBefore.TryGetValue(key, out var b);
            bool ha = st.ReportAfter.TryGetValue(key, out var a);
            rows.Add(new ReportRow(key,
                hb ? MeasureTools.Fmt(b) : "—",
                ha ? MeasureTools.Fmt(a) : "—",
                hb && ha ? MeasureTools.Change(b, a) : "—"));
        }
        RowsList.ItemsSource = rows;
    }

    async Task MeasureAsync(bool before)
    {
        if (_busy) { Toast.Warn(Loc.T("toast_busy"), Loc.T("toast_busy_m")); return; }
        _busy = true;
        BeforeBtn.IsEnabled = AfterBtn.IsEnabled = ClearBtn.IsEnabled = false;
        StatusText.Text = Loc.T("rep_measuring");
        string title = Loc.T(before ? "btn_m_before" : "btn_m_after");
        var toast = Toast.Busy(title, Loc.T("rep_measuring"));
        try
        {
            Logger.Info(before ? "Measuring BEFORE values..." : "Measuring AFTER values...");
            var d = await MeasureTools.TakeAsync();
            var st = AppState.Current;
            if (before) { st.ReportBefore = d; st.ReportBeforeTime = DateTime.Now.ToString("g"); }
            else { st.ReportAfter = d; st.ReportAfterTime = DateTime.Now.ToString("g"); }
            st.Save();
            Build();
            Logger.Ok("Measurement saved.");
            string ping = d.TryGetValue("met_ping", out var p) && p >= 0 ? $"ping {p:0.#} ms" : "";
            toast.Done(title, Loc.T("t_meas_done") + (ping.Length > 0 ? " · " + ping : ""));
        }
        catch (Exception ex)
        {
            Logger.Error("Measure: " + ex.Message);
            toast.Fail(title, ex.Message);
        }
        finally
        {
            _busy = false;
            BeforeBtn.IsEnabled = AfterBtn.IsEnabled = ClearBtn.IsEnabled = true;
            var st = AppState.Current;
            StatusText.Text = st.ReportBeforeTime == "" && st.ReportAfterTime == ""
                ? Loc.T("rep_hint")
                : $"{Loc.T("rep_before_at")}: {(st.ReportBeforeTime == "" ? "—" : st.ReportBeforeTime)}   ·   {Loc.T("rep_after_at")}: {(st.ReportAfterTime == "" ? "—" : st.ReportAfterTime)}";
        }
    }

    async void Before_Click(object sender, RoutedEventArgs e) => await MeasureAsync(true);
    async void After_Click(object sender, RoutedEventArgs e) => await MeasureAsync(false);

    void Clear_Click(object sender, RoutedEventArgs e)
    {
        var st = AppState.Current;
        st.ReportBefore = new(); st.ReportAfter = new();
        st.ReportBeforeTime = ""; st.ReportAfterTime = "";
        st.Save();
        Build();
        StatusText.Text = Loc.T("rep_hint");
        Toast.Info(Loc.T("t_cleared"));
    }
}
