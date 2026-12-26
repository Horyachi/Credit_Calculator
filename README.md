# Credit Calculator

**Информационная система для сравнения и расчёта кредитных предложений** — курсовой проект по МДК.01.01 «Разработка программных модулей».

Настольное WPF-приложение на C# 14 / .NET 10 с базой данных **PostgreSQL 18** (доступ через Npgsql, администрирование в pgAdmin 4): каталог кредитных программ, расчёт аннуитетных и дифференцированных платежей, подбор предложений по полной переплате, история расчётов, отчёты и разграничение прав.

![Главное окно](docs/assets/screens/02_dashboard.png)

## Возможности

- **Вход и роли.** Клиент, менеджер, администратор. Пароли хранятся только как хеши PBKDF2-HMAC-SHA256 со случайной солью, есть блокировка учётных записей и защита последнего администратора.
- **Калькулятор.** Аннуитетный и дифференцированный платёж, диапазон ставок «от–до», единовременная комиссия, сумма выплат, переплата, полная стоимость кредита. Кольцевая диаграмма структуры выплат и график платежей по месяцам.
- **Подбор предложений.** Отбор действующих программ по сумме, сроку и виду кредита, рейтинг по полной переплате, лучшее предложение и потенциальная экономия.
- **Каталог кредитов.** 13 демонстрационных программ восьми банков; поиск, фильтрация, архив; добавление, изменение и удаление программ; импорт и экспорт JSON.
- **История расчётов.** Сохранение параметров, результатов и графика в PostgreSQL в одной транзакции; поиск, карточка расчёта, экспорт CSV и печатная форма HTML.
- **Аналитика.** KPI каталога, топ-5 предложений (столбчатая диаграмма), структура каталога по видам кредита.
- **Пользователи.** Администратор создаёт и редактирует учётные записи, назначает роли, меняет пароли, блокирует и разблокирует пользователей.
- **Демо-режим.** Команда `--demo <папка>` автоматически проходит основные сценарии, сохраняет расчёты в отдельную базу `credit_calculator_demo` и формирует 11 скриншотов, не затрагивая рабочую базу.

## Технологии

| Слой | Технологии |
|---|---|
| Представление | WPF, XAML, MVVM, `INotifyPropertyChanged`, `ICommand`, собственные элементы `DonutChart` и `BarChart` |
| Бизнес-логика | C# 14, .NET 10, `FinancialCalculator`, `InputValidator`, `ProgramCatalog`, `ReportExporter` |
| Данные | PostgreSQL 18, Npgsql 10.0.4, pgAdmin 4, явные параметризованные SQL-запросы, транзакции, внешние ключи, `CHECK`/`UNIQUE`, `NUMERIC(14,2)`, `BOOLEAN`, `TIMESTAMP` |
| Тестирование | xUnit 2.9.3, **20 юнит-тестов** (финансовые формулы, валидация, безопасность, каталог, экспорт) + 14 функциональных сценариев |
| Сборка и CI | Visual Studio 2022/2026, .NET SDK 10, GitHub Actions |

## Структура репозитория

```text
Credit_Calculator/
├── CreditCalculator.sln
├── Directory.Build.props
├── src/
│   ├── CreditCalculator.Core/   # доменные модели, финансовый расчёт, валидация, безопасность, экспорт
│   ├── CreditCalculator.Data/   # PostgreSQL: контекст, инициализация схемы, репозитории (Npgsql)
│   └── CreditCalculator.App/    # WPF: Views, ViewModels, Dialogs, Controls, Converters, Demo, appsettings.json
├── tests/
│   └── CreditCalculator.Tests/  # 20 юнит-тестов xUnit (без обращения к БД)
├── database/
│   ├── schema.sql               # DDL PostgreSQL 18: таблицы, ограничения, индексы
│   └── seed.sql                 # демонстрационные данные: 3 роли, 3 пользователя, 8 банков, 13 программ
├── samples/
│   └── offers_import_sample.json
├── docs/                        # пояснительная записка, презентация, доклад, иллюстрации
├── .github/workflows/ci.yml
└── README.md
```

## Требования

- Windows 10/11 x64;
- .NET SDK 10.0 — для сборки из исходников (готовая сборка автономная);
- **PostgreSQL 18** (локальный сервер, по умолчанию `localhost:5432`);
- **pgAdmin 4** — для выполнения скриптов и просмотра физической модели.

## Настройка PostgreSQL

1. Убедитесь, что служба PostgreSQL запущена (в Windows: `postgresql-x64-18`) и pgAdmin 4 подключается к серверу.
2. Откройте `src\CreditCalculator.App\appsettings.json` (в готовой сборке — `appsettings.json` рядом с `CreditCalculator.exe`) и укажите пароль своего пользователя `postgres`:

```json
{
  "ConnectionStrings": {
    "PostgreSQL": "Host=localhost;Port=5432;Database=credit_calculator;Username=postgres;Password=ВАШ_ПАРОЛЬ"
  }
}
```

3. Запустите приложение. При первом запуске оно само создаст базу `credit_calculator`, таблицы и демонстрационные данные (если у пользователя есть право `CREATEDB`).

**Ручной способ через pgAdmin 4:** создайте базу `credit_calculator`, откройте Query Tool → Open File → выполните `database/schema.sql`, затем `database/seed.sql`. После этого приложение сразу можно запускать.

