using System.Diagnostics;
using Sms.Environment;

namespace Sms.Environment.Linux;

public sealed class LinuxEnvironmentVariableStore : IEnvironmentVariableStore
{
    private const string ManagedFileName = "99-sms-task-two.conf";
    private const int SystemctlBatchSize = 32;

    private readonly string _managedFilePath;
    private readonly string _environmentDirectory;

    public LinuxEnvironmentVariableStore()
        : this(
            Path.Combine(
                System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile),
                ".config",
                "environment.d"),
            ManagedFileName)
    {
    }

    internal LinuxEnvironmentVariableStore(string environmentDirectory, string managedFileName)
    {
        _environmentDirectory = environmentDirectory;
        _managedFilePath = Path.Combine(environmentDirectory, managedFileName);
    }

    public string? Get(string name)
    {
        var fromFiles = LoadMergedFromDirectory();
        if (fromFiles.TryGetValue(name, out var fileValue))
        {
            return fileValue;
        }

        return System.Environment.GetEnvironmentVariable(name);
    }

    public string? GetUserPersistedValue(string name)
    {
        if (LoadMergedFromDirectory().TryGetValue(name, out var value))
        {
            return value;
        }

        return null;
    }

    public void Set(string name, string value)
    {
        try
        {
            Directory.CreateDirectory(_environmentDirectory);
            var managed = LoadManagedFile();
            managed[name] = value;
            WriteManagedFileAtomic(managed);
            System.Environment.SetEnvironmentVariable(name, value);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            throw new EnvironmentVariableStoreException(
                $"Failed to write environment variable '{name}' to '{_managedFilePath}'.",
                ex);
        }
    }

    public bool Exists(string name) => Get(name) is not null;

    public IReadOnlyDictionary<string, string> GetAll(IEnumerable<string> names)
    {
        var merged = LoadMergedFromDirectory();
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var name in names)
        {
            if (merged.TryGetValue(name, out var value))
            {
                result[name] = value;
            }
            else
            {
                var processValue = System.Environment.GetEnvironmentVariable(name);
                if (processValue is not null)
                {
                    result[name] = processValue;
                }
            }
        }

        return result;
    }

    public IReadOnlyDictionary<string, string> GetProcessEnvironment() =>
        ToDictionary(System.Environment.GetEnvironmentVariables());

    public IReadOnlyDictionary<string, string> GetUserPersistedEnvironment() =>
        LoadMergedFromDirectory();

    public bool IsPersistedInUserStore(string name) =>
        LoadMergedFromDirectory().ContainsKey(name);

    public void RemoveFromUserStore(string name)
    {
        try
        {
            if (!Directory.Exists(_environmentDirectory))
            {
                return;
            }

            foreach (var file in Directory.EnumerateFiles(_environmentDirectory, "*.conf"))
            {
                var variables = SystemdEnvironmentFileParser.Parse(File.ReadAllText(file));
                if (!variables.Remove(name))
                {
                    continue;
                }

                WriteConfFileAtomic(file, variables);
            }

            System.Environment.SetEnvironmentVariable(name, null);
            TryRunSystemctl(["--user", "unset-environment", name], out _);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            throw new EnvironmentVariableStoreException(
                $"Failed to remove environment variable '{name}' from '{_environmentDirectory}'.",
                ex);
        }
    }

    public EnvironmentReloadResult ReloadEnvironment()
    {
        var variables = GetUserPersistedEnvironment();
        ApplyToCurrentProcess(variables);

        if (variables.Count == 0)
        {
            return new EnvironmentReloadResult
            {
                Success = true,
                Message = "Пользовательских переменных для применения нет.",
            };
        }

        var messages = new List<string>();
        if (TryApplyViaSystemctl(variables, out var systemctlError))
        {
            messages.Add("systemd user manager обновлён (systemctl --user set-environment).");
        }
        else if (systemctlError is not null)
        {
            messages.Add($"systemctl: {systemctlError}");
        }

        if (TryApplyViaDbusUpdateEnvironment(variables, out var dbusError))
        {
            messages.Add("D-Bus session обновлён (dbus-update-environment).");
        }
        else if (dbusError is not null)
        {
            messages.Add($"dbus-update-environment: {dbusError}");
        }

        var processApplied = messages.Count > 0 || variables.Count > 0;
        return new EnvironmentReloadResult
        {
            Success = processApplied,
            Message = processApplied
                ? $"Применено {variables.Count} переменных к текущему процессу. {string.Join(' ', messages)}"
                : "Не удалось применить переменные к сессии.",
        };
    }

    private static void ApplyToCurrentProcess(IReadOnlyDictionary<string, string> variables)
    {
        foreach (var pair in variables)
        {
            System.Environment.SetEnvironmentVariable(pair.Key, pair.Value);
        }
    }

    private static bool TryApplyViaSystemctl(
        IReadOnlyDictionary<string, string> variables,
        out string? errorMessage)
    {
        errorMessage = null;
        var pairs = variables.ToList();
        for (var offset = 0; offset < pairs.Count; offset += SystemctlBatchSize)
        {
            var arguments = new List<string> { "--user", "set-environment" };
            foreach (var pair in pairs.Skip(offset).Take(SystemctlBatchSize))
            {
                arguments.Add($"{pair.Key}={pair.Value}");
            }

            if (!TryRunSystemctl(arguments, out errorMessage))
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryApplyViaDbusUpdateEnvironment(
        IReadOnlyDictionary<string, string> variables,
        out string? errorMessage)
    {
        var arguments = new List<string>();
        foreach (var pair in variables)
        {
            arguments.Add($"{pair.Key}={pair.Value}");
        }

        return TryRunCommand("dbus-update-environment", arguments, out errorMessage);
    }

    private static bool TryRunSystemctl(IReadOnlyList<string> arguments, out string? errorMessage) =>
        TryRunCommand("systemctl", arguments, out errorMessage);

    private static bool TryRunCommand(
        string fileName,
        IReadOnlyList<string> arguments,
        out string? errorMessage)
    {
        errorMessage = null;
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = fileName,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                UseShellExecute = false,
            };
            foreach (var argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            using var process = Process.Start(startInfo);
            if (process is null)
            {
                errorMessage = "не удалось запустить процесс";
                return false;
            }

            var stderr = process.StandardError.ReadToEnd();
            process.WaitForExit(5000);
            if (process.ExitCode == 0)
            {
                return true;
            }

            errorMessage = string.IsNullOrWhiteSpace(stderr)
                ? $"код выхода {process.ExitCode}"
                : stderr.Trim();
            return false;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return false;
        }
    }

    private Dictionary<string, string> LoadManagedFile()
    {
        if (!File.Exists(_managedFilePath))
        {
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }

        return SystemdEnvironmentFileParser.Parse(File.ReadAllText(_managedFilePath));
    }

    private Dictionary<string, string> LoadMergedFromDirectory()
    {
        var merged = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!Directory.Exists(_environmentDirectory))
        {
            return merged;
        }

        foreach (var file in Directory.EnumerateFiles(_environmentDirectory, "*.conf").Order(StringComparer.Ordinal))
        {
            var parsed = SystemdEnvironmentFileParser.Parse(File.ReadAllText(file));
            foreach (var pair in parsed)
            {
                merged[pair.Key] = pair.Value;
            }
        }

        return merged;
    }

    private void WriteManagedFileAtomic(Dictionary<string, string> variables) =>
        WriteConfFileAtomic(_managedFilePath, variables);

    private static void WriteConfFileAtomic(string path, Dictionary<string, string> variables)
    {
        var content = SystemdEnvironmentFileParser.Serialize(variables);
        var tempPath = path + ".tmp";
        File.WriteAllText(tempPath, content);
        File.Move(tempPath, path, overwrite: true);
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
