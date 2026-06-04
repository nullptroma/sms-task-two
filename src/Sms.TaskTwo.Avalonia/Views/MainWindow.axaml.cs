using Avalonia.Controls;
using Avalonia.Interactivity;
using Sms.TaskTwo.ViewModels;

namespace Sms.TaskTwo.Avalonia.Views;

public partial class MainWindow : Window
{
    private readonly Dictionary<EnvironmentVariableRowViewModel, DataGridRow> _gridRows = new();

    public MainWindow()
    {
        InitializeComponent();
    }

    public MainWindow(object dataContext) : this()
    {
        DataContext = dataContext;
    }

    private void OnLoadingRow(object? sender, DataGridRowEventArgs e)
    {
        if (e.Row.DataContext is not EnvironmentVariableRowViewModel row)
        {
            return;
        }

        if (_gridRows.TryGetValue(row, out var previousRow) && previousRow != e.Row)
        {
            previousRow.DataContextChanged -= OnRowDataContextChanged;
        }

        _gridRows[row] = e.Row;
        ApplyRowClasses(e.Row, row);

        row.RowAppearanceChanged -= OnRowAppearanceChanged;
        row.RowAppearanceChanged += OnRowAppearanceChanged;

        e.Row.DataContextChanged -= OnRowDataContextChanged;
        e.Row.DataContextChanged += OnRowDataContextChanged;
    }

    private void OnRowDataContextChanged(object? sender, EventArgs e)
    {
        if (sender is not DataGridRow gridRow)
        {
            return;
        }

        var row = _gridRows.FirstOrDefault(pair => pair.Value == gridRow).Key;
        if (row is null)
        {
            return;
        }

        row.RowAppearanceChanged -= OnRowAppearanceChanged;
        _gridRows.Remove(row);
        gridRow.DataContextChanged -= OnRowDataContextChanged;
    }

    private void OnRowAppearanceChanged(object? sender, EventArgs e)
    {
        if (sender is not EnvironmentVariableRowViewModel row)
        {
            return;
        }

        if (_gridRows.TryGetValue(row, out var gridRow))
        {
            ApplyRowClasses(gridRow, row);
        }
    }

    private static void ApplyRowClasses(DataGridRow gridRow, EnvironmentVariableRowViewModel row)
    {
        gridRow.Classes.Remove("appSettings");
        gridRow.Classes.Remove("custom");
        gridRow.Classes.Remove("userStore");

        if (row.IsFromAppSettings)
        {
            gridRow.Classes.Add("appSettings");
        }

        if (row.IsCustom)
        {
            gridRow.Classes.Add("custom");
        }

        if (row.IsPersistedInUserStore)
        {
            gridRow.Classes.Add("userStore");
        }
    }

    private void OnMinimizeClick(object? sender, RoutedEventArgs e) =>
        WindowState = WindowState.Minimized;

    private void OnCloseClick(object? sender, RoutedEventArgs e) =>
        Close();
}
