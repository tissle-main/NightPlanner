# 11. Платформа API

Цей розділ — про те, що спільне для всіх операцій. Код — у [`src/NightPlanner.Api/Infrastructure/`](../src/NightPlanner.Api/Infrastructure/) і [`src/NightPlanner.Api/Persistence/`](../src/NightPlanner.Api/Persistence/).

## Шлях запиту

Порядок задає [`Program`](../src/NightPlanner.Api/Program.cs):

1. [`RequestLoggingMiddleware`](../src/NightPlanner.Api/Infrastructure/Observability/RequestLoggingMiddleware.cs) — ідентифікатор запиту й запис у лог.
2. [`ErrorHandling`](../src/NightPlanner.Api/Infrastructure/Errors/ErrorHandling.cs) — перетворює помилки на відповіді.
3. [`ApiSecurity`](../src/NightPlanner.Api/Infrastructure/Security/ApiSecurity.cs) — перевіряє токен і роль.
4. Endpoint операції.

## Доступ

Токен JWT видає `POST /api/auth/token` для демо-користувачів ([`DemoUsers`](../src/NightPlanner.Api/Features/Auth/DemoUsers.cs)). Пароля немає, тому цей вхід працює лише з увімкненим `Auth:DemoUsersEnabled`.

| Роль | Що може змінювати |
|---|---|
| `PrincipalInvestigator` | блоки й серії власних програм |
| `Planner` | плани, термінові запити, прогнози, імпорт |
| `Operator` | погода, Місяць, обслуговування, конфігурація, виконання спостережень |
| `Analyst` | нічого, лише читає |

Захист має два рівні. Роль перевіряється на маршруті ([`Roles`](../src/NightPlanner.Api/Infrastructure/Security/Roles.cs)). Для блоків цього замало: керівник не має чіпати чужих програм, тому [`ProgramOwnerHandler`](../src/NightPlanner.Api/Infrastructure/Security/ProgramOwnerHandler.cs) порівнює користувача з керівником програми.

Кожен новий маршрут закритий для анонімних користувачів, доки це явно не змінено.

## Помилки

Кожна помилка повертається як ProblemDetails з машинно-читаним `code` і `traceId`. Доменні помилки перетворює [`DomainExceptionHandler`](../src/NightPlanner.Api/Infrastructure/Errors/DomainExceptionHandler.cs):

| Вид помилки | Статус | Приклад |
|---|---|---|
| `Validation` | 422 | `ob_duration_invalid` |
| `Conflict` | 409 | `quota_exceeded` |
| `NotFound` | 404 | `plan_assignment_not_found` |

Помилки, які знаходить сам endpoint, будує [`ProblemResults`](../src/NightPlanner.Api/Infrastructure/Errors/ProblemResults.cs): помилки полів — `validation_failed`, порушення правил плану — `plan_conflict`, цикл — `dependency_cycle`. Непередбачена помилка дає 500 без внутрішніх подробиць.

## Транзакції й блокування

Публікація, погода, відкликання й термінові запити можуть одночасно змінювати той самий план і ті самі квоти. Щоб вони не заважали одна одній, діє єдиний порядок:

1. заблокувати рядки **ночей** за зростанням ідентифікатора;
2. заблокувати рядки **програм** за зростанням ідентифікатора;
3. лише тепер прочитати дані, перевірити й змінити.

Однаковий порядок виключає взаємне блокування, а читання після блокувань гарантує свіжі дані. Блокування — в [`PlanLock`](../src/NightPlanner.Api/Persistence/PlanLock.cs), а повний крок «заблокувати й завантажити» — у [`PlanOpener`](../src/NightPlanner.Api/Features/Plans/PlanOpener.cs).

Операції, що лише рахують (чернетка, прогноз, пошук вільного часу), нічого не блокують. Вони читають дані в транзакції Repeatable Read, тобто на один момент часу.

База має власний захист на випадок помилки в коді: унікальні індекси, зовнішні ключі та перевірку `used + reserved <= allocated`. Вони описані в [`src/NightPlanner.Api/Persistence/Configurations/`](../src/NightPlanner.Api/Persistence/Configurations/). Обґрунтування кожного рішення — в [ARCHITECTURE.md](../ARCHITECTURE.md), розділ 3.5.

## Ідемпотентність

Якщо відповідь на публікацію загубилася в мережі, клієнт не знає, чи вона відбулася. З заголовком `Idempotency-Key` він може безпечно повторити запит.

[`IdempotencyStore.FindOrBeginAsync`](../src/NightPlanner.Api/Infrastructure/Idempotency/IdempotencyStore.cs) записує ключ першим у транзакції операції:

- ключ новий — операція виконується, а відповідь зберігається разом зі змінами;
- ключ уже був — повертається збережена відповідь;
- ключ використано для іншого запиту — 422 `idempotency_key_reused`;
- операцію відхилено — ключ відкочується разом із нею, і запит можна повторити.

Заголовок підтримують публікація плану й ToO.

## Логи й метрики

Кожна відповідь має заголовок `X-Correlation-ID`. Те саме значення є в `traceId` помилки, у логах запиту й у логах фонової задачі, яку він створив ([`CorrelationId`](../src/NightPlanner.Api/Infrastructure/Observability/CorrelationId.cs)).

Метрики: тривалість планування ([`PlanningMetrics`](../src/NightPlanner.Api/Infrastructure/Observability/PlanningMetrics.cs)) та розмір черги, прогрес і тривалість задач ([`JobMetrics`](../src/NightPlanner.Api/Jobs/JobMetrics.cs)).

Стан сервісу показують `/health/live` (процес працює) і `/health/ready` (база доступна) — [`HealthEndpoints`](../src/NightPlanner.Api/Infrastructure/Health/HealthEndpoints.cs).

## Час

Поточний час береться лише з `TimeProvider`, а в рушій передається параметром. Тому тести можуть обрати будь-який момент.

---

Назад: [10. Імпорт розкладу](10-schedule-imports.md) · Далі: [12. Дані, frontend і тести](12-data-web-tests.md)