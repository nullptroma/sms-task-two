namespace Sms.TaskTwo.Core.Configuration;

public sealed class EnvironmentVariablesOptions
{
    public const string SectionName = "EnvironmentVariables";

    public string[] Names { get; init; } = [];

    public string CommentsVariableName { get; init; } = "SMS_TASK_TWO_COMMENTS";

    public string CustomVariablesVariableName { get; init; } = "SMS_TASK_TWO_CUSTOM_VARS";

    public Dictionary<string, string> Defaults { get; init; } = new(StringComparer.Ordinal);
}
