# NightPlanner

Тестове завдання .NET Backend (Middle / Strong Middle): система планування астрономічних спостережень. Розподіляє час 8 телескопів трьох майданчиків між науковими програмами з урахуванням видимості, погоди, пріоритетів, квот і залежностей. Головна складність — бізнес-правила й алгоритми, а не CRUD.

Специфікація — PDF «NightPlanner-test-task-NET-Backend». Вимоги позначені M1–M15 (обов'язкові) і B1–B6 (додаткові), правила допустимості плану — I1–I14. У тестах, комітах і документації посилаємося на ці коди; в описах і коментарях коду `src/` — ні (CMT-1).

## Стек

Обґрунтування кожного вибору й відкинуті альтернативи — в [ARCHITECTURE.md](ARCHITECTURE.md).

- **Backend:** .NET 10, ASP.NET Core Minimal APIs, Microsoft.AspNetCore.OpenApi; UI до документа — Scalar.AspNetCore і Swashbuckle.AspNetCore.SwaggerUI (лише UI, без генератора Swashbuckle).
- **Дані:** PostgreSQL 17, EF Core 10 + Npgsql. Масовий запис — Npgsql binary COPY. EF Core InMemory і SQLite не використовуємо ніде.
- **JSON:** System.Text.Json, великі файли — потоком (`DeserializeAsyncEnumerable`, NDJSON по рядку).
- **Валідація запитів:** FluentValidation. Доменні інваріанти — у домені, а не у валідаторах.
- **Помилки:** вбудовані ProblemDetails + `IExceptionHandler`.
- **Безпека:** JwtBearer з тестовим endpoint видачі токенів, авторизація за ресурсом через `IAuthorizationHandler`.
- **Спостережуваність:** `ILogger` з `[LoggerMessage]`, JSON-консоль, OpenTelemetry, `System.Diagnostics.Metrics`. Correlation ID — W3C `traceId`.
- **Фонові задачі:** власна черга в таблиці PostgreSQL + `BackgroundService`.
- **Алгоритми:** лише BCL, без сторонніх солверів.
- **Тести:** TUnit (з вбудованими assertions), CsCheck, Testcontainers.PostgreSql, Microsoft.AspNetCore.Mvc.Testing, Microsoft.Extensions.TimeProvider.Testing, NetArchTest.Rules, BenchmarkDotNet. Бібліотек для моків немає (TST-4).
- **Frontend:** Blazor WebAssembly + Tailwind CSS 4 (standalone CLI, без Node.js), діаграма Ганта й граф залежностей на SVG. Стилі — лише утилітні класи Tailwind у розмітці; `Styles/app.css` — вхідний файл, `wwwroot/css/app.css` генерується збіркою й ігнорується git.
- **Інфраструктура:** `docker compose up` піднімає API, БД і frontend. GitHub Actions на кожен push: збірка, `dotnet format style/analyzers --verify-no-changes`, unit- та integration-тести. Версії пакетів — у `Directory.Packages.props`.

Не використовуємо: MediatR, AutoMapper, репозиторії поверх EF Core, Hangfire/Quartz, бібліотеки для моків.

TUnit працює на Microsoft.Testing.Platform, тому в `global.json` має бути `"test": { "runner": "Microsoft.Testing.Platform" }`. Тести виконуються паралельно за замовчуванням: integration-тести створюють власні дані, а тести, яким потрібна ізольована БД, позначаються `[NotInParallel]` або отримують окрему БД.

## Стиль коду

Написання коду й стиль — дві окремі операції ([CODESTYLE.md](CODESTYLE.md), «Як перевіряти»). Під час написання CODESTYLE.md не читаємо: увага на поведінці й правилах предметної області. Дотримуємося лише правил структури, які дорого виправляти потім:

- FMT-1: код, коментарі, логи й винятки — англійською.
- CMT-1, CMT-2: типи й члени типів у `src/` описуємо XML-документацією (`///`) без посилань на специфікацію та її коди; тести й міграції не описуємо. Коментар `//` — лише всередині методу й лише справді необхідний.
- FMT-2: UTF-8, LF, файл без завершального переводу рядка (це стосується й `.md`).
- FMT-3: кожен тип в окремому файлі, без вкладених типів. Тому вертикальний зріз — це папка з кількома файлами, а не один файл.
- TYP-5: primary constructor скрізь, де можливо; перевірка аргументів — у статичних методах, які викликають ініціалізатори. Виняток — `record` з перевіркою чи перетворенням властивостей: він непозиційний, з явним конструктором і параметрами `camelCase`.
- DAT-2: час лише в UTC і лише через `TimeProvider`.
- TYP-2, TYP-6, ASY-1, ASY-2, DAT-1, LOG-3: мінімальна видимість (`internal` за замовчуванням); DTO й value objects — `sealed record`; введення-виведення асинхронне, `CancellationToken` — останній параметр; точні величини — `decimal`; секрети не логуємо.
- TST-1…TST-5: назви тестів, `//Arrange //Act //Assert`, stub-и в `Fakes/`, поведінку БД перевіряємо тільки integration-тестами.

Коли зміна збирається, тести зелені, а для складної логіки пройдено рев'ю (розділ «Перевірка зміни»), перед комітом запускаємо агента `style-reviewer` (`.claude/agents/style-reviewer.md`) з базою порівняння, зазвичай `origin/main`. Він читає CODESTYLE.md і diff, виправляє оформлення за правилами з позначками [рев'ю] і [структура], повторює збірку й тести й повідомляє про порушення, які сам не виправляє. Рішення по них — за автором зміни.

Правило, яке може перевірити аналізатор, переводимо в `.editorconfig`: те, що ловить збірка, не потрібно пам'ятати ні під час написання, ні в проході по стилю.

## Перевірка зміни

Порядок для кожної зміни коду:

1. Код і тести пишемо в тій самій сесії: автор знає, що й навіщо змінено, і це найдешевше місце для перевірки.
2. Тести виводимо зі специфікації (правила I1–I14, приклади з розділів 3–4, граничні випадки з вимог), а не з написаного коду: тест, що повторює код, підтвердить і його помилку.
3. Збірка з `-warnaserror` і всі тести зелені.
4. Лише для складної логіки — незалежне рев'ю diff на відповідність специфікації через `/code-review`: рецензент зі свіжим контекстом бачить хибне розуміння вимог, яке автор переносить і в код, і в тести. Складна логіка — це правила I1–I14, стратегії й алгоритми планування (M3, M5, M8, M13, M14), квоти, конкурентність і межі транзакцій. Для зрізів, CRUD, інфраструктури й документації цей крок пропускаємо.
5. Прохід по стилю агентом `style-reviewer` (розділ «Стиль коду»).
6. Зупиняємось: зміни лишаються незакоміченими, автор переглядає їх сам. Коміт, push і PR — лише після згоди автора.

## Архітектура

Моноліт із чистим ядром і вертикальними зрізами. Обґрунтування й альтернативи — в [ARCHITECTURE.md](ARCHITECTURE.md).

```
src/
  NightPlanner.Domain/     агрегати й value objects, 0 залежностей
  NightPlanner.Planning/   правила I1–I14, стратегії, алгоритми; залежить лише від Domain
  NightPlanner.Api/        Features/ (зрізи), Persistence/ (EF, міграції), Jobs/, Infrastructure/
  NightPlanner.Web/        Blazor WebAssembly; у Docker його роздає nginx і проксує /api на API
  NightPlanner.DataGen/    детермінований генератор даних (seed, scale); залежить лише від Domain
tests/
  NightPlanner.DataGen.Tests/,
  NightPlanner.Domain.Tests/, NightPlanner.Planning.Tests/ (+ архітектурні тести),
  NightPlanner.Api.IntegrationTests/ (Testcontainers), NightPlanner.Benchmarks/ (BenchmarkDotNet)
```

Проєкт додаємо тоді, коли в ньому з'являється перший реальний код, а не «про запас».

## Команди

```powershell
dotnet build NightPlanner.slnx
dotnet test --solution NightPlanner.slnx                        # integration-тестам потрібен запущений Docker
dotnet format style NightPlanner.slnx --verify-no-changes
dotnet format analyzers NightPlanner.slnx --verify-no-changes
dotnet ef migrations add <Name> --project src/NightPlanner.Api --output-dir Persistence/Migrations
docker compose up -d --build                                    # web :8081, api :8080 (/swagger, /scalar), postgres :5432
docker compose run --rm api seed --scale medium                 # тестові дані; --reset замінює наявні
```

