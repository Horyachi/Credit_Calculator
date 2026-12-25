using System.Windows;
using NPK.CreditCalculator.Core;
using NPK.CreditCalculator.Data;

namespace NPK.CreditCalculator.App.Dialogs;

public partial class UserEditorWindow : Window
{
    private readonly UserRepository _repository;
    private readonly User? _editing;

    public User? SavedUser { get; private set; }
    public FrameworkElement CaptureRoot => RootGrid;

    private sealed class RoleOption
    {
        public UserRole Value { get; init; }
        public string Display { get; init; } = string.Empty;
    }

    public UserEditorWindow(User? user, UserRepository repository)
    {
        InitializeComponent();
        _repository = repository;
        _editing = user;

        RoleBox.ItemsSource = Enum.GetValues<UserRole>()
            .Select(r => new RoleOption { Value = r, Display = r.ToRussian() })
            .ToList();

        if (user is null)
        {
            Title = "Новый пользователь";
            HeaderTitle.Text = "Новый пользователь";
            HeaderSubtitle.Text = "Создайте учётную запись и назначьте роль.";
            RoleBox.SelectedValue = UserRole.Client;
            ActiveBox.IsChecked = true;
            PasswordLabel.Text = "Пароль";
            PasswordHint.Text = "Не менее 6 символов. Пароль хранится только в виде хеша PBKDF2.";
        }
        else
        {
            Title = "Редактирование пользователя";
            HeaderTitle.Text = "Редактирование пользователя";
            HeaderSubtitle.Text = $"{user.FullName} · {user.Login}";
            LoginBox.Text = user.Login;
            FullNameBox.Text = user.FullName;
            RoleBox.SelectedValue = user.Role;
            ActiveBox.IsChecked = user.IsActive;
            PasswordLabel.Text = "Новый пароль";
            PasswordHint.Text = "Оставьте поле пустым, чтобы не изменять текущий пароль. Минимум 6 символов.";
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ErrorText.Visibility = Visibility.Collapsed;
            var login = (LoginBox.Text ?? string.Empty).Trim();
            var fullName = (FullNameBox.Text ?? string.Empty).Trim();
            var role = RoleBox.SelectedValue is UserRole r ? r : UserRole.Client;
            var isActive = ActiveBox.IsChecked == true;
            var password = PasswordBox.Password;

            if (_editing is null)
            {
                var user = new User { Login = login, FullName = fullName, Role = role, IsActive = isActive };
                SavedUser = _repository.Add(user, password);
            }
            else
            {
                if (!string.IsNullOrEmpty(password))
                    InputValidator.ValidatePassword(password);

                var updated = new User
                {
                    Id = _editing.Id,
                    Login = login,
                    FullName = fullName,
                    Role = role,
                    IsActive = isActive
                };
                _repository.Update(updated);
                if (!string.IsNullOrEmpty(password))
                    _repository.ChangePassword(_editing.Id, password);

                SavedUser = updated;
            }

            DialogResult = true;
        }
        catch (ValidationException ex)
        {
            ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            ShowError("Не удалось сохранить пользователя: " + ex.Message);
        }
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }
}