Строку подключения можно также задать аргументом `--connection "Host=...;Port=...;Database=...;Username=...;Password=..."` или переменной окружения `CREDIT_DB_CONNECTION`.

## Быстрый старт

### Готовая сборка

Скачайте архив `Credit_Calculator_v2.1_win-x64.zip` на странице релизов, распакуйте, настройте `appsettings.json` и запустите `app\CreditCalculator.exe`. Устанавливать .NET не требуется, но PostgreSQL 18 должен быть запущен.

### Сборка из исходников

```powershell
dotnet restore CreditCalculator.sln
dotnet build CreditCalculator.sln -c Release
dotnet test tests\CreditCalculator.Tests\CreditCalculator.Tests.csproj -c Release
dotnet run --project src\CreditCalculator.App\CreditCalculator.App.csproj -c Release
```

Ожидаемый результат тестов: **20 пройдено, 0 не пройдено, 0 пропущено**.

### Публикация автономной сборки

```powershell
dotnet publish src\CreditCalculator.App\CreditCalculator.App.csproj -c Release -r win-x64 --self-contained true -o publish\win-x64
```

## Учётные записи по умолчанию

| Роль | Логин | Пароль | Возможности |
|---|---|---|---|
| Администратор | `admin` | `admin123` | Все разделы, каталог, пользователи, удаление любых расчётов |
| Менеджер | `manager` | `manager123` | Все разделы, кроме «Пользователи»; управление каталогом |
| Клиент | `client` | `client123` | Просмотр каталога, расчёт, подбор, своя история |

Пароли демонстрационные: при реальной эксплуатации их необходимо сменить в разделе «Пользователи».

## База данных

- СУБД: PostgreSQL 18, база по умолчанию `credit_calculator`.
- Таблицы: `Roles`, `Users`, `Banks`, `CreditPrograms`, `Calculations`, `ScheduleRows`.
- Первичные ключи — `INTEGER GENERATED BY DEFAULT AS IDENTITY`; суммы — `NUMERIC(14,2)`, ставки — `NUMERIC(5,2)`, признаки — `BOOLEAN`, даты — `TIMESTAMP`.
- Внешние ключи: `BankId → Banks (ON DELETE CASCADE)`, `UserId → Users (ON DELETE SET NULL)`, `ProgramId → CreditPrograms (ON DELETE SET NULL)`, `CalculationId → Calculations (ON DELETE CASCADE)`.
- Уникальность без учёта регистра: индексы по `LOWER("Login")`, `LOWER("Banks"."Name")`, `("BankId", LOWER("Name"))`.
- Резервное копирование: pgAdmin 4 → правой кнопкой по базе → Backup…, либо `pg_dump`; восстановление — Restore… / `pg_restore`.
- Физическая модель: в pgAdmin 4 открыть базу → ERD Tool (или скриншот узла Tables/Properties).

## Импорт каталога

Файл импорта — JSON-массив объектов (см. `samples/offers_import_sample.json`):

```json
[
  {
    "Bank": "ПАО Сбербанк",
    "Name": "Потребительский кредит «Наличными»",
    "Type": "Потребительский кредит",
    "RateMin": 19.9,
    "RateMax": 24.9,
    "MinAmount": 50000,
    "MaxAmount": 5000000,
    "MinTermMonths": 12,
    "MaxTermMonths": 60,
    "CommissionPercent": 0,
    "InsuranceRequired": false,
    "WebsiteUrl": "https://www.sberbank.ru/ru/person/credits/money",
    "IsActive": true,
    "Notes": "Пример импорта"
  }
]
```

Совпадение определяется по паре «банк + название программы»: существующие записи обновляются, новые добавляются, некорректные строки пропускаются с указанием причины. Поле `Type` принимает русские названия видов кредита или значения `Consumer`, `Auto`, `Mortgage`, `Refinance`.

## Документация

- `docs/Пояснительная_записка.pdf` — пояснительная записка (81 страница, 11 таблиц, 22 рисунка, 8 формул; 11 диаграмм: IDEF0 A0 и A1, прецеденты, ER, логическая и физическая модели, классы, информационная структура, деятельность, общая и детальная блок-схемы).
- `docs/Пояснительная_записка.docx` — редактируемый исходник.
- `docs/Презентация_к_защите.pptx` — презентация на 14 слайдов.
- `docs/Доклад_к_защите.docx` / `.pdf` — доклад на 7–9 минут и ответы на возможные вопросы.
- `docs/assets/screens/` — 11 скриншотов, полученных в демо-режиме.
- `docs/assets/diagrams/` — 11 диаграмм.

## Демо-режим и скриншоты

```powershell
$env:CREDIT_DB_CONNECTION = "Host=localhost;Port=5432;Database=credit_calculator_demo;Username=postgres;Password=postgres"
CreditCalculator.exe --demo "C:\temp\credit-demo"
```

Демо-режим всегда использует отдельную базу `credit_calculator_demo`, пересоздаёт её схему и сохраняет `01_login.png` … `11_users.png`; рабочая база `credit_calculator` не изменяется.

## Лицензия и назначение

Учебный проект по специальности 09.02.07 «Информационные системы и программирование». Расчёты носят справочный характер и не являются публичной офертой; условия кредитования определяет банк.

**Автор:** Рогов Дмитрий Дмитриевич, группа ИС-23-2. **Руководитель:** П.Н. Токарева.
