using CommunityToolkit.Mvvm.ComponentModel;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Tables;

public sealed record TableFilterOption(string? Value, string Label)
{
    public override string ToString() => Label;
}

public sealed partial class TableFilter(string label, int column) : ObservableObject
{
    private bool _isUpdating;

    public event EventHandler? Changed;

    public string Label { get; } = label;
    public int Column { get; } = column;

    [ObservableProperty]
    public partial IReadOnlyList<TableFilterOption> Options { get; private set; } = [];

    [ObservableProperty]
    public partial TableFilterOption? Selected { get; set; }

    public bool IsOn => Selected?.Value is not null;

    public bool Accepts(IReadOnlyList<TableCell> cells) => Selected?.Value is not { } value || cells[Column].Values.Contains(value);

    public void Update(IEnumerable<IReadOnlyList<TableCell>> rows)
    {
        var values = rows.SelectMany(r => r[Column].Values).GroupBy(v => v).OrderBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase).ToList();
        List<TableFilterOption> options = [new(null, $"{Label}: {Strings.FilterAll}"), .. values.Select(g => new TableFilterOption(g.Key, $"{g.Key} ({g.Count()})"))];
        var chosen = Selected?.Value;
        _isUpdating = true;
        if (!options.SequenceEqual(Options)) Options = options;
        Selected = Options.FirstOrDefault(o => o.Value == chosen) ?? Options[0];
        _isUpdating = false;
    }

    public bool IsUseful => Options.Count > 2;

    public void Clear()
    {
        _isUpdating = true;
        Selected = Options.FirstOrDefault();
        _isUpdating = false;
    }

    partial void OnOptionsChanged(IReadOnlyList<TableFilterOption> value) => OnPropertyChanged(nameof(IsUseful));

    partial void OnSelectedChanged(TableFilterOption? value)
    {
        if (!_isUpdating && value is not null) Changed?.Invoke(this, EventArgs.Empty);
    }
}
