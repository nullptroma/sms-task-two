using System.ComponentModel;
using Avalonia.Controls;
using Sms.TaskTwo.ViewModels;

namespace Sms.TaskTwo.Avalonia.Views;

public partial class MainWindow : Window
{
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

        ApplyRowClasses(e.Row, row);

        PropertyChangedEventHandler? handler = null;
        handler = (_, args) =>
        {
            if (args.PropertyName is nameof(EnvironmentVariableRowViewModel.UseUserStore))
            {
                ApplyRowClasses(e.Row, row);
            }
        };

        row.PropertyChanged += handler;
        e.Row.DetachedFromVisualTree += (_, _) => row.PropertyChanged -= handler;
    }

    private static void ApplyRowClasses(DataGridRow gridRow, EnvironmentVariableRowViewModel row)
    {
        gridRow.Classes.Set("appSettings", row.IsFromAppSettings);
        gridRow.Classes.Set("custom", row.IsCustom);
        gridRow.Classes.Set("userStore", row.UseUserStore);
    }
}
