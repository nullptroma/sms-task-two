using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Sms.TaskTwo.ViewModels;

namespace Sms.TaskTwo.Wpf.Views;

public partial class MainWindow : Window
{
    private static readonly Brush AppSettingsBrush = new SolidColorBrush(Color.FromRgb(0xE3, 0xF2, 0xFD));
    private static readonly Brush CustomBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xF8, 0xE1));
    private static readonly Brush AppSettingsUserStoreBrush = new SolidColorBrush(Color.FromRgb(0xC8, 0xE6, 0xC9));
    private static readonly Brush UserStoreBorderBrush = new SolidColorBrush(Color.FromRgb(0x2E, 0x7D, 0x32));
    private static readonly Brush DefaultRowBrush = Brushes.White;

    private readonly Dictionary<EnvironmentVariableRowViewModel, DataGridRow> _gridRows = new();

    public MainWindow()
    {
        InitializeComponent();
    }

    public MainWindow(MainWindowViewModel viewModel) : this()
    {
        DataContext = viewModel;
    }

    private void OnLoadingRow(object sender, DataGridRowEventArgs e)
    {
        if (e.Row.DataContext is not EnvironmentVariableRowViewModel row)
        {
            return;
        }

        if (_gridRows.TryGetValue(row, out var previousRow) && previousRow != e.Row)
        {
            UnsubscribeRow(previousRow, row);
        }

        _gridRows[row] = e.Row;
        ApplyRowStyle(e.Row, row);

        row.RowAppearanceChanged -= OnRowAppearanceChanged;
        row.RowAppearanceChanged += OnRowAppearanceChanged;

        e.Row.DataContextChanged -= OnRowDataContextChanged;
        e.Row.DataContextChanged += OnRowDataContextChanged;
    }

    private void OnUnloadingRow(object sender, DataGridRowEventArgs e)
    {
        var row = _gridRows.FirstOrDefault(pair => pair.Value == e.Row).Key;
        if (row is null)
        {
            return;
        }

        UnsubscribeRow(e.Row, row);
        _gridRows.Remove(row);
    }

    private void UnsubscribeRow(DataGridRow gridRow, EnvironmentVariableRowViewModel row)
    {
        row.RowAppearanceChanged -= OnRowAppearanceChanged;
        gridRow.DataContextChanged -= OnRowDataContextChanged;
    }

    private void OnRowDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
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

        UnsubscribeRow(gridRow, row);
        _gridRows.Remove(row);
    }

    private void OnRowAppearanceChanged(object? sender, EventArgs e)
    {
        if (sender is not EnvironmentVariableRowViewModel row)
        {
            return;
        }

        if (_gridRows.TryGetValue(row, out var gridRow))
        {
            ApplyRowStyle(gridRow, row);
        }
    }

    private static void ApplyRowStyle(DataGridRow gridRow, EnvironmentVariableRowViewModel row)
    {
        if (row.IsFromAppSettings && row.UseUserStore)
        {
            gridRow.Background = AppSettingsUserStoreBrush;
        }
        else if (row.IsFromAppSettings)
        {
            gridRow.Background = AppSettingsBrush;
        }
        else if (row.IsCustom)
        {
            gridRow.Background = CustomBrush;
        }
        else
        {
            gridRow.Background = DefaultRowBrush;
        }

        if (row.UseUserStore)
        {
            gridRow.BorderBrush = UserStoreBorderBrush;
            gridRow.BorderThickness = new Thickness(0, 0, 0, 2);
        }
        else
        {
            gridRow.BorderBrush = Brushes.Transparent;
            gridRow.BorderThickness = new Thickness(0);
        }
    }
}
