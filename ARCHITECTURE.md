# Архітектура NightPlanner

> Чернетка. Рішення нижче прийняті до початку реалізації. Розділи, позначені «план», уточнюються в міру виконання відповідних вимог.

## 1. Що визначає архітектуру

| Вимога специфікації | Наслідок |
|---|---|
| Алгоритми планування й перевірки правил запускаються й тестуються без веб-сервера і БД | Рушій планування — окрема бібліотека без інфраструктурних залежностей |
| Правила розділу 3 не дублюються: усі сценарії спираються на ті самі реалізації | Правила I1–I14 реалізовані один раз і викликаються з усіх сценаріїв |
| Інваріанти захищені доменною моделлю, а не розкидані по сервісах | Багата доменна модель зі станами й методами переходів |
| Без порожніх прохідних шарів і абстракцій заради абстракцій | Мінімум проєктів, без медіатора й репозиторіїв поверх EF Core |
| M15: нове обмеження без змін у наявних правилах і стратегіях | Правила реєструються як незалежні компоненти |
| План на 7 000 OB за 2 с, прогноз на 30 ночей за 60 с, дані з БД — один раз | Алгоритми працюють на знімку даних у пам'яті |
| Спільний механізм фонових задач, без втрат після перезапуску, послідовно в межах майданчика | Черга задач у БД з власним воркером |
| Атомарність публікації, ToO, каскаду; квоти без гонок | Один процес, одна БД, явні транзакції |
| Один розробник, 15 днів, `docker compose up` | Моноліт, без розподілених компонентів |

## 2. Структура рішення

Моноліт із чистим ядром і вертикальними зрізами.

```
src/
  NightPlanner.Domain/        агрегати, value objects, доменні помилки; 0 залежностей
  NightPlanner.Planning/      правила I1–I14, стратегії, алгоритми; залежить лише від Domain
  NightPlanner.Api/           хост
    Features/                 вертикальні зрізи: папка на use case
    Persistence/              DbContext, EF-конфігурації, міграції, завантаження знімків
    Jobs/                     черга фонових задач і обробники
    Infrastructure/           автентифікація, ProblemDetails, correlation ID, метрики, health checks
  NightPlanner.DataGen/       детермінований генератор даних (seed, scale)
tests/
  NightPlanner.Domain.Tests/
  NightPlanner.Planning.Tests/
  NightPlanner.Api.IntegrationTests/
  NightPlanner.Benchmarks/
```

Напрям залежностей:

```
Api ──► Planning ──► Domain
 └────────────────► Domain
Api ──► DataGen ──► Domain
```

Напрям перевіряється архітектурним тестом (NetArchTest): Domain і Planning не посилаються на EF Core, ASP.NET Core та Npgsql.

Вертикальний зріз — папка в `Features/`, наприклад `Features/Plans/Publish/`, з endpoint, запитом, відповіддю, валідатором і обробником. Кожен тип — в окремому файлі (CODESTYLE FMT-3). Обробник працює з `DbContext` напряму.

## 3. Ключові рішення

### 3.1. Правила допустимості як незалежні компоненти

Кожне правило I1–I14 — окремий клас у `Planning/Rules`, зареєстрований у `RuleSet` (I1–I11 — з M3). Правило має дві операції:

- `Restrict` — звужує множину допустимих моментів початку (`StartWindows`) для OB, телескопа й інструмента. Нею користуються стратегії, щоб не перебирати час похвилинно.
- `Check` — перевіряє конкретне призначення в контексті плану й повертає порушення. Нею користуються публікація, ручні зміни, ToO, перепланування, відкат і property-based тести.

Умова правила записана один раз: `StartRule.Check` питає, чи переживає початок призначення той самий `Restrict`, а `SeparationRule` (I6, I7, I11) обидві операції будує з одного опису заборонених моментів поруч з іншим призначенням.

Крім пронумерованих правил, набір містить `NotInPastRule`: призначення не може починатися раніше поточного моменту. Специфікація вимагає цього не окремим кодом, а змістом: ніч, що триває, планують від поточного моменту.

Готовий план перевіряє `NightPlanChecker`: `Check` — перед публікацією, `CheckChange` — після ручної зміни. Блоки опублікованого плану вже Scheduled, а їхні хвилини зарезервовані, тоді як правила I9 і I10 описують план, який ще ніде не враховано. Тому `CheckChange` спершу повертає знімок у стан «без цього плану», і правила про публікацію нічого не знають.

Перевірка імпорту (M4, `Planning/ScheduleImports`) — свідомий виняток. `Check` порівнює призначення попарно в межах однієї ночі, а в імпорті до 200 000 записів, і перетини треба порахувати, не перебираючи пар. Тому I6 та I11 мають там окремий алгоритм підрахунку. Щоб зміст правил не розійшовся, property-based тест порівнює знайдені пари з порушеннями, які повертають `TelescopeOverlapRule` та `InstrumentOverlapRule`.

Порядок реєстрації задає порядок причин непризначення (`NOT_VISIBLE → … → NO_FREE_TIME`). Набір правил для ToO визначається властивістю правила `AppliesToTargetOfOpportunity`, а не умовами в коді сценаріїв: `RuleSet` відбирає правила для блока сам. Для ToO діють I1–I6 та I11 (I3 перевіряє вікно запиту); I7–I10 — ні.

Очікувана зміна для M15: нові класи `MaintenanceWindowRule` і `MoonRule`, нові сутності й міграція, endpoint-и введення даних, розширення генератора, рядки реєстрації в `RuleSet` і нові значення причин непризначення. Наявні правила й стратегії не змінюються.

Перепланування (`Planning/Replanning/NightReplanner`) отримує код порушеного правила параметром: M6 передає I4, а обслуговування (M15) передасть своє правило.

### 3.2. Знімок даних замість доступу до БД з алгоритмів

Зріз завантажує `PlanningSnapshot` (кандидати, видимість, прогнози, конфігурацію ночі, квоти, опубліковані призначення) одним набором запитів з проєкціями та `AsNoTracking`. Алгоритм — чиста функція від знімка і явно переданого поточного часу. Результат застосовується до агрегатів у транзакції.

Наслідки: детермінізм, тести без БД, прогноз M12 моделює 30 ночей на одному знімку, паралельне планування M13 не має спільного змінюваного стану.

### 3.3. Агрегати

| Агрегат | Інваріанти |
|---|---|
| `ObservationBlock` (+ `Dependency`) | Валідні параметри (тривалість 5–480 хв, погодні обмеження, вікно старту); вимоги покриває хоча б один інструмент; лише допустимі переходи життєвого циклу розділу 2.1; лічильник збоїв і `Abandoned` після третього; причина повернення в `Pending`; залежності змінюються лише в `Pending`: без повторів і залежності від себе, лише від блоків тієї самої програми, які ще можуть виконатися |
| `ScienceProgram` | `Used + Reserved ≤ Allocated`; зміни лише через `Reserve`, `Release`, `Consume` |
| `Night` (+ `InstrumentInstallation`) | Інструмент установлено лише на сумісний телескоп свого майданчика, не більше ніж на один телескоп за ніч, у межах `Ports` |
| `Instrument` (+ `InstrumentCompatibility`) | Нормалізована множина можливостей; сумісність лише з телескопами свого майданчика |
| `NightPlan` (+ `Assignment`) | `Draft → Published → Closed`; OB має не більше одного призначення в плані; закритий план не змінюється. Версії — з M10 |
| `CadenceSeries` (з M12) | Інтервали екземплярів; `Missed`, `Failed` після більше ніж ⌊K/3⌋ пропусків, каскад на решту екземплярів |

Довідники `Site`, `Telescope`, `Target`, `VisibilityWindow` і `WeatherForecastHour` перевіряють лише власні значення.

Переходи OB, що змінюють квоту, приймають агрегат програми параметром (`block.Schedule(program)`, `block.Complete(program, at)`): OB не може стати `Scheduled` без резерву, а `Completed` — без списання. Тому квота й стан OB не розходяться, хоч би який сценарій виконував перехід.

ToO (M5) — той самий `ObservationBlock`, але без програми (`ProgramId = null`): життєвий цикл, перевірки параметрів і місце в плані однакові, а окремий агрегат дублював би їх. Вікно зберігається як обмеження старту: `EarliestStart = WindowStart`, `LatestStart = Deadline − D`. Квоти в нього немає, тому переходи приймають `null` замість програми, а звичайний блок без своєї програми модель відхиляє. ToO не має залежностей, не витісняється й не змінюється вручну (`too_fixed`).

Агрегати посилаються один на одного лише через ідентифікатори, без навігаційних властивостей: так знімок для планувальника завантажується простими запитами, а EF не підтягує чужі агрегати.

Публікація, ToO, каскадне відкликання й перепланування змінюють кілька агрегатів в одній транзакції. Це свідомий відступ від правила «один агрегат на транзакцію»: специфікація вимагає атомарності цих операцій, а всі агрегати живуть в одній БД.

### 3.4. Модель даних

Схема після міграції `DomainModel`. Імена — як у БД (snake_case). Частини агрегатів (`dependencies`, `instrument_installations`, `instrument_compatibilities`, `assignments`) зберігаються в окремих таблицях і видаляються разом із власником.

```mermaid
erDiagram
    sites ||--o{ telescopes : has
    sites ||--o{ instruments : owns
    sites ||--o{ nights : has
    sites ||--o{ weather_forecast_hours : "forecast for"
    instruments ||--o{ instrument_compatibilities : "fits on"
    telescopes ||--o{ instrument_compatibilities : accepts
    nights ||--o{ instrument_installations : configures
    telescopes ||--o{ instrument_installations : carries
    instruments ||--o{ instrument_installations : "installed as"
    targets ||--o{ visibility_windows : "visible in"
    nights ||--o{ visibility_windows : contains
    programs ||--o{ observation_blocks : submits
    targets ||--o{ observation_blocks : observes
    observation_blocks ||--o{ dependencies : "depends on"
    observation_blocks ||--o{ dependencies : "precedes"
    nights ||--o{ night_plans : "planned by"
    night_plans ||--o{ assignments : contains
    idempotency_records
    background_jobs
    night_plans ||--o{ unscheduled_plan_blocks : "could not place"
    observation_blocks ||--o{ unscheduled_plan_blocks : "left out of"
    observation_blocks ||--o{ assignments : "assigned in"
    telescopes ||--o{ assignments : "runs on"
    instruments ||--o{ assignments : uses

    sites {
        int id PK
        varchar name UK
        varchar time_zone_id
    }
    telescopes {
        int id PK
        int site_id FK
        varchar name "unique per site"
        int change_over_minutes
        float slew_rate_deg_per_min
        int settle_minutes
        int ports "1..3"
    }
    instruments {
        int id PK
        int site_id FK
        varchar name UK
        varchar[] capabilities
    }
    instrument_compatibilities {
        int instrument_id PK,FK
        int telescope_id PK,FK
    }
    nights {
        int id PK
        int site_id FK "unique with date"
        date date
        timestamptz start
        timestamptz end "end > start"
    }
    instrument_installations {
        int night_id PK,FK
        int instrument_id PK,FK "one telescope per night (I11)"
        int telescope_id FK
    }
    targets {
        int id PK
        varchar name UK
        float right_ascension_deg "0..360"
        float declination_deg "-90..90"
    }
    visibility_windows {
        bigint id PK
        int target_id FK
        int night_id FK
        timestamptz start
        timestamptz end
    }
    programs {
        int id PK
        varchar name UK
        varchar category "A, B, C"
        varchar principal_investigator_id
        int allocated_minutes
        int used_minutes
        int reserved_minutes "used + reserved <= allocated"
    }
    observation_blocks {
        int id PK
        int program_id FK "null for ToO"
        int target_id FK
        int duration_minutes "5..480"
        varchar[] required_capabilities
        numeric max_cloud_cover
        numeric max_seeing
        timestamptz earliest_start "time-critical window"
        timestamptz latest_start
        timestamptz submitted_at
        varchar status
        int failed_attempts "0..3"
        varchar last_return_reason
        timestamptz started_at
        timestamptz completed_at
    }
    dependencies {
        int observation_block_id PK,FK
        int predecessor_id PK,FK
        int lag_minutes
    }
    weather_forecast_hours {
        bigint id PK
        int site_id FK "unique with start"
        timestamptz start "whole UTC hour"
        numeric cloud_cover
        numeric seeing
        numeric humidity
        numeric wind_speed
    }
    night_plans {
        uuid id PK
        int night_id FK "one Published per night"
        varchar status "Draft, Published, Closed"
        varchar strategy "null for generated plans"
        timestamptz created_at
        timestamptz published_at
        timestamptz closed_at
    }
    assignments {
        int id PK
        uuid plan_id FK "unique with observation_block_id"
        int observation_block_id FK
        int telescope_id FK
        int instrument_id FK
        timestamptz start
        timestamptz end
    }
    unscheduled_plan_blocks {
        uuid plan_id PK,FK
        int observation_block_id PK,FK
        varchar reason "NOT_VISIBLE ... NO_FREE_TIME"
    }
    background_jobs {
        uuid id PK "for weather: the client's update id"
        bigint sequence "order of acceptance"
        varchar type
        varchar partition_key "site:1; jobs of a partition run in order"
        varchar status "Queued, Running, Completed, Failed"
        int attempts "0..5"
        jsonb payload
        jsonb result
        varchar error_code
        text error_message
        varchar trace_parent
        timestamptz created_at
        timestamptz started_at
        timestamptz retry_at
        timestamptz finished_at
    }
    idempotency_records {
        varchar user_id PK
        varchar key PK
        varchar request "what the key was used for"
        jsonb response
        timestamptz created_at
    }
```

Непризначені OB чернетки зберігаються (≈7 000 рядків через binary COPY), щоб наступні сторінки списку читалися з того самого результату, а не з повторної побудови. `PlanValue` не зберігається: він обчислюється з незмінних властивостей OB тим самим `ObservationScore`, що й під час планування.

Цілісність на рівні БД (вимога розділу 5 специфікації), навіть якщо доменну модель обійти:

- зовнішні ключі між усіма таблицями; видалення каскадне лише для частин агрегату;
- частковий унікальний індекс `ux_night_plans_published_night` (`night_id` WHERE `status = 'Published'`): не більше одного опублікованого плану на пару (майданчик, ніч), бо ніч належить одному майданчику;
- первинний ключ `instrument_installations (night_id, instrument_id)`: інструмент за ніч стоїть не більше ніж на одному телескопі (I11);
- check-обмеження: `end > start` для інтервалів, `used + reserved <= allocated` для квот, діапазони тривалості, хмарності, координат, портів, заборона залежності OB від самого себе, програма або вікно старту в кожного OB (без програми буває лише ToO).

Відкладено до вимог, у яких поняття з'являються: версії плану й аудит (M10), серії й сповіщення (M12), вікна обслуговування й дані про Місяць (M15), користувачі (день 2).

### 3.5. Транзакції й конкурентність

- Побудова чернетки (M3) читає знімок в одній транзакції Repeatable Read: кілька запитів мають бачити той самий стан. Алгоритм працює поза транзакцією, а чернетка записується окремою. Застаріла чернетка нічого не псує: вона не змінює OB і квот, а перед публікацією перевіряється повторно.
- Подання блоків і зміна залежностей (M2) блокують рядок програми (`SELECT … FOR NO KEY UPDATE`, `Persistence/ProgramLock`): дві зміни, допустимі поодинці, разом можуть утворити цикл. Оптимістичний токен на блоці цього не виявив би, бо кожна зміна пише свій блок. Відкликання з каскадом (M7) має брати те саме блокування.
- Публікація й ручні зміни (M3) виконуються в одній транзакції Read Committed із блокуванням рядків (`Persistence/PlanLock`, `Features/Plans/PlanOpener`):
  1. запис `Idempotency-Key`, якщо він є;
  2. рядок ночі — усі зміни плану однієї ночі йдуть по черзі;
  3. рядки програм за зростанням ідентифікатора — квоти, стани OB і залежності не змінюються до кінця транзакції;
  4. лише після цього читаються план, OB, програми і знімок, перевіряються всі правила й записуються зміни.
