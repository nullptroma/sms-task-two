using System.Runtime.Versioning;
using Microsoft.Win32;
using Sms.Environment;

namespace Sms.Environment.Windows;

[SupportedOSPlatform("windows")]
public sealed class WindowsEnvironmentVariableStore : IEnvironmentVariableStore
{
    private const string EnvironmentKeyPath = "Environment";

    public string? Get(string name) =>
        GetUserPersistedValue(name)
        ?? System.Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.Process);

    public string? GetUserPersistedValue(string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(EnvironmentKeyPath);
        return key?.GetValue(name) as string;
    }

    public void Set(string name, string value)
    {
        using var key = Registry.CurrentUser.OpenSubKey(EnvironmentKeyPath, writable: true)
            ?? Registry.CurrentUser.CreateSubKey(EnvironmentKeyPath, writable: true);
        key.SetValue(name, value, RegistryValueKind.ExpandString);
    }

    public bool Exists(string name) => Get(name) is not null;

    public IReadOnlyDictionary<string, string> GetAll(IEnumerable<string> names)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var name in names)
        {
            var value = Get(name);
            if (value is not null)
            {
                result[name] = value;
            }
        }

        return result;
    }

    public IReadOnlyDictionary<string, string> GetProcessEnvironment() =>
        ToDictionary(System.Environment.GetEnvironmentVariables(EnvironmentVariableTarget.Process));

    public IReadOnlyDictionary<string, string> GetUserPersistedEnvironment()
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        using var key = Registry.CurrentUser.OpenSubKey(EnvironmentKeyPath);
        if (key is null)
        {
            return result;
        }

        foreach (var name in key.GetValueNames())
        {
            if (key.GetValue(name) is string value)
            {
                result[name] = value;
            }
        }

        return result;
    }

    public bool IsPersistedInUserStore(string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(EnvironmentKeyPath);
        return key?.GetValue(name) is not null;
    }

    public void RemoveFromUserStore(string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(EnvironmentKeyPath, writable: true);
        key?.DeleteValue(name, throwOnMissingValue: false);
    }

    private static Dictionary<string, string> ToDictionary(System.Collections.IDictionary source)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string key in source.Keys)
        {
            result[key] = source[key]?.ToString() ?? string.Empty;
        }

        return result;
    }
}
