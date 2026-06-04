namespace Sms.TaskTwo.Core.Configuration;

public sealed class LoggingOptions
{
    public const string SectionName = "Logging";

    public string LogDirectory { get; init; } = "logs";
}
