# 12. Дані, frontend і тести

Останній розділ — про те, що оточує систему: звідки беруться дані, що бачить користувач і як перевіряється код.

## Тестові дані

Довідники (майданчики, телескопи, інструменти, програми) створює генератор, API їх лише читає. Запуск:

```powershell
docker compose run --rm api seed --scale medium
```

1. [`SeedArguments`](../src/NightPlanner.Api/Seeding/SeedArguments.cs) розбирає параметри: `--scale`, `--seed`, `--date`, `--reset`.
2. [`DataGenerator.Generate`](../src/NightPlanner.DataGen/DataGenerator.cs) створює набір у пам'яті: каталог, ночі, погоду, видимість, блоки, плани, серії.
3. [`DataSetWriter`](../src/NightPlanner.Api/Seeding/DataSetWriter.cs) записує його однією транзакцією.

Розміри наборів `small` і `medium` описує [`ScaleProfile`](../src/NightPlanner.DataGen/Internal/ScaleProfile.cs). Однакові параметри завжди дають однакові дані: генератор має власне джерело випадкових чисел ([`DataRandom`](../src/NightPlanner.DataGen/Internal/DataRandom.cs)) і не дивиться на годинник. «Сьогодні» набору — параметр `--date`, стандартно 2027-01-11.

Опубліковані плани `medium` створюються без рушія: спершу обирається вільне місце, а потім блок, який у нього вміщується. Тест [`PlanFeasibilityTests`](../tests/NightPlanner.DataGen.Tests/PlanFeasibilityTests.cs) перевіряє, що ці плани допустимі.

## Frontend

[`src/NightPlanner.Web/`](../src/NightPlanner.Web/) — застосунок Blazor WebAssembly. Зараз він мінімальний:

- [`DemoSession`](../src/NightPlanner.Web/Services/DemoSession.cs) входить як демо-користувач і додає токен до запитів;
- [`MainLayout`](../src/NightPlanner.Web/Layout/MainLayout.razor) показує шапку з вибором користувача;
- [`Home`](../src/NightPlanner.Web/Pages/Home.razor) показує список майданчиків.

Решта можливостей доступна через API: http://localhost:8080/swagger або `/scalar`.

У Docker сторінки роздає nginx. Він же передає `/api` до API, тому браузер бачить одну адресу й CORS не потрібен ([`nginx.conf`](../src/NightPlanner.Web/nginx.conf)).

## Запуск

[`compose.yaml`](../compose.yaml) піднімає три контейнери: `db` (PostgreSQL 17), `api` і `web`. API під час старту застосовує міграції ([`DatabaseMigration`](../src/NightPlanner.Api/Persistence/DatabaseMigration.cs)). Команди й адреси — в [README.md](../README.md).

## Тести

| Проєкт | Що перевіряє | Потребує Docker |
|---|---|---|
| [`tests/NightPlanner.Domain.Tests/`](../tests/NightPlanner.Domain.Tests/) | стани, квоти, версії, серії | ні |
| [`tests/NightPlanner.Planning.Tests/`](../tests/NightPlanner.Planning.Tests/) | правила й алгоритми | ні |
| [`tests/NightPlanner.DataGen.Tests/`](../tests/NightPlanner.DataGen.Tests/) | детермінізм і допустимість даних | ні |
| [`tests/NightPlanner.Api.IntegrationTests/`](../tests/NightPlanner.Api.IntegrationTests/) | HTTP, база, транзакції, конкурентність | так |
| [`tests/NightPlanner.Benchmarks/`](../tests/NightPlanner.Benchmarks/) | швидкість і порівняння алгоритмів | ні |

Три прийоми, які варто знати перед читанням тестів:

- **Оракули.** Алгоритм порівнюється з простою повільною реалізацією на тисячах випадкових випадків. Наприклад, [`PlanOracle`](../tests/NightPlanner.Planning.Tests/Fakes/PlanOracle.cs) перебирає ніч похвилинно, незалежно від коду правил.
- **Справжня база.** [`PostgresContainer`](../tests/NightPlanner.Api.IntegrationTests/Infrastructure/PostgresContainer.cs) запускає PostgreSQL у контейнері, а [`ApiFactory`](../tests/NightPlanner.Api.IntegrationTests/Infrastructure/ApiFactory.cs) — весь API поверх нього.
- **Архітектурний тест.** [`DependencyTests`](../tests/NightPlanner.Planning.Tests/Architecture/DependencyTests.cs) стежить, щоб домен і рушій не залежали від бази та HTTP.

Збірка, перевірка стилю й усі тести запускаються на кожен push: [`ci.yml`](../.github/workflows/ci.yml).

---

Назад: [11. Платформа API](11-platform.md) · [Зміст](README.md)