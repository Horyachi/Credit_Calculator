using System;
using System.ComponentModel;

namespace WpfApp3.lib
{
    public class OfferViewModel : INotifyPropertyChanged
    {
        //поля
        private string _bank;
        private string _product;
        private string _link;
        private string _rateRange;
        private decimal? _minRate;
        private decimal? _maxRate;
        private string _monthlyPayment;
        private string _overpay;
        private decimal? _minMonthlyPayment;
        private decimal? _maxMonthlyPayment;
        private decimal? _minOverpay;
        private decimal? _maxOverpay;

        public event PropertyChangedEventHandler PropertyChanged;

        //свойства для таблицы
        public string Bank
        {
            get => _bank;
            set { _bank = value; OnPropertyChanged(nameof(Bank)); }
        }

        public string Product
        {
            get => _product;
            set { _product = value; OnPropertyChanged(nameof(Product)); }
        }

        public string Link
        {
            get => _link;
            set { _link = value; OnPropertyChanged(nameof(Link)); }
        }

        public string RateRange
        {
            get => _rateRange;
            set { _rateRange = value; OnPropertyChanged(nameof(RateRange)); }
        }

        public decimal? MinRate
        {
            get => _minRate;
            set { _minRate = value; OnPropertyChanged(nameof(MinRate)); }
        }

        public decimal? MaxRate
        {
            get => _maxRate;
            set { _maxRate = value; OnPropertyChanged(nameof(MaxRate)); }
        }

        public string MonthlyPayment
        {
            get => _monthlyPayment;
            set { _monthlyPayment = value; OnPropertyChanged(nameof(MonthlyPayment)); }
        }

        public string Overpay
        {
            get => _overpay;
            set { _overpay = value; OnPropertyChanged(nameof(Overpay)); }
        }

        public decimal? MinMonthlyPayment
        {
            get => _minMonthlyPayment;
            set { _minMonthlyPayment = value; OnPropertyChanged(nameof(MinMonthlyPayment)); }
        }

        public decimal? MaxMonthlyPayment
        {
            get => _maxMonthlyPayment;
            set { _maxMonthlyPayment = value; OnPropertyChanged(nameof(MaxMonthlyPayment)); }
        }

        public decimal? MinOverpay
        {
            get => _minOverpay;
            set { _minOverpay = value; OnPropertyChanged(nameof(MinOverpay)); }
        }

        public decimal? MaxOverpay
        {
            get => _maxOverpay;
            set { _maxOverpay = value; OnPropertyChanged(nameof(MaxOverpay)); }
        }

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}