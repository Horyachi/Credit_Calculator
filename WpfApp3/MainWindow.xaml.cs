using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows;
using WpfApp3.lib;

namespace WpfApp3
{
    public partial class MainWindow : Window
    {
        ObservableCollection<OfferViewModel> offers = new(); //список предложений

        public MainWindow()
        {
            InitializeComponent();
            OffersGrid.ItemsSource = offers; //привязка таблицы
        }

        private async void LoadFromUrlBtn_Click(object sender, RoutedEventArgs e)
        {
            //запрос URL
            string url = Microsoft.VisualBasic.Interaction.InputBox(
                "Введите URL (например https://www.banki.ru/products/credits/catalogue/best/city/perm~/)",
                "URL",
                "https://www.banki.ru/products/credits/catalogue/best/city/perm~/");

            if (!string.IsNullOrWhiteSpace(url))
            {
                StatusText.Text = "Загрузка...";
                await Task.Run(() =>
                {
                    var list = BankiParser.ParseFromUrl(url); //парсинг сайта
                    Dispatcher.Invoke(() =>
                    {
                        offers.Clear();
                        foreach (var o in list)
                        {
                            offers.Add(new OfferViewModel
                            {
                                Bank = o.Bank,
                                Product = o.Product,
                                Link = o.Link,
                                MinRate = o.RateMin,
                                MaxRate = o.RateMax,
                                RateRange = o.RateMin.HasValue
                                    ? (o.RateMax.HasValue ? $"{o.RateMin:0.##}–{o.RateMax:0.##}" : $"{o.RateMin:0.##}")
                                    : ""
                            });
                        }
                        StatusText.Text = $"Загружено предложений: {list.Count}";
                    });
                });
            }
        }

        private void CalcBtn_Click(object sender, RoutedEventArgs e)
        {
            //проверка ввода
            if (!decimal.TryParse(AmountBox.Text, out decimal principal)) { StatusText.Text = "Неверная сумма"; return; }
            if (!int.TryParse(MonthsBox.Text, out int months)) { StatusText.Text = "Неверный срок"; return; }

            bool isAnnuity = PaymentType.SelectedIndex == 0; //тип платежа

            foreach (var vm in offers)
            {
                if (!vm.MinRate.HasValue || !vm.MaxRate.HasValue) continue;

                decimal minMonthlyRate = vm.MinRate.Value / 12m / 100m;
                decimal maxMonthlyRate = vm.MaxRate.Value / 12m / 100m;
                decimal minPayment = 0m, maxPayment = 0m;
                decimal minOverpay = 0m, maxOverpay = 0m;

                if (isAnnuity)
                {
                    //аннуитет
                    minPayment = AnnuityPayment(principal, minMonthlyRate, months);
                    maxPayment = AnnuityPayment(principal, maxMonthlyRate, months);
                    minOverpay = minPayment * months - principal;
                    maxOverpay = maxPayment * months - principal;
                }
                else
                {
                    //дифференцированный
                    decimal minPart = principal / months;
                    decimal maxPart = principal / months;
                    minPayment = minPart + principal * minMonthlyRate * (months + 1) / (2m * months);
                    maxPayment = maxPart + principal * maxMonthlyRate * (months + 1) / (2m * months);
                    minOverpay = principal * minMonthlyRate * (months + 1) / 2m;
                    maxOverpay = principal * maxMonthlyRate * (months + 1) / 2m;
                }

                vm.MinMonthlyPayment = minPayment;
                vm.MaxMonthlyPayment = maxPayment;
                vm.MinOverpay = minOverpay;
                vm.MaxOverpay = maxOverpay;
                vm.MonthlyPayment = $"{Math.Round(minPayment, 0):N0} / {Math.Round(maxPayment, 0):N0}";
                vm.Overpay = $"{Math.Round(minOverpay, 0):N0} / {Math.Round(maxOverpay, 0):N0}";
            }

            OffersGrid.Items.Refresh();
            StatusText.Text = "Расчёт завершён";
        }

        //формула аннуитетного платежа
        private static decimal AnnuityPayment(decimal principal, decimal monthlyRate, int months)
        {
            if (monthlyRate <= 0) return principal / months;
            if (principal <= 0 || months <= 0) return 0;
            double r = (double)monthlyRate;
            double p = (double)principal;
            double n = months;
            double power = Math.Pow(1 + r, n);
            double payment = p * r * power / (power - 1);
            return (decimal)payment;
        }
    }
}