- З двох одночасних публікацій однієї ночі друга чекає на рядок ночі, бачить опублікований план і отримує 409 `night_already_published`. Публікації різних майданчиків зі спільною програмою чекають на рядок програми й перевіряють квоту вже з урахуванням першої. Однаковий порядок блокувань виключає взаємне блокування.
- ToO (M5) бере ті самі блокування в тому самому порядку, але для кількох ночей: рядки всіх ночей у вікні за зростанням ідентифікатора, далі програми всіх блоків їхніх планів. Одна транзакція охоплює ключ ідемпотентності, створення ToO, повернення витіснених у Pending, їх повторне призначення й зміну плану. Поточний час читається після блокувань: поки запит чекав, міг початися ще один блок. Якщо місця немає, транзакція відкочується, і в БД не лишається нічого.
- Обмеження БД лишаються другою лінією захисту: частковий унікальний індекс опублікованого плану й check-обмеження `used + reserved <= allocated`.
- Чому не оптимістичне блокування (`xmin`), як планувалося спершу: конфлікт виявлявся б лише під час запису, і публікацію, для якої квоти вистачає, довелося б повторювати або відхиляти через сторонню зміну тієї самої програми. Блокування коротке (перевірка плану — мілісекунди), а відповідь завжди пояснює справжню причину.
- Оновлення погоди (M6) — одна транзакція: запис прогнозу, рядки всіх зачеплених ночей, рядки всіх програм, зняття й додавання призначень, завершення задачі. Прогноз пишеться до блокування ночей, а блокуються й ночі без плану. Тому публікація або закінчується раніше, і оновлення бачить її план, або чекає й перевіряє план за новим прогнозом.
- Погода блокує всі програми, бо вільний час може отримати OB будь-якої з них, а який саме, відомо лише після заповнення. Подання OB і публікації чекають: на `medium` це до 1,6 с для прогнозу на тиждень. З тієї ж причини оновлення різних майданчиків паралельні в черзі, але саме перепланування виконують по черзі. Альтернатива — планувати без блокувань і повторювати за конфлікту — скоротила б очікування, але додала б повтори, які тут не окуповуються.
- Одночасні зміни одного плану не конфліктують, а чекають одна на одну на рядку ночі. Друга бачить стан після першої: оновлення погоди враховує ручну зміну, а ручна зміна перевіряється за новим планом і за порушення отримує `409`. Жодна зміна не губиться мовчки.
- Публікація й ToO підтримують `Idempotency-Key`: ключ і відповідь зберігаються в тій самій транзакції, що й зміна. Ключ вставляється першим через `ON CONFLICT DO NOTHING`: одночасний запит із тим самим ключем чекає завершення першого і повертає його відповідь, а після відкату виконується сам.

### 3.6. Фонові задачі

Один механізм (`Api/Jobs`) для погоди (M6), прогнозу (M12) та імпорту (M14): таблиця `background_jobs` і `JobWorker` (`BackgroundService`) з кількома паралельними воркерами (`Jobs:Workers`, за замовчуванням 4). Новий тип задачі — це обробник `IJobHandler`, зареєстрований за ключем типу. Прогрес і скасування додаються в M12, першій вимозі, якій вони потрібні.

