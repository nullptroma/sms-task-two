namespace Sms.Environment;

public sealed class EnvironmentReloadResult
{
    public required bool Success { get; init; }

    public required string Message { get; init; }
}
