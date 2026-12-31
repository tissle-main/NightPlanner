# 6. Фонові задачі

Оновлення погоди, прогноз та імпорт архіву можуть тривати довго. API лише приймає їх і відповідає 202, а робота виконується у фоні. Механізм спільний, код — у [`src/NightPlanner.Api/Jobs/`](../src/NightPlanner.Api/Jobs/).

## Шлях задачі

```mermaid
stateDiagram-v2
    [*] --> Queued: прийнято, відповідь 202
    Queued --> Running: воркер узяв
    Running --> Completed: успіх
    Running --> Queued: тимчасовий збій, ще є спроби
    Running --> Failed: помилка
    Queued --> Cancelled: скасовано
    Running --> Cancelled: скасовано
```

1. **Приймання.** [`JobQueue.EnqueueAsync`](../src/NightPlanner.Api/Jobs/JobQueue.cs) зберігає задачу ([`BackgroundJob`](../src/NightPlanner.Api/Jobs/BackgroundJob.cs)) у таблиці й будить воркер. Клієнт отримує відповідь лише після збереження, тож прийнята задача не загубиться.
2. **Вибір.** [`JobWorker`](../src/NightPlanner.Api/Jobs/JobWorker.cs) тримає кілька паралельних циклів (стандартно 4). Кожен викликає [`JobRunner.RunNextAsync`](../src/NightPlanner.Api/Jobs/JobRunner.cs), який знаходить найстаршу доступну задачу.
3. **Виконання.** За типом задачі береться обробник [`IJobHandler`](../src/NightPlanner.Api/Jobs/IJobHandler.cs).
4. **Завершення.** Для погоди й імпорту результат і стан `Completed` зберігаються в тій самій транзакції, що й зміни. Наполовину виконаної задачі не буває. Прогноз змінює лише власну задачу.

| Тип | Обробник | Розділ черги |
|---|---|---|
| `weather-update` | [`WeatherUpdateHandler`](../src/NightPlanner.Api/Features/WeatherUpdates/Process/WeatherUpdateHandler.cs) | окремий для кожного майданчика |
| `forecast` | [`ForecastHandler`](../src/NightPlanner.Api/Features/Forecasts/Run/ForecastHandler.cs) | один на всі прогнози |
| `schedule-import` | [`ScheduleImportHandler`](../src/NightPlanner.Api/Features/ScheduleImports/Run/ScheduleImportHandler.cs) | один на всі імпорти |

## Порядок

Черга поділена на розділи (`PartitionKey`). У межах розділу задачі йдуть строго по черзі, різні розділи — паралельно. Так два прогнози погоди для одного майданчика застосуються в порядку надходження, а різні майданчики не чекатимуть один на одного в черзі.

Розділ захищає advisory lock PostgreSQL ([`JobLock`](../src/NightPlanner.Api/Jobs/JobLock.cs)). Він належить з'єднанню, на якому задача робить усю роботу.

## Збої й перезапуск

- **Процес зупинився.** База відкочує транзакцію й відпускає блокування. Після перезапуску задачу бере воркер і виконує спочатку. Виняток — імпорт: він стає `Failed` з кодом `job_interrupted`, і файл треба надіслати знову. Це визначає [`JobTypes.IsRestartedAfterInterruption`](../src/NightPlanner.Api/Jobs/JobTypes.cs).
- **Порушено доменне правило.** Задача одразу `Failed`: ті самі дані дадуть ту саму помилку.
- **Інша помилка.** До 5 спроб із паузами 5, 10, 20 і 40 секунд. Спроби рахуються від запуску, тому й задача, яка щоразу зупиняє процес, не повторюється безкінечно.
- **Задачу перехопив інший воркер.** Стара спроба вже не може зберегти результат: її номер застарів.

## Прогрес і скасування

Обробник викликає [`JobProgress.ReportAsync`](../src/NightPlanner.Api/Jobs/JobProgress.cs) після кожного кроку. Метод записує прогрес і заразом перевіряє, чи не просили зупинитися.

`GET /api/jobs/{id}` повертає стан, прогрес, результат або помилку. `DELETE /api/jobs/{id}` скасовує задачу: ту, що чекає, — одразу, ту, що виконується, — після поточного кроку ([`JobsFeature`](../src/NightPlanner.Api/Features/Jobs/JobsFeature.cs)). Оновлення погоди скасувати не можна: прийнятий прогноз не має загубитися ([`JobTypes.IsCancellable`](../src/NightPlanner.Api/Jobs/JobTypes.cs)).

## Налаштування

Параметри — у [`JobOptions`](../src/NightPlanner.Api/Jobs/JobOptions.cs), секція `Jobs`: `Enabled`, `Workers`, `PollInterval`, `RetryDelay`.

**Як додати тип задачі:** додати назву в [`JobTypes`](../src/NightPlanner.Api/Jobs/JobTypes.cs), реалізувати `IJobHandler` і зареєструвати його за цією назвою, як у [`WeatherUpdatesFeature`](../src/NightPlanner.Api/Features/WeatherUpdates/WeatherUpdatesFeature.cs).

Окремо від черги працює [`SeriesExpiryWorker`](../src/NightPlanner.Api/Features/Series/Expire/SeriesExpiryWorker.cs): він періодично шукає пропущені екземпляри серій (розділ [8](08-series-and-forecast.md)).

---

Назад: [5. Конфігурація ночі й усі майданчики](05-consortium.md) · Далі: [7. Зміни умов](07-replanning.md)