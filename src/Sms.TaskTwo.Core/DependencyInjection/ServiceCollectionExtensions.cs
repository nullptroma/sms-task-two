using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Sms.TaskTwo.Core.Configuration;
using Sms.TaskTwo.Core.Logging;
using Sms.TaskTwo.Core.Services;

namespace Sms.TaskTwo.Core.DependencyInjection;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddTaskTwoCore(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<EnvironmentVariablesOptions>(
            configuration.GetSection(EnvironmentVariablesOptions.SectionName));
        services.Configure<LoggingOptions>(
            configuration.GetSection(LoggingOptions.SectionName));

        services.AddSingleton(CreateConsoleLog);
        services.AddSingleton<EnvironmentVariablesService>();

        return services;
    }

    private static ConsoleLog CreateConsoleLog(IServiceProvider serviceProvider)
    {
        var options = serviceProvider.GetRequiredService<IOptions<LoggingOptions>>().Value;
        Directory.CreateDirectory(options.LogDirectory);
        var fileName = Path.Combine(
            options.LogDirectory,
            $"test-sms-wpf-app-{DateTime.Now:yyyyMMdd}.log");
        return ConsoleLog.Open(fileName);
    }
}
