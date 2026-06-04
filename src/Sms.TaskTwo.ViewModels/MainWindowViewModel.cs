using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sms.TaskTwo.Core.Services;

namespace Sms.TaskTwo.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly EnvironmentVariablesService _service;

    public MainWindowViewModel(EnvironmentVariablesService service)
    {
        _service = service;
        Rows = new ObservableCollection<EnvironmentVariableRowViewModel>();
        _service.EnsureConfiguredVariablesExist();
        SyncRowsFromService();
    }

    public ObservableCollection<EnvironmentVariableRowViewModel> Rows { get; }

    [ObservableProperty]
    private bool _showAllVariables;

    [ObservableProperty]
    private string _newVariableName = string.Empty;

    [ObservableProperty]
    private string _newVariableValue = string.Empty;

    [ObservableProperty]
    private string? _addVariableError;

    partial void OnShowAllVariablesChanged(bool value) => SyncRowsFromService();

    partial void OnNewVariableNameChanged(string value) => AddVariableCommand.NotifyCanExecuteChanged();

    [RelayCommand]
    private void Refresh()
    {
        SyncRowsFromService();
        RefreshProcessStates();
    }

    [RelayCommand(CanExecute = nameof(CanAddVariable))]
    private void AddVariable()
    {
        if (!_service.TryAddCustomVariable(NewVariableName, NewVariableValue, out var error))
        {
            AddVariableError = error;
            return;
        }

        AddVariableError = null;
        var name = NewVariableName.Trim();
        NewVariableName = string.Empty;
        NewVariableValue = string.Empty;

        var row = _service.GetRowSnapshot(name);
        var viewModel = new EnvironmentVariableRowViewModel(row, _service);
        viewModel.Removed += OnRowRemoved;
        Rows.Insert(FindInsertIndexForCustomVariable(), viewModel);
    }

    private void OnRowRemoved(object? sender, EventArgs e)
    {
        if (sender is EnvironmentVariableRowViewModel row)
        {
            row.Removed -= OnRowRemoved;
            Rows.Remove(row);
        }
    }

    private int FindInsertIndexForCustomVariable()
    {
        for (var index = Rows.Count - 1; index >= 0; index--)
        {
            if (Rows[index].IsFromAppSettings || Rows[index].IsCustom)
            {
                return index + 1;
            }
        }

        return Rows.Count;
    }

    private bool CanAddVariable() => !string.IsNullOrWhiteSpace(NewVariableName);

    private void SyncRowsFromService()
    {
        var data = _service.Load(ShowAllVariables);
        var existingByField = Rows.ToDictionary(static r => r.Field, StringComparer.Ordinal);

        for (var index = Rows.Count - 1; index >= 0; index--)
        {
            var row = Rows[index];
            if (data.All(item => item.Field != row.Field))
            {
                row.Removed -= OnRowRemoved;
                Rows.RemoveAt(index);
            }
        }

        for (var targetIndex = 0; targetIndex < data.Count; targetIndex++)
        {
            var row = data[targetIndex];
            EnvironmentVariableRowViewModel viewModel;

            if (existingByField.TryGetValue(row.Field, out var existing))
            {
                viewModel = existing;
                viewModel.ApplySnapshot(row, suppressSave: true);
            }
            else
            {
                viewModel = new EnvironmentVariableRowViewModel(row, _service);
                viewModel.Removed += OnRowRemoved;
                existingByField[row.Field] = viewModel;
            }

            var currentIndex = Rows.IndexOf(viewModel);
            if (currentIndex < 0)
            {
                Rows.Insert(targetIndex, viewModel);
            }
            else if (currentIndex != targetIndex)
            {
                MoveItem(Rows, currentIndex, targetIndex);
            }
        }

        RefreshProcessStates();
    }

    private void RefreshProcessStates()
    {
        foreach (var row in Rows)
        {
            row.RefreshActualValue(_service.GetProcessValue(row.Field));
        }
    }

    private static void MoveItem(
        ObservableCollection<EnvironmentVariableRowViewModel> collection,
        int oldIndex,
        int newIndex)
    {
        var item = collection[oldIndex];
        collection.RemoveAt(oldIndex);
        collection.Insert(newIndex, item);
    }
}