- **Приймання.** Відповідь `202` повертається після коміту рядка задачі. Ідентифікатор оновлення від клієнта — первинний ключ, тому повторне надсилання не створює другої задачі, а повертає стан першої. Той самий ідентифікатор з іншим вмістом — 422.
- **Порядок.** Ключ розділу — майданчик. Номер `sequence` береться до коміту, тож без захисту пізніша задача могла б стати видимою раніше. Тому приймання бере транзакційний advisory lock розділу: порядок номерів збігається з порядком комітів.
- **Виконання.** Воркер бере сесійний advisory lock розділу (`pg_try_advisory_lock`) і виконує найстаршу незавершену задачу. Різні розділи виконуються паралельно.
- **Перезапуск.** Lock належить тому самому з'єднанню, на якому обробник робить усю роботу. Якщо процес чи з'єднання зникає, сервер одночасно відкочує транзакцію і відпускає lock, і задачу у стані `Running` одразу бере інший воркер. Результат і стан `Completed` записуються в одній транзакції зі змінами, тому наслідки застосовуються рівно один раз.
- **Збої.** `DomainException` одразу дає `Failed`, бо ті самі дані порушать те саме правило знову. Інші помилки повторюються до 5 спроб із паузами 5, 10, 20 і 40 с (`Jobs:RetryDelay`), щоб короткий збій не вичерпав їх усі; наступні задачі розділу тим часом чекають, бо порядок строгий. Спроби рахуються від запуску, тому задача, яка щоразу зупиняє процес, теж завершується (`job_interrupted`). Після `Failed` черга розділу йде далі. Поки БД недоступна, нові спроби не починаються: воркер чекає інтервал опитування.
- **Втрачений lock.** Воркер, який втратив з'єднання, втратив і lock, але може далі працювати на новому з'єднанні. Тому стан і номер спроби — токени конкурентності: щойно інший воркер почав наступну спробу, попередній не може зберегти ні результат, ні збій, і його транзакція відкочується.
- **Пробудження.** Після коміту воркер отримує сигнал у пам'яті; опитування раз на 5 с знаходить задачі інших екземплярів і ті, що лишилися після перезапуску.
- **Спостережуваність.** `traceparent` запиту зберігається із задачею, тож її логи мають той самий correlation ID. Метрики: `nightplanner.jobs.queue.size` і `nightplanner.jobs.duration`.

Чому не оренда з терміном дії, як планувалося: вона потребує таймера продовження, після збою змушує чекати її завершення, а довга пауза процесу може дати двох виконавців. Ціна обраного рішення — одне з'єднання з БД на задачу впродовж її виконання. Розділи з однаковим хешем ключа лише чекають один на одного.

### 3.7. Читання

Звіти (M9), пошук вільного часу (M8) і списки читають проєкції в обхід доменної моделі. Окремої read-бази немає.

### 3.8. Помилки

Кожна помилка залишає API як ProblemDetails (RFC 9457) з `traceId`. Конвеєр налаштовує `Infrastructure/Errors/ErrorHandling`: `UseExceptionHandler` обробляє винятки, `UseStatusCodePages` — порожні відповіді з кодом помилки (немає маршруту, 401, 403).

Домен кидає `DomainException` з кодом з `ErrorCodes` і видом порушення `DomainErrorKind`. HTTP домен не знає: вид перетворює на статус `DomainExceptionHandler`.

| `DomainErrorKind` | Статус | Приклади |
|---|---|---|
| `Validation` (за замовчуванням) | 422 | `ob_duration_invalid`, `instrument_capability_invalid` |
| `Conflict` | 409 | `quota_exceeded`, `ob_invalid_transition`, `plan_closed` |
| `NotFound` | 404 | `plan_assignment_not_found` |

`type` будується з коду (`quota_exceeded` → `https://errors.nightplanner.example/quota-exceeded`), `code` додається розширенням, `detail` — повідомлення винятку. Інші винятки дають 500 без `detail` і `code`, щоб назовні не потрапили внутрішні подробиці. Помилки, які визначає зріз, а не домен (`site_not_found`), зріз повертає сам через `TypedResults.Problem`.

401 і 403 отримують коди `unauthenticated` і `forbidden` у `ErrorHandling`, бо їх повертає конвеєр, а не домен чи зріз.

Помилки форми запиту (FluentValidation) і помилки кількох блоків пакета повертаються разом: 422 з `code = validation_failed` і масивом `errors` (`path`, `code`, `message`). Для кожного блока пакета — перша доменна помилка. Цикл залежностей має окрему відповідь з `code = dependency_cycle` і масивом `cycle` (додаток Б специфікації).

### 3.9. Автентифікація й авторизація

`Infrastructure/Security` видає й перевіряє JWT (HMAC-SHA256). Політика за замовчуванням вимагає автентифікованого користувача, тому новий endpoint закритий, доки явно не позначений `AllowAnonymous`; анонімні лише вхід, health checks і документація. Роль — claim `role`, обмеження за роллю ставить сам зріз через `RequireRole`.

Авторизація за ресурсом: PI змінює лише блоки своїх програм. Зріз завантажує програму й перевіряє `ProgramOwnerRequirement` через `IAuthorizationService`; чужа програма — 403.

