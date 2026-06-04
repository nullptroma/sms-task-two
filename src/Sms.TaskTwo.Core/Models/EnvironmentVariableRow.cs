namespace Sms.TaskTwo.Core.Models;

public sealed class EnvironmentVariableRow
{
    public required string Field { get; init; }

    public required string Value { get; init; }

    public required string Comment { get; init; }

    public bool IsFromAppSettings { get; init; }

    public bool IsCustom { get; init; }

    public bool IsPersistedInUserStore { get; init; }
}
