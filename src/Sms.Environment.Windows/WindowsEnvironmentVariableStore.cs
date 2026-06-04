using System.Runtime.InteropServices;
using Microsoft.Win32;
using Sms.Environment;

namespace Sms.Environment.Windows;

public sealed class WindowsEnvironmentVariableStore : IEnvironmentVariableStore
{
    private const int HWND_BROADCAST = 0xffff;
    private const int WM_SETTINGCHANGE = 0x001A;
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
        System.Environment.SetEnvironmentVariable(name, value, EnvironmentVariableTarget.Process);
        BroadcastEnvironmentChange();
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
        System.Environment.SetEnvironmentVariable(name, null, EnvironmentVariableTarget.Process);
        BroadcastEnvironmentChange();
    }

    public EnvironmentReloadResult ReloadEnvironment()
    {
        var variables = GetUserPersistedEnvironment();
        foreach (var pair in variables)
        {
            System.Environment.SetEnvironmentVariable(pair.Key, pair.Value, EnvironmentVariableTarget.Process);
        }

        BroadcastEnvironmentChange();

        return new EnvironmentReloadResult
        {
            Success = true,
            Message = variables.Count == 0
                ? "Пользовательских переменных для применения нет."
                : $"Применено {variables.Count} переменных к текущему процессу и отправлено WM_SETTINGCHANGE для других приложений.",
        };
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

    private static void BroadcastEnvironmentChange()
    {
        try
        {
            _ = NativeMethods.SendMessageTimeout(
                HWND_BROADCAST,
                WM_SETTINGCHANGE,
                IntPtr.Zero,
                "Environment",
                0,
                1000,
                out _);
        }
        catch
        {
            // Non-critical: new processes still see updated registry values.
        }
    }

    private static class NativeMethods
    {
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern IntPtr SendMessageTimeout(
            int hWnd,
            int msg,
            IntPtr wParam,
            string lParam,
            int fuFlags,
            int uTimeout,
            out IntPtr lpdwResult);
    }
}
