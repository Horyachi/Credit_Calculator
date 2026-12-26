-- Credit Calculator — демонстрационные данные PostgreSQL 18
-- Запуск в pgAdmin 4: Query Tool → Open File → seed.sql → Execute (F5)
-- Скрипт очищает таблицы и загружает 3 роли, 3 пользователя, 8 банков и 13 кредитных программ.

TRUNCATE "ScheduleRows", "Calculations", "CreditPrograms", "Banks", "Users", "Roles" RESTART IDENTITY CASCADE;

INSERT INTO "Roles" ("Code", "Name") VALUES
    ('Admin', 'Администратор'),
    ('Manager', 'Менеджер'),
    ('Client', 'Клиент');

INSERT INTO "Users" ("Login", "PasswordHash", "Salt", "FullName", "RoleId", "IsActive", "CreatedAt") VALUES
    ('admin', '2GWS0OowEOqhfi96CwW9+LGDs4xS3Dxo6cFiov8E8kg=', 'u99CbH66FBNP8kZtUCyr4Q==', 'Рогов Дмитрий Дмитриевич', (SELECT "Id" FROM "Roles" WHERE "Code" = 'Admin'), TRUE, TIMESTAMP '2026-12-26 12:00:00'),
    ('manager', '1Cwn+kgb3dcO9iTIoLUl6RPEjNqFM4gtmo64FcO5u2U=', '+Ng3ikkDF2rxpyvwt3qRrg==', 'Смирнов Алексей Петрович', (SELECT "Id" FROM "Roles" WHERE "Code" = 'Manager'), TRUE, TIMESTAMP '2026-12-26 12:00:00'),
    ('client', 'Q5VLmBZwE2ppOYx18nKFb6RkPM19SsuZfVgMLNvYFSI=', '1/pLDUca5DSUHllrZf5M6g==', 'Кузнецова Мария Сергеевна', (SELECT "Id" FROM "Roles" WHERE "Code" = 'Client'), TRUE, TIMESTAMP '2026-12-26 12:00:00');

INSERT INTO "Banks" ("Name", "LicenseNumber", "Website", "City", "IsActive") VALUES
    ('ПАО Сбербанк', '№ 1481', 'https://www.sberbank.ru', 'Пермь', TRUE),
    ('Банк ВТБ (ПАО)', '№ 1000', 'https://www.vtb.ru', 'Пермь', TRUE),
    ('АО «Альфа-Банк»', '№ 1326', 'https://alfabank.ru', 'Пермь', TRUE),
    ('Банк ГПБ (АО)', '№ 354', 'https://www.gazprombank.ru', 'Пермь', TRUE),
    ('ПАО РОСБАНК', '№ 2272', 'https://www.rosbank.ru', 'Пермь', TRUE),
    ('ПАО «Совкомбанк»', '№ 963', 'https://sovcombank.ru', 'Пермь', TRUE),
    ('АО «Почта Банк»', '№ 2766', 'https://www.pochtabank.ru', 'Пермь', TRUE),
    ('ПАО «МТС Банк»', '№ 2268', 'https://www.mtsbank.ru', 'Пермь', TRUE);

