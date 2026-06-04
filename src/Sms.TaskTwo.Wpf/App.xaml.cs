using System.Windows;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Sms.Environment;
using Sms.Environment.Linux;
using Sms.Environment.Windows;
using Sms.TaskTwo.Core.DependencyInjection;
using Sms.TaskTwo.Core.Logging;
using Sms.TaskTwo.ViewModels;
using Sms.TaskTwo.Wpf.Views;

namespace Sms.TaskTwo.Wpf;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    private void OnStartup(object sender, StartupEventArgs e)
    {
        Services = ConfigureServices();
        var mainViewModel = Services.GetRequiredService<MainWindowViewModel>();
        MainWindow = new MainWindow(mainViewModel);
        MainWindow.Show();
    }

    private void OnExit(object sender, ExitEventArgs e)
    {
        if (Services.GetService<ConsoleLog>() is IDisposable log)
        {
            log.Dispose();
        }
    }

    private static IServiceProvider ConfigureServices()
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<IEnvironmentVariableStore>(CreateEnvironmentStore);
        services.AddTaskTwoCore(configuration);
        services.AddSingleton<MainWindowViewModel>();

        return services.BuildServiceProvider();
    }

    private static IEnvironmentVariableStore CreateEnvironmentStore(IServiceProvider _) =>
        OperatingSystem.IsWindows()
            ? new WindowsEnvironmentVariableStore()
            : new LinuxEnvironmentVariableStore();
}
