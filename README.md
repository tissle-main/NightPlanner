# NightPlanner

Система планування астрономічних спостережень: розподіл часу телескопів між науковими програмами з урахуванням видимості, погоди, пріоритетів і квот.

## Запуск

Потрібен Docker.

```powershell
docker compose up -d --build
```

| Що | Адреса |
|---|---|
| Frontend | http://localhost:8081 |
| API, документація (Swagger UI) | http://localhost:8080/swagger |
| API, документація (Scalar) | http://localhost:8080/scalar |
| OpenAPI | http://localhost:8080/openapi/v1.json |
| Health checks | http://localhost:8080/health/live, http://localhost:8080/health/ready |
| PostgreSQL | localhost:5432, база й користувач `nightplanner` |

Пароль PostgreSQL за замовчуванням — `nightplanner_dev`, лише для локальної розробки. Інший пароль задається змінною `POSTGRES_PASSWORD` у файлі `.env` поруч із `compose.yaml` (файл ігнорується git).

API застосовує міграції під час запуску.

## Розробка

Потрібні .NET SDK 10 або новіший і Docker.

Стилі frontend — Tailwind CSS через standalone CLI, Node.js не потрібен. Перша збірка завантажує CLI для поточної платформи (≈100 МБ) у `.tools/` і перевіряє його SHA-256. Вхідний файл — `src/NightPlanner.Web/Styles/app.css`; `wwwroot/css/app.css` генерується під час `dotnet build` і в git не зберігається. Під час роботи над розміткою зручно тримати запущеним спостереження за змінами:

```powershell
dotnet msbuild src/NightPlanner.Web -t:WatchTailwindCss
```

```powershell
dotnet build NightPlanner.slnx
dotnet test --solution NightPlanner.slnx
```

Integration-тести піднімають PostgreSQL у контейнері через Testcontainers, тому Docker має бути запущений.

Щоб запустити API поза Docker, потрібна база з `compose.yaml`:

```powershell
docker compose up -d db
dotnet run --project src/NightPlanner.Api
```

## Документація

- [ARCHITECTURE.md](ARCHITECTURE.md) — архітектура і прийняті рішення
- [ALGORITHMS.md](ALGORITHMS.md) — алгоритми, складність, заміри
- [PROGRESS.md](PROGRESS.md) — щоденний прогрес
- [CODESTYLE.md](CODESTYLE.md) — стиль коду

## Припущення

- Довідники (майданчики, телескопи, інструменти, програми) створює генератор даних; API лише читає їх.
- Інструмент належить одному майданчику й сумісний лише з його телескопами. Тому умова «за ніч не більше ніж на одному телескопі» перевіряється в межах ночі майданчика.
- Годинні інтервали прогнозу погоди починаються на початку години UTC.
- Наукова програма в коді називається `ScienceProgram`, щоб не конфліктувати з класом `Program` хосту ASP.NET Core; таблиця — `programs`.
- Доменна модель дня 1 містить поняття, потрібні першому тижню. ToO, версії плану, серії, фонові задачі, обслуговування й дані про Місяць додаються разом із вимогами, де специфікація їх уводить (M5, M6, M10, M12, M15).
- Часи в доменній моделі мають бути в UTC і без секунд; округлення до хвилини — відповідальність того, хто викликає модель.
- Відстань між цілями рахується формулою гаверсинусів, математично еквівалентною формулі з arccos у специфікації. Arccos біля нуля втрачає точність: для тієї самої цілі він дає ≈10⁻⁶°, і `⌈d / SlewRate⌉` перетворює це на 1 хвилину наведення замість 0.