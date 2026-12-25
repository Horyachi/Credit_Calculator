using System.Windows;
using NPK.CreditCalculator.Core;
using NPK.CreditCalculator.Data;

namespace NPK.CreditCalculator.App.Dialogs;

public partial class ProgramEditorWindow : Window
{
    private readonly ProgramRepository _repository;
    private readonly CreditProgram? _editing;

    public CreditProgram? SavedProgram { get; private set; }
    public FrameworkElement CaptureRoot => RootGrid;

    private sealed class TypeOption
    {
        public ProgramType Value { get; init; }
        public string Display { get; init; } = string.Empty;
    }

    public ProgramEditorWindow(CreditProgram? program, ProgramRepository repository)
    {
        InitializeComponent();
        _repository = repository;
        _editing = program;

        BankBox.ItemsSource = repository.GetBankNames();
        TypeBox.ItemsSource = Enum.GetValues<ProgramType>()
            .Select(t => new TypeOption { Value = t, Display = t.ToRussian() })
            .ToList();

        if (program is null)
        {
            Title = "Новая кредитная программа";
            HeaderTitle.Text = "Новая кредитная программа";
            HeaderSubtitle.Text = "Укажите банк и условия кредитования. Новый банк будет добавлен в справочник автоматически.";
            TypeBox.SelectedValue = ProgramType.Consumer;
            RateMinBox.Text = "18,9";
            RateMaxBox.Text = "24,9";
            CommissionBox.Text = "0";
            MinAmountBox.Text = "50 000";
            MaxAmountBox.Text = "3 000 000";
            MinTermBox.Text = "12";
            MaxTermBox.Text = "60";
            ActiveBox.IsChecked = true;
            NotesBox.Text = string.Empty;
        }
        else
        {
            Title = "Редактирование кредитной программы";
            HeaderTitle.Text = "Редактирование программы";
            HeaderSubtitle.Text = $"{program.BankName} · {program.Name}";
            BankBox.Text = program.BankName;
            NameBox.Text = program.Name;
            TypeBox.SelectedValue = program.Type;
            RateMinBox.Text = program.RateMin.ToString("0.##");
            RateMaxBox.Text = program.RateMax.ToString("0.##");
            CommissionBox.Text = program.CommissionPercent.ToString("0.##");
            MinAmountBox.Text = program.MinAmount.ToString("0");
            MaxAmountBox.Text = program.MaxAmount.ToString("0");
            MinTermBox.Text = program.MinTermMonths.ToString();
            MaxTermBox.Text = program.MaxTermMonths.ToString();
            InsuranceBox.IsChecked = program.InsuranceRequired;
            ActiveBox.IsChecked = program.IsActive;
            UrlBox.Text = program.WebsiteUrl;
            NotesBox.Text = program.Notes;
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ErrorText.Visibility = Visibility.Collapsed;

            var program = new CreditProgram
            {
                Id = _editing?.Id ?? 0,
                BankName = (BankBox.Text ?? string.Empty).Trim(),
                Name = (NameBox.Text ?? string.Empty).Trim(),
                Type = TypeBox.SelectedValue is ProgramType type ? type : ProgramType.Consumer,
                RateMin = ParseMoney(RateMinBox.Text, "Ставка от"),
                RateMax = ParseMoney(RateMaxBox.Text, "Ставка до"),
                CommissionPercent = ParseMoney(CommissionBox.Text, "Комиссия"),
                MinAmount = ParseMoney(MinAmountBox.Text, "Минимальная сумма"),
                MaxAmount = ParseMoney(MaxAmountBox.Text, "Максимальная сумма"),
                MinTermMonths = ParseInt(MinTermBox.Text, "Минимальный срок"),
                MaxTermMonths = ParseInt(MaxTermBox.Text, "Максимальный срок"),
                InsuranceRequired = InsuranceBox.IsChecked == true,
                IsActive = ActiveBox.IsChecked == true,
                WebsiteUrl = (UrlBox.Text ?? string.Empty).Trim(),
                Notes = (NotesBox.Text ?? string.Empty).Trim()
            };

            InputValidator.ValidateProgram(program);
            if (_editing is null)
                SavedProgram = _repository.Add(program);
            else
            {
                _repository.Update(program);
                SavedProgram = program;
            }
            DialogResult = true;
        }
        catch (ValidationException ex)
        {
            ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            ShowError("Не удалось сохранить программу: " + ex.Message);
        }
    }

    private static decimal ParseMoney(string? text, string field)
    {
        if (!InputValidator.TryParseMoney(text, out var value))
            throw new ValidationException($"Поле «{field}»: введите корректное число, например 500 000.");
        return value;
    }

    private static int ParseInt(string? text, string field)
    {
        if (!InputValidator.TryParseInt(text, out var value))
            throw new ValidationException($"Поле «{field}»: введите целое число.");
        return value;
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }
}