Тестовий вхід (`Features/Auth`) не перевіряє пароль, тому за замовчуванням вимкнений (`Auth:DemoUsersEnabled`). Ключ підпису в репозиторії не зберігається: без `Auth:SigningKey` він випадковий на кожен запуск. Кільком екземплярам API (B5) потрібен спільний заданий ключ. Строк дії токена рахується за `TimeProvider`, як і решта часу.

### 3.10. Логи й correlation ID

Correlation ID — W3C `traceId` поточної `Activity`: якщо клієнт надіслав `traceparent`, використовується його значення. `RequestLoggingMiddleware` стоїть першим у конвеєрі: додає заголовок `X-Correlation-ID` і пише один запис на запит (метод, шлях, статус, тривалість, користувач), також для помилок. Параметри запиту, тіла й токени не логуються; health checks — на рівні Debug. `TraceId` потрапляє в кожен запис через scope, тож код зрізів про нього не знає.

Метрика `nightplanner.planning.duration` (`Infrastructure/Observability/PlanningMetrics`, секунди, тег `strategy`) вимірює лише алгоритмічну частину побудови плану. Експортера ще немає: значення видно через `dotnet-counters`.

### 3.11. Генератор тестових даних

`NightPlanner.DataGen` — бібліотека без БД: `DataGenerator.Generate` повертає набір доменних об'єктів, тож ним користуються і команда `seed`, і тести. Команда — режим виконуваного файла API (`seed …`), окремий образ не потрібен; записує набір `Api/Seeding/DataSetWriter` однією транзакцією, вікна видимості (понад пів мільйона рядків у `medium`) — через binary COPY.

Ідентифікатори призначає генератор, щоб однакові параметри давали однакові дані й щоб агрегати могли посилатися один на одного до збереження. Тому `Id` у домені — `internal init`, видимий лише DataGen; після запису послідовності БД зсуваються за максимальні значення.

Детермінізм: власний PRNG (SplitMix64) з окремим потоком на кожну частину даних, видимість у цілих хвилинах, дата «сьогодні» — параметр. Тест порівнює SHA-256 набору з відомим значенням на Windows і Linux.

### 3.12. Перевірка імпорту

`POST /api/schedule-imports/validate` (M4) нічого не зберігає, тож транзакція не потрібна. Тіло читається потоком (`DeserializeAsyncEnumerable`), читання зупиняється на першому зайвому записі. Ліміт тіла для цього endpoint — 64 МБ замість стандартних 30: 200 000 записів займають 22 МБ, а з відступами 29 МБ, тобто впритул до стандартного ліміту. Такий самий ліміт має nginx.

З БД завантажуються лише ідентифікатори: усі телескопи й інструменти та ті OB, що трапляються в запиті. Записи перевіряються без винятків: 200 000 `DomainException` коштували б дорожче за сам пошук. Умови для інтервалу спільні з доменною моделлю (`TimeInterval.FindError`).

## 4. Бібліотеки

### Backend

| Задача | Вибір | Обґрунтування |
|---|---|---|
| Платформа | .NET 10 | LTS, рекомендована специфікацією |
| HTTP | Minimal APIs | Кожен зріз реєструє свій endpoint; контролери не потрібні |
| OpenAPI | Microsoft.AspNetCore.OpenApi + Scalar.AspNetCore + Swashbuckle.AspNetCore.SwaggerUI | Генерація документа вбудована в платформу; Scalar і Swagger UI — два інтерфейси до того самого документа. Від Swashbuckle беремо лише UI, щоб не мати двох генераторів |
| ORM | EF Core 10 + Npgsql.EntityFrameworkCore.PostgreSQL | PostgreSQL дає блокування рядків, часткові індекси, check-обмеження, `SKIP LOCKED` |
| Масовий запис | Npgsql binary COPY | Найшвидший спосіб записати 1 000 000 записів (M14) без сторонніх bulk-бібліотек |
| JSON | System.Text.Json | `DeserializeAsyncEnumerable` і читання NDJSON по рядку тримають пам'ять сталою |
| Валідація запитів | FluentValidation | Пакетне подання з клієнтськими ключами й умовними правилами; доменні інваріанти — в домені |
| Помилки | ProblemDetails + `IExceptionHandler` | RFC 9457 з коробки, додається поле `code` |
| Автентифікація | Microsoft.AspNetCore.Authentication.JwtBearer | Тестовий endpoint видає JWT для демо-ролей; авторизація за ресурсом через `IAuthorizationHandler` |
| Логування, метрики | `ILogger` з `[LoggerMessage]`, JSON-консоль, OpenTelemetry, `System.Diagnostics.Metrics` | Без додаткових залежностей; correlation ID — W3C `traceId` |
| Health checks | Вбудовані + Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore | live і ready |
| Час | `TimeProvider` | Відтворюваність сценаріїв у тестах |
| Алгоритми | Лише BCL | Власні алгоритми та їхня складність — предмет оцінки |

