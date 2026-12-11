namespace XoneUncrownedKings;

public sealed class JunkItem : ObservableObject
{
    public JunkItem(string key, string[] paths)
    {
        Key = key; Paths = paths;
        Loc.Changed += () => Raise(nameof(Name));
    }
    public string Key { get; }
    public string[] Paths { get; }
    public bool NeedsWuStop { get; init; }
    public bool IsRecycle { get; init; }
    public string Name => Loc.T(Key);

    bool _sel = true;
    public bool IsSelected { get => _sel; set => Set(ref _sel, value); }

    long _size = -1;
    public long Size { get => _size; set { if (Set(ref _size, value)) Raise(nameof(SizeText)); } }
    public string SizeText => IsRecycle || _size < 0 ? "—"
        : _size >= 1073741824 ? $"{_size / 1073741824.0:0.00} GB" : $"{_size / 1048576.0:0.0} MB";
}

public sealed class HwItem : ObservableObject
{
    public HwItem(string key, string value)
    {
        Key = key; Value = value;
        Loc.Changed += () => Raise(nameof(Label));
    }
    public string Key { get; }
    public string Value { get; }
    public string Label => Loc.T(Key);
}

public sealed class ReportRow : ObservableObject
{
    public ReportRow(string key, string before, string after, string change)
    {
        Key = key; Before = before; After = after; Change = change;
        Loc.Changed += () => Raise(nameof(Label));
    }
    public string Key { get; }
    public string Before { get; }
    public string After { get; }
    public string Change { get; }
    public string Label => Loc.T(Key);
}

public sealed class ProfileCard : ObservableObject
{
    public ProfileCard(string id, string titleKey, string descKey, List<string> ids, bool isCustom = false)
    {
        Id = id; TitleKey = titleKey; DescKey = descKey; Ids = ids; IsCustom = isCustom;
        Loc.Changed += () => { Raise(nameof(Title)); Raise(nameof(Description)); Raise(nameof(CountText)); };
    }
    public string Id { get; }
    public string TitleKey { get; }
    public string DescKey { get; }
    public List<string> Ids { get; set; }
    public bool IsCustom { get; }
    public string Title => Loc.T(TitleKey);
    public string Description => Loc.T(DescKey);
    public string CountText => $"{Ids.Count} {Loc.T("modules_word")}";
    public void RefreshCount() => Raise(nameof(CountText));
}