INSERT INTO "CreditPrograms" ("BankId", "Name", "ProgramType", "RateMin", "RateMax", "MinAmount", "MaxAmount", "MinTermMonths", "MaxTermMonths", "CommissionPercent", "InsuranceRequired", "WebsiteUrl", "IsActive", "UpdatedAt", "Notes") VALUES
    ((SELECT "Id" FROM "Banks" WHERE "Name" = 'ПАО Сбербанк'), 'Потребительский кредит «Наличными»', 'Consumer', 19.9, 24.9, 50000, 5000000, 12, 60, 0, FALSE, 'https://www.sberbank.ru/ru/person/credits/money', TRUE, TIMESTAMP '2026-12-26 12:00:00', 'Решение по заявке за несколько минут; подтверждение дохода не обязательно.'),
    ((SELECT "Id" FROM "Banks" WHERE "Name" = 'ПАО Сбербанк'), 'Автокредит «Новый автомобиль»', 'Auto', 17.5, 22.5, 300000, 6000000, 12, 84, 0, TRUE, 'https://www.sberbank.ru/ru/person/credits/auto', TRUE, TIMESTAMP '2026-12-26 12:00:00', 'Требуется страхование КАСКО; первоначальный взнос от 20%.'),
    ((SELECT "Id" FROM "Banks" WHERE "Name" = 'ПАО Сбербанк'), 'Рефинансирование «Снижение платежа»', 'Refinance', 18.9, 24.9, 100000, 5000000, 12, 60, 0, FALSE, 'https://www.sberbank.ru/ru/person/credits/refinance', TRUE, TIMESTAMP '2026-12-26 12:00:00', 'Объединение до пяти кредитов в один с уменьшением ежемесячного платежа.'),
    ((SELECT "Id" FROM "Banks" WHERE "Name" = 'Банк ВТБ (ПАО)'), 'Кредит наличными «Универсальный»', 'Consumer', 18.5, 25.9, 50000, 7000000, 6, 84, 0, FALSE, 'https://www.vtb.ru/personal/kredity/', TRUE, TIMESTAMP '2026-12-26 12:00:00', 'Возможность выбора даты платежа и досрочного погашения без комиссий.'),
    ((SELECT "Id" FROM "Banks" WHERE "Name" = 'Банк ВТБ (ПАО)'), 'Ипотека «Семейная»', 'Mortgage', 6.0, 6.5, 1000000, 12000000, 12, 360, 0, TRUE, 'https://www.vtb.ru/personal/ipoteka/', TRUE, TIMESTAMP '2026-12-26 12:00:00', 'Государственная программа для семей с детьми; требуется страхование недвижимости.'),
    ((SELECT "Id" FROM "Banks" WHERE "Name" = 'АО «Альфа-Банк»'), 'Кредит наличными «Без справок»', 'Consumer', 18.9, 26.9, 50000, 3000000, 12, 60, 0, FALSE, 'https://alfabank.ru/get-money/credits/cash/', TRUE, TIMESTAMP '2026-12-26 12:00:00', 'Упрощённое оформление по паспорту; ставка зависит от кредитной истории.'),
    ((SELECT "Id" FROM "Banks" WHERE "Name" = 'АО «Альфа-Банк»'), 'Рефинансирование «Снижение ставки»', 'Refinance', 17.9, 24.9, 100000, 3000000, 12, 60, 0, FALSE, 'https://alfabank.ru/get-money/credits/refinance/', TRUE, TIMESTAMP '2026-12-26 12:00:00', 'Рефинансирование кредитов сторонних банков и кредитных карт.'),
    ((SELECT "Id" FROM "Banks" WHERE "Name" = 'Банк ГПБ (АО)'), 'Кредит наличными «Прайм»', 'Consumer', 18.9, 23.9, 100000, 5000000, 12, 84, 0, FALSE, 'https://www.gazprombank.ru/personal/credits/', TRUE, TIMESTAMP '2026-12-26 12:00:00', 'Для зарплатных клиентов и клиентов категории «Премиум» действуют льготные условия.'),
    ((SELECT "Id" FROM "Banks" WHERE "Name" = 'ПАО РОСБАНК'), 'Автокредит «АвтоПлюс»', 'Auto', 18.5, 24.5, 200000, 4000000, 12, 84, 0, TRUE, 'https://www.rosbank.ru/auto/', TRUE, TIMESTAMP '2026-12-26 12:00:00', 'Одобрение по двум документам; страхование КАСКО обязательно.'),
    ((SELECT "Id" FROM "Banks" WHERE "Name" = 'ПАО «Совкомбанк»'), 'Кредит наличными «Выгодный»', 'Consumer', 20.9, 28.9, 30000, 2000000, 12, 60, 0, FALSE, 'https://sovcombank.ru/credits/cash-loans', TRUE, TIMESTAMP '2026-12-26 12:00:00', 'Доступен клиентам с небольшой кредитной историей; есть программа с залогом.'),
    ((SELECT "Id" FROM "Banks" WHERE "Name" = 'АО «Почта Банк»'), 'Кредит наличными «Почтовый»', 'Consumer', 21.9, 27.9, 50000, 2000000, 12, 60, 0, FALSE, 'https://www.pochtabank.ru/credits', TRUE, TIMESTAMP '2026-12-26 12:00:00', 'Оформление в отделениях Почты России; решение за 15 минут.'),
    ((SELECT "Id" FROM "Banks" WHERE "Name" = 'ПАО «МТС Банк»'), 'Кредит наличными «Онлайн»', 'Consumer', 19.5, 26.5, 30000, 3000000, 12, 60, 0, FALSE, 'https://www.mtsbank.ru/chastnym-licam/kredity/', TRUE, TIMESTAMP '2026-12-26 12:00:00', 'Полностью дистанционное оформление; деньги на карту любого банка.'),
    ((SELECT "Id" FROM "Banks" WHERE "Name" = 'ПАО Сбербанк'), 'Потребительский кредит «С комиссией»', 'Consumer', 16.9, 21.9, 50000, 3000000, 12, 60, 1.5, FALSE, 'https://www.sberbank.ru/ru/person/credits/money', TRUE, TIMESTAMP '2026-12-26 12:00:00', 'Демонстрация программы с единовременной комиссией 1,5% от суммы кредита.');