- `dotnet sln add` у SDK 11 ламається на проєктах, що посилаються на Domain, тому `NightPlanner.slnx` редагуємо вручну.
- Після `dotnet new` і `dotnet ef migrations add` прибираємо BOM, CRLF і завершальний перевод рядка (FMT-2).
- Назви тестів з `_` (TST-1) конфліктують з CA1707, тому в `tests/.editorconfig` його вимкнено.
- `dotnet build` проєкту Web запускає Tailwind standalone CLI (`src/NightPlanner.Web/Tailwind.targets`). CLI завантажується в `.tools/` і перевіряється за SHA-256. Щоб оновити Tailwind, змініть `TailwindVersion` і всі хеші з `sha256sums.txt` відповідного релізу.
- Спостереження за стилями: `dotnet msbuild src/NightPlanner.Web -t:WatchTailwindCss`.

Правила, які не можна порушувати:

- Domain і Planning не посилаються на EF Core чи ASP.NET Core і тестуються без БД і веб-сервера.
- Кожне правило I1–I14 реалізоване рівно один раз і зареєстроване в `RuleSet`. Планувальник, ручні зміни, ToO, погода, відкат та імпорт використовують ті самі реалізації.
- Нове правило чи стратегія додається новими файлами й реєстрацією, без змін у наявних правилах і стратегіях (перевіряється в M15 через `git diff --stat`).
- Інваріанти (стани OB, квоти, стани плану, серії) захищає доменна модель: приватні сеттери, методи переходів, недопустимі переходи відхиляються. Бізнес-логіки в endpoint-ах і EF-конфігураціях немає.
- Алгоритми працюють на знімку даних у пам'яті (`PlanningSnapshot`), який завантажується один раз. Поточний час передається явно.
- Без шарів, інтерфейсів і медіаторів «про запас».
- Константи не дублюємо. Коди доменних помилок — у `ErrorCodes`; межі значень — константи типу-власника (`ObservationBlock.MaxDurationMinutes`) або спільні в `Limits`. EF-конфігурації будують довжини стовпців і SQL check-обмежень із цих констант (`FormattableString.Invariant`), тести теж посилаються на них, а не на літерали. Імена обмежень БД, на які посилається код, — константи в класі конфігурації. Зрізи працюють з `DbContext` напряму.

## Інваріанти предметної області

- Інтервали напіввідкриті `[Start, End)`: дотикання не є перетином.
- Усе зберігається в UTC з точністю до хвилини. Ніч може переходити через північ UTC.
- Час без прогнозу погоди (а для OB з місячними обмеженнями — без даних про Місяць) непридатний.
- `Used + Reserved ≤ Allocated` для кожної програми за будь-якого порядку конкурентних операцій.
- Для пари (майданчик, ніч) не більше одного опублікованого плану.
- Планувальник детермінований: однакові вхідні дані й поточний час дають однаковий результат.
- `async`/`await` наскрізно з `CancellationToken`, без `.Result` і `.Wait()`.
- Помилки — ProblemDetails (RFC 9457) з машинно-читаним `code` (`dependency_cycle`, `plan_conflict`, `quota_exceeded`…).

## Документація

| Файл | Що містить |
|---|---|
| README.md | Запуск, генерація даних, тести, демо-користувачі, що зроблено, прийняті припущення |
| PROGRESS.md | Щоденні записи |
| ARCHITECTURE.md | Структура, напрям залежностей, агрегати, межі транзакцій, конкурентність, фонові задачі, альтернативи |
| ALGORITHMS.md | Для M2–M8 і M10–M14: ідея, структури даних, складність, граничні випадки, заміри й порівняння |

Неоднозначну вимогу не вгадуємо мовчки: приймаємо обґрунтоване припущення й записуємо його в README.

## Робочий процес

- Невеликі осмислені коміти, без одного великого коміту наприкінці.
- Claude не комітить і не пушить, доки автор не переглянув зміни й не погодився. Виняток — виправлення CI чи конфліктів у PR з увімкненим Auto-fix.
- Кожна зміна — в окремій гілці (`feature/…`, `fix/…`, `docs/…`) з pull request у `main`. Напряму в `main` не комітимо.