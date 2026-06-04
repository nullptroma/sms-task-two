using System.Windows;
using Sms.TaskTwo.ViewModels;

namespace Sms.TaskTwo.Wpf.Views;

public partial class MainWindow : Window
{
    public MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