### Тести

| Задача | Вибір | Обґрунтування |
|---|---|---|
| Фреймворк і assertions | TUnit | Source generation замість рефлексії, паралельність за замовчуванням, вбудовані асинхронні assertions, `CancellationToken` як параметр тесту |
| Property-based | CsCheck | Не залежить від фреймворку, якісний shrinking |
| Integration | Testcontainers.PostgreSql + Microsoft.AspNetCore.Mvc.Testing | Справжня СУБД, HTTP-рівень |
| Час | Microsoft.Extensions.TimeProvider.Testing | `FakeTimeProvider`, тести без затримок |
| Архітектурні тести | NetArchTest.Rules | Перевірка напряму залежностей |
| Бенчмарки | BenchmarkDotNet | Заміри з описаною методикою для ALGORITHMS.md |

TUnit працює на Microsoft.Testing.Platform: `global.json` вмикає цей runner для `dotnet test`, покриття — через Microsoft.Testing.Extensions.CodeCoverage. Через паралельне виконання integration-тести створюють власні дані, а тести, що потребують ізольованої БД, позначаються `[NotInParallel]` або отримують окрему БД. Сумісність Stryker.NET (B4) з TUnit перевіряється перед початком B4.

### Frontend та інфраструктура

- Blazor WebAssembly: та сама мова, що й backend; діаграма Ганта й граф залежностей — на SVG без сторонніх компонентів.
- `docker compose`: PostgreSQL 17, API, frontend (nginx зі статикою).
- GitHub Actions: збірка, перевірка стилю й аналізаторів, unit- та integration-тести.
- `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig` за додатком CODESTYLE.

## 5. Розглянуті альтернативи

| Альтернатива | Чому відкинута |
|---|---|
| Класичний N-Layer (Controllers → Services → Repositories) | Логіка концентрується в сервісах, сутності анемічні, інваріанти можна обійти; бізнес-логіка залежить від доступу до даних |
| Повна Clean Architecture (4–5 шарів, MediatR, репозиторій на агрегат) | Прохідні шари, які специфікація прямо штрафує; репозиторії заважають знімкам, проєкціям і масовому запису |
| Чиста Vertical Slice без доменного ядра | Правила I1–I14 потрібні в шести сценаріях — ризик дублювання |
| Модульний моноліт з окремими модулями | Модулі ділили б одне ядро (стани OB, квоти, план, правила); атомарна публікація однаково зачіпає їх усіх |
| Мікросервіси | Немає потреби в незалежному масштабуванні; атомарні багатоагрегатні операції перетворилися б на саги |
| Event Sourcing | M10 потребує лише незмінних версій і diff; звіти M9 простіші на SQL; проєкції й версіонування подій — зайва складність |
| MediatR, AutoMapper | Комерційна ліцензія; зайвий посередницький шар; ручні проєкції дають ефективніший SQL |
| Репозиторії поверх EF Core | `DbContext` уже є unit of work; знімки, звіти й масовий запис обходили б абстракцію |
| Hangfire, Quartz.NET | Незручна строга послідовність у межах майданчика; прогрес і скасування однаково дописуються вручну |
| xUnit + AwesomeAssertions | TUnit дає ті самі можливості, швидший запуск і власні assertions однією залежністю |
| Google OR-Tools | Власні алгоритми й обґрунтування їхньої складності — частина оцінки |
| EF Core InMemory, SQLite у тестах | Заборонено специфікацією; не перевіряють транзакції, блокування й обмеження PostgreSQL |