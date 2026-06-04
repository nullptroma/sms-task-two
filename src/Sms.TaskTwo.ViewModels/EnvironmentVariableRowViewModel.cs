using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sms.TaskTwo.Core.Models;
using Sms.TaskTwo.Core.Services;

namespace Sms.TaskTwo.ViewModels;

public sealed partial class EnvironmentVariableRowViewModel : ObservableObject
{
    private readonly EnvironmentVariablesService _service;
    private bool _isLoading;

    public EnvironmentVariableRowViewModel(EnvironmentVariableRow row, EnvironmentVariablesService service)
    {
        Field = row.Field;
        IsFromAppSettings = row.IsFromAppSettings;
        IsCustom = row.IsCustom;
        _service = service;
        ApplySnapshot(row, suppressSave: true);
        RefreshActualValue(_service.GetProcessValue(Field));
    }

    public string Field { get; }

    public bool IsFromAppSettings { get; }

    public bool IsCustom { get; }

    [ObservableProperty]
    private bool _isPersistedInUserStore;

    [ObservableProperty]
    private string _actualValue = string.Empty;

    public string ActualValueDisplay =>
        string.IsNullOrEmpty(ActualValue) ? "<нет>" : ActualValue;

    public string UserStoreBadge => IsPersistedInUserStore ? "USER" : string.Empty;

    [ObservableProperty]
    private string _requiredValue = string.Empty;

    [ObservableProperty]
    private string _comment = string.Empty;

    partial void OnIsPersistedInUserStoreChanged(bool value)
    {
        OnPropertyChanged(nameof(UserStoreBadge));
        DeleteFromUserStoreCommand.NotifyCanExecuteChanged();
        RowAppearanceChanged?.Invoke(this, EventArgs.Empty);
    }

    partial void OnActualValueChanged(string value) => OnPropertyChanged(nameof(ActualValueDisplay));

    partial void OnRequiredValueChanged(string value)
    {
        if (_isLoading)
        {
            return;
        }

        _service.SaveValue(Field, value);
        if (!IsPersistedInUserStore)
        {
            IsPersistedInUserStore = true;
        }

        RefreshActualValue(_service.GetProcessValue(Field));
    }

    public event EventHandler? RowAppearanceChanged;

    public void ApplySnapshot(EnvironmentVariableRow row, bool suppressSave = false)
    {
        if (suppressSave)
        {
            BeginLoad();
        }

        RequiredValue = row.Value;
        Comment = row.Comment;
        IsPersistedInUserStore = row.IsPersistedInUserStore;

        if (suppressSave)
        {
            EndLoad();
        }
    }

    public void RefreshActualValue(string? processValue)
    {
        ActualValue = processValue ?? string.Empty;
    }

    public void BeginLoad() => _isLoading = true;

    public void EndLoad() => _isLoading = false;

    partial void OnCommentChanged(string value)
    {
        if (_isLoading)
        {
            return;
        }

        _service.SaveComment(Field, value);
    }

    [RelayCommand(CanExecute = nameof(CanDeleteFromUserStore))]
    private void DeleteFromUserStore()
    {
        if (IsCustom)
        {
            _service.RemoveVariable(Field);
            Removed?.Invoke(this, EventArgs.Empty);
            return;
        }

        _service.DeleteFromUserStore(Field);
        BeginLoad();
        IsPersistedInUserStore = false;
        RequiredValue = _service.GetDisplayValue(Field);
        EndLoad();
        RefreshActualValue(_service.GetProcessValue(Field));
    }

    public event EventHandler? Removed;

    private bool CanDeleteFromUserStore() => IsPersistedInUserStore || IsCustom;
}
