using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using HtmlAgilityPack;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Support.UI;

namespace WpfApp3.lib
{
    public class CreditOffer
    {
        public string Bank { get; set; }    //банк
        public string Product { get; set; } //продукт
        public decimal? RateMin { get; set; } //мин. ставка
        public decimal? RateMax { get; set; } //макс. ставка
        public string Link { get; set; }    //ссылка
        public string Term { get; set; }    //срок
        public string Amount { get; set; }  //сумма
    }

    public static class BankiParser
    {
        public static string LoadPageWithSelenium(string url)
        {
            var driverService = ChromeDriverService.CreateDefaultService();
            driverService.HideCommandPromptWindow = true;//скрыть cmd при загрузке ссылки
            var options = new ChromeOptions();
            options.AddArgument("--headless"); //окно
            options.AddArgument("--disable-gpu");
            options.AddArgument("--no-sandbox");
            options.AddArgument("--disable-dev-shm-usage");
            options.AddArgument("--disable-blink-features=AutomationControlled");
            options.AddArgument("--user-agent=Mozilla/5.0 ...");
            options.AddArgument("--window-size=1920,1080");
            options.AddArgument("--disable-web-security");
            options.AddArgument("--ignore-certificate-errors");

            using var driver = new ChromeDriver(driverService, options);
            try
            {
                Console.WriteLine("Загрузка: " + url);
                driver.Navigate().GoToUrl(url);

                //ждём появления карточек
                var wait = new WebDriverWait(driver, TimeSpan.FromSeconds(60));
                wait.Until(d => d.FindElements(By.CssSelector("div[data-test='offers-grouped-list-item']")).Count > 0);

                //прокрутка вниз
                for (int i = 0; i < 5; i++)
                {
                    driver.ExecuteScript("window.scrollTo(0, document.body.scrollHeight);");
                    System.Threading.Thread.Sleep(2000);
                }

                string html = driver.PageSource; //получаем HTML
                File.WriteAllText("debug.html", html); //сохраняем
                return html;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка: {ex.Message}");
                return string.Empty;
            }
            finally { driver.Quit(); }
        }

        public static List<CreditOffer> Parse(string html)
        {
            var result = new List<CreditOffer>();
            if (string.IsNullOrEmpty(html)) return result;

            var doc = new HtmlDocument();
            doc.LoadHtml(html);

            var offerNodes = doc.DocumentNode.SelectNodes("//div[@data-test='offers-grouped-list-item']");
            if (offerNodes == null) return result;

            int count = 0;
            foreach (var node in offerNodes)
            {
                if (count >= 20) break; //максимум 20

                //извлекаем данные
                var bankNode = node.SelectSingleNode(".//div[@data-test='offer-company']");
                string bank = bankNode?.InnerText.Trim() ?? "Неизвестный банк";

                var productNode = node.SelectSingleNode(".//div[@data-test='offer-product-name']");
                string product = productNode?.InnerText.Trim() ?? "Кредит";

                var linkNode = node.SelectSingleNode(".//a[@data-test='offer-link-button']");
                string link = linkNode?.GetAttributeValue("href", "") ?? "";
                if (!link.StartsWith("http")) link = "https://www.banki.ru" + link;

                string amount = "", term = "", rateStr = "";

                //параметры карточки
                var paramNodes = node.SelectNodes(".//div[@class='Flexbox__sc-1yjv98p-0 gyNZRq']");
                if (paramNodes != null)
                {
                    foreach (var param in paramNodes)
                    {
                        var labelNode = param.SelectSingleNode(".//div[@data-test='text' and @class='Text__sc-vycpdy-0 eSXiqj']");
                        var valueNode = param.SelectSingleNode(".//div[@data-test='text' and @class='Text__sc-vycpdy-0 ibSjVz']");
                        if (labelNode != null && valueNode != null)
                        {
                            string lbl = labelNode.InnerText.Trim();
                            string val = valueNode.InnerText.Trim();
                            if (lbl == "Сумма") amount = val;
                            else if (lbl == "Срок") term = val;
                            else if (lbl == "Ставка") rateStr = val;
                        }
                    }
                }

                //парсинг ставки
                decimal? rateMin = null, rateMax = null;
                rateStr = rateStr.Replace("от ", "").Replace("%", "").Replace(" ", "");

                if (!string.IsNullOrEmpty(rateStr))
                {
                    if (rateStr.Contains("–") || rateStr.Contains("-"))
                    {
                        var parts = rateStr.Split(new[] { "–", "-" }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length >= 2)
                        {
                            if (decimal.TryParse(parts[0].Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal r1)
                             && decimal.TryParse(parts[1].Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal r2))
                            {
                                rateMin = Math.Min(r1, r2);
                                rateMax = Math.Max(r1, r2);
                            }
                        }
                    }
                    else if (decimal.TryParse(rateStr.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal r))
                    {
                        rateMin = rateMax = r; //одна ставка
                    }
                }

                //добавляем результат
                result.Add(new CreditOffer
                {
                    Bank = bank,
                    Product = product,
                    RateMin = rateMin,
                    RateMax = rateMax,
                    Link = link,
                    Term = term,
                    Amount = amount
                });

                count++;
            }
            return result;
        }

        public static List<CreditOffer> ParseFromUrl(string url)
        {
            string html = LoadPageWithSelenium(url); //загрузка
            return Parse(html); //парсинг
        }
    }
}
