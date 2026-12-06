using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;

namespace CsvExcelToolbox.App.Views;

/// <summary>
/// Gives a <see cref="TableView"/> one column for each name in a list. The rows are string arrays, so each column
/// shows the cell at its index. Columns are as wide as their first rows need, within limits.
/// </summary>
public static class TableColumns
{
    private const int SampleRows = 200;
    private const double CharacterWidth = 7.4;
    private const double Padding = 28;
    private const double MinWidth = 64;
    private const double MaxWidth = 380;

    public static readonly AttachedProperty<IReadOnlyList<string>?> NamesProperty =
        AvaloniaProperty.RegisterAttached<TableView, IReadOnlyList<string>?>("Names", typeof(TableColumns));

    static TableColumns()
    {
        NamesProperty.Changed.AddClassHandler<TableView>((table, e) => Rebuild(table, e.NewValue as IReadOnlyList<string>));
        ItemsControl.ItemsSourceProperty.Changed.AddClassHandler<TableView>((table, _) => UpdateWidths(table));
    }

    public static IReadOnlyList<string>? GetNames(TableView table) => table.GetValue(NamesProperty);

    public static void SetNames(TableView table, IReadOnlyList<string>? value) => table.SetValue(NamesProperty, value);

    private static void Rebuild(TableView table, IReadOnlyList<string>? names)
    {
        table.Columns.Clear();
        if (names is null)
        {
            return;
        }
        for (var i = 0; i < names.Count; i++)
        {
            table.Columns.Add(new TableViewColumn
            {
                Header = names[i],
                Binding = new ReflectionBinding($"[{i}]") { Mode = BindingMode.OneTime },
                MinWidth = MinWidth,
            });
        }
        UpdateWidths(table);
    }

    private static void UpdateWidths(TableView table)
    {
        if (GetNames(table) is not { } names || table.Columns.Count != names.Count)
        {
            return;
        }
        var rows = (table.ItemsSource as IEnumerable<string[]>)?.Take(SampleRows).ToArray() ?? [];
        for (var i = 0; i < names.Count; i++)
        {
            var longest = names[i].Length;
            foreach (var row in rows)
            {
                if (i < row.Length)
                {
                    longest = Math.Max(longest, FirstLineLength(row[i]));
                }
            }
            table.Columns[i].Width = new GridLength(Math.Clamp((longest * CharacterWidth) + Padding, MinWidth, MaxWidth));
        }
    }

    private static int FirstLineLength(string text)
    {
        var end = text.AsSpan().IndexOfAny('\r', '\n');
        return end < 0 ? text.Length : end;
    }
}
