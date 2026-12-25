using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using NPK.CreditCalculator.App.Dialogs;
using NPK.CreditCalculator.Core;
using NPK.CreditCalculator.Data;

namespace NPK.CreditCalculator.App.ViewModels;

public sealed class UsersViewModel : ObservableObject
{
    private readonly UserRepository _users;
    private readonly User _currentUser;

    public UsersViewModel(UserRepository users, User currentUser)
    {
        _users = users;
        _currentUser = currentUser;
        RefreshCommand = new RelayCommand(Refresh);
        AddCommand = new RelayCommand(Add);
        EditCommand = new RelayCommand(Edit, () => SelectedUser is not null);
        ToggleActiveCommand = new RelayCommand(ToggleActive, () => SelectedUser is not null && SelectedUser.Id != _currentUser.Id);
        Refresh();
    }

    public ObservableCollection<User> Users { get; } = new();

    private User? _selectedUser;
    public User? SelectedUser
    {
        get => _selectedUser;
        set
        {
            if (!SetProperty(ref _selectedUser, value)) return;
            EditCommand.RaiseCanExecuteChanged();
            ToggleActiveCommand.RaiseCanExecuteChanged();
            OnPropertyChanged(nameof(ToggleActiveText));
        }
    }

    public string ToggleActiveText => SelectedUser is { IsActive: true } ? "Заблокировать" : "Разблокировать";

    private string _countText = string.Empty;
    public string CountText { get => _countText; private set => SetProperty(ref _countText, value); }

    private string _statusMessage = string.Empty;
    public string StatusMessage { get => _statusMessage; private set { if (SetProperty(ref _statusMessage, value)) OnPropertyChanged(nameof(HasStatus)); } }
    public bool HasStatus => !string.IsNullOrWhiteSpace(StatusMessage);

    private bool _statusIsError;
    public bool StatusIsError { get => _statusIsError; private set => SetProperty(ref _statusIsError, value); }

    public ICommand RefreshCommand { get; }
    public RelayCommand AddCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand ToggleActiveCommand { get; }

    public void Refresh()
    {
        var selectedId = SelectedUser?.Id;
        Users.Clear();
        foreach (var user in _users.GetAll())
            Users.Add(user);
        SelectedUser = selectedId.HasValue ? Users.FirstOrDefault(u => u.Id == selectedId.Value) : null;
        CountText = $"Пользователей: {Users.Count} · активных администраторов: {_users.CountActiveAdmins()}";
        OnPropertyChanged(nameof(ToggleActiveText));
        ToggleActiveCommand.RaiseCanExecuteChanged();
    }

    private void Add()
    {
        var editor = new UserEditorWindow(null, _users) { Owner = Application.Current?.MainWindow };
        if (editor.ShowDialog() == true)
        {
            Refresh();
            SetStatus($"Пользователь «{editor.SavedUser?.Login}» создан.", isError: false);
        }
    }

    private void Edit()
    {
        if (SelectedUser is null) return;
        var editor = new UserEditorWindow(SelectedUser, _users) { Owner = Application.Current?.MainWindow };
        if (editor.ShowDialog() == true)
        {
            Refresh();
            SetStatus($"Данные пользователя «{editor.SavedUser?.Login}» обновлены.", isError: false);
        }
    }

    private void ToggleActive()
    {
        if (SelectedUser is null || SelectedUser.Id == _currentUser.Id) return;
        var target = SelectedUser;
        var newState = !target.IsActive;
        var action = newState ? "разблокировать" : "заблокировать";
        var answer = MessageBox.Show(
            $"Пользователь «{target.FullName}» ({target.Login}).\n\n{char.ToUpper(action[0])}{action[1..]} учётную запись?",
            "Управление доступом",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;

        try
        {
            _users.SetActive(target.Id, newState);
            Refresh();
            SetStatus($"Учётная запись «{target.Login}» {(newState ? "разблокирована" : "заблокирована")}.", isError: false);
        }
        catch (ValidationException ex)
        {
            SetStatus(ex.Message, isError: true);
        }
    }

    private void SetStatus(string message, bool isError)
    {
        StatusMessage = message;
        StatusIsError = isError;
    }
}
