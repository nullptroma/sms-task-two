using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Sms.Environment;
using Sms.TaskTwo.Core.Configuration;
using Sms.TaskTwo.Core.Logging;
using Sms.TaskTwo.Core.Models;

namespace Sms.TaskTwo.Core.Services;

public sealed class EnvironmentVariablesService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    private static readonly Regex ValidNamePattern = new(
        @"^[A-Za-z_][A-Za-z0-9_]*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private readonly IEnvironmentVariableStore _store;
    private readonly EnvironmentVariablesOptions _options;
    private readonly ConsoleLog _log;
    private readonly HashSet<string> _configuredNames;
    private List<string> _customNames = [];
    private Dictionary<string, string> _comments = new(StringComparer.Ordinal);

    public EnvironmentVariablesService(
        IEnvironmentVariableStore store,
        IOptions<EnvironmentVariablesOptions> options,
        ConsoleLog log)
    {
        _store = store;
        _options = options.Value;
        _log = log;
        _configuredNames = new HashSet<string>(_options.Names, StringComparer.Ordinal);
    }

    public void EnsureConfiguredVariablesExist()
    {
        ReloadMetadata();

        foreach (var name in _options.Names)
        {
            if (_store.IsPersistedInUserStore(name))
            {
                continue;
            }

            var value = ResolveRequiredValue(name);
            _store.Set(name, value);
            _log.WriteLine(
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [INFO] Created configured variable: {name}={value}");
        }
    }

    public IReadOnlyList<EnvironmentVariableRow> Load(bool showAllVariables)
    {
        ReloadMetadata();
        var rows = new List<EnvironmentVariableRow>();
        var knownNames = new HashSet<string>(StringComparer.Ordinal);

        foreach (var name in _options.Names)
        {
            rows.Add(CreateRow(name, ResolveRequiredValue(name)));
            knownNames.Add(name);
        }

        foreach (var name in _customNames)
        {
            if (knownNames.Add(name))
            {
                rows.Add(CreateRow(name, ResolveRequiredValue(name)));
            }
        }

        if (!showAllVariables)
        {
            return rows;
        }

        var process = _store.GetProcessEnvironment();
        foreach (var pair in process.OrderBy(static p => p.Key, StringComparer.Ordinal))
        {
            if (ShouldHideVariable(pair.Key) || knownNames.Contains(pair.Key))
            {
                continue;
            }

            rows.Add(CreateRow(pair.Key, ResolveRequiredValue(pair.Key)));
        }

        return rows;
    }

    public bool TryAddCustomVariable(string name, string value, out string? errorMessage)
    {
        ReloadMetadata();
        name = name.Trim();

        if (string.IsNullOrWhiteSpace(name))
        {
            errorMessage = "Укажите имя переменной.";
            return false;
        }

        if (!ValidNamePattern.IsMatch(name))
        {
            errorMessage = "Имя может содержать только латинские буквы, цифры и '_', и не может начинаться с цифры.";
            return false;
        }

        if (ShouldHideVariable(name))
        {
            errorMessage = "Это имя зарезервировано приложением.";
            return false;
        }

        if (_configuredNames.Contains(name) || _customNames.Contains(name))
        {
            errorMessage = "Переменная с таким именем уже есть в списке.";
            return false;
        }

        _customNames.Add(name);
        PersistCustomNames();
        _store.Set(name, value);
        _log.WriteLine(
            $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [INFO] Created custom variable: {name}={value}");

        errorMessage = null;
        return true;
    }

    public EnvironmentVariableRow GetRowSnapshot(string name)
    {
        ReloadMetadata();
        return CreateRow(name, ResolveRequiredValue(name));
    }

    public string GetDisplayValue(string name) => ResolveRequiredValue(name);

    public string? GetProcessValue(string name) =>
        _store.GetProcessEnvironment().TryGetValue(name, out var value) ? value : null;

    public EnvironmentReloadResult ReloadEnvironment()
    {
        var result = _store.ReloadEnvironment();
        _log.WriteLine(
            $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [INFO] Reload environment: success={result.Success}; {result.Message}");
        return result;
    }

    public void SaveValue(string name, string value)
    {
        var previous = _store.GetUserPersistedValue(name);
        _store.Set(name, value);
        _log.WriteLine(
            $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [INFO] Changed value: {name}={value} (previous: {previous ?? "<none>"})");
    }

    public void SaveComment(string name, string comment)
    {
        var previous = _comments.GetValueOrDefault(name, string.Empty);
        _comments[name] = comment;
        PersistComments();
        _log.WriteLine(
            $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [INFO] Changed comment: {name}={comment} (previous: {(string.IsNullOrEmpty(previous) ? "<none>" : previous)})");
    }

    public void RemoveVariable(string name)
    {
        ReloadMetadata();

        if (IsCustom(name))
        {
            _customNames.Remove(name);
            PersistCustomNames();
            _comments.Remove(name);
            PersistComments();
            _log.WriteLine(
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [INFO] Removed custom variable from list: {name}");
        }

        DeleteFromUserStore(name);
    }

    public void DeleteFromUserStore(string name)
    {
        if (!_store.IsPersistedInUserStore(name))
        {
            return;
        }

        var previous = _store.GetUserPersistedValue(name);
        _store.RemoveFromUserStore(name);
        _log.WriteLine(
            $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [INFO] Removed from user store: {name} (previous: {previous ?? "<none>"})");
    }

    public bool IsCustom(string name) => _customNames.Contains(name, StringComparer.Ordinal);

    private void ReloadMetadata()
    {
        _comments = LoadComments();
        _customNames = LoadCustomNames();
    }

    private EnvironmentVariableRow CreateRow(string name, string value)
    {
        _comments.TryGetValue(name, out var comment);
        return new EnvironmentVariableRow
        {
            Field = name,
            Value = value,
            Comment = comment ?? string.Empty,
            IsFromAppSettings = _configuredNames.Contains(name),
            IsCustom = IsCustom(name),
            IsPersistedInUserStore = _store.IsPersistedInUserStore(name),
        };
    }

    private bool ShouldHideVariable(string name) =>
        string.Equals(name, _options.CommentsVariableName, StringComparison.Ordinal)
        || string.Equals(name, _options.CustomVariablesVariableName, StringComparison.Ordinal);

    private string ResolveRequiredValue(string name)
    {
        if (_store.GetUserPersistedValue(name) is { } persisted)
        {
            return persisted;
        }

        if (_configuredNames.Contains(name) || _customNames.Contains(name))
        {
            if (_options.Defaults.TryGetValue(name, out var defaultValue))
            {
                return defaultValue;
            }

            return string.Empty;
        }

        return string.Empty;
    }

    private List<string> LoadCustomNames()
    {
        var raw = _store.Get(_options.CustomVariablesVariableName);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<string>>(raw, JsonOptions) ?? [];
        }
        catch (JsonException ex)
        {
            _log.WriteLine(
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [WARN] Failed to parse custom variables {_options.CustomVariablesVariableName}: {ex.Message}");
            return [];
        }
    }

    private void PersistCustomNames()
    {
        var json = JsonSerializer.Serialize(_customNames, JsonOptions);
        _store.Set(_options.CustomVariablesVariableName, json);
    }

    private Dictionary<string, string> LoadComments()
    {
        var raw = _store.Get(_options.CommentsVariableName);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(raw, JsonOptions)
                   ?? new Dictionary<string, string>(StringComparer.Ordinal);
        }
        catch (JsonException ex)
        {
            _log.WriteLine(
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [WARN] Failed to parse comments variable {_options.CommentsVariableName}: {ex.Message}");
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }
    }

    private void PersistComments()
    {
        var json = JsonSerializer.Serialize(_comments, JsonOptions);
        _store.Set(_options.CommentsVariableName, json);
    }
}
