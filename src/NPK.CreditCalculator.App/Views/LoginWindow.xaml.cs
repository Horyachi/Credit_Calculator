using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using NPK.CreditCalculator.Core;
using NPK.CreditCalculator.Data;

namespace NPK.CreditCalculator.App.Views;

public partial class LoginWindow : Window
{
    private readonly UserRepository _users;

    public User? AuthenticatedUser { get; private set; }
    public FrameworkElement CaptureRoot => RootGrid;

    public LoginWindow(DatabaseContext db)
    {
        InitializeComponent();
        _users = new UserRepository(db);
        Loaded += (_, _) => LoginBox.Focus();
    }

    public void FillDemo(string login, string password)
    {
        LoginBox.Text = login;
        PasswordInput.Password = password;
        ErrorText.Visibility = Visibility.Collapsed;
    }

    private void LoginButton_Click(object sender, RoutedEventArgs e) => TryLogin();

    private void DemoButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag }) return;
        var parts = tag.Split('|');
        if (parts.Length != 2) return;
        FillDemo(parts[0], parts[1]);
        PasswordInput.Focus();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            TryLogin();
            e.Handled = true;
        }
    }

    private void TryLogin()
    {
        ErrorText.Visibility = Visibility.Collapsed;
        var result = _users.Authenticate(LoginBox.Text, PasswordInput.Password);
        if (!result.Success || result.User is null)
        {
            ErrorText.Text = result.Error;
            ErrorText.Visibility = Visibility.Visible;
            PasswordInput.SelectAll();
            PasswordInput.Focus();
            return;
        }

        AuthenticatedUser = result.User;
        DialogResult = true;
    }
}
