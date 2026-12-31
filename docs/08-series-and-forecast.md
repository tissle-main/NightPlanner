# 8. Серії та прогноз

Досі йшлося про окремі ночі. Серії та прогноз дивляться далі: на тижні вперед.

## Серії

Деякі об'єкти треба спостерігати регулярно, наприклад кожні три ночі. Серія ([`CadenceSeries`](../src/NightPlanner.Domain/Series/CadenceSeries.cs)) описується чотирма числами:

| Параметр | Значення |
|---|---|
| `instances` | скільки разів спостерігати (K), від 2 до 20 |
| `periodNights` | через скільки ночей (P), від 1 до 30 |
| `toleranceNights` | допустиме відхилення (T), `2T < P` |
| `anchorNight` | бажана ніч першого спостереження |

Приклад: якір 20 січня, період 3, допуск 1. Перше спостереження можливе 19–21 січня, друге — 22–24, третє — 25–27. Проміжки рахує [`CadenceSeries.NightsOf`](../src/NightPlanner.Domain/Series/CadenceSeries.cs). Через умову `2T < P` вони не перетинаються.

### Подання

`POST /api/programs/{programId}/series` створює серію й одразу всі її екземпляри ([`SubmitSeriesHandler`](../src/NightPlanner.Api/Features/Series/Submit/SubmitSeriesHandler.cs)). Екземпляр — звичайний блок, який знає свої ночі. Його планують, виконують і відкликають так само, як інші. Ночі перевіряє правило [`NightRangeRule`](../src/NightPlanner.Planning/Rules/NightRangeRule.cs).

### Пропущені екземпляри

Кожні 5 хвилин (`Series:ExpiryInterval`) [`SeriesExpiryWorker`](../src/NightPlanner.Api/Features/Series/Expire/SeriesExpiryWorker.cs) шукає екземпляри, ночі яких минули. Для кожної серії [`SeriesExpiryHandler.HandleAsync`](../src/NightPlanner.Api/Features/Series/Expire/SeriesExpiryHandler.cs) в одній транзакції викликає [`CadenceSeries.Expire`](../src/NightPlanner.Domain/Series/CadenceSeries.cs):

1. Нерозпочаті екземпляри, ночі яких минули, стають `Missed`.
2. Якщо пропущено більше ніж ⌊K/3⌋, серія стає `Failed`, а решта нерозпочатих екземплярів — `Cancelled`.
3. Блоки знімаються з планів, резерв повертається.
4. Керівник програми отримує сповіщення ([`Notification`](../src/NightPlanner.Api/Persistence/Notification.cs)). Його видно в `GET /api/notifications`.

Ніч вважається минулою, лише коли закінчилася на всіх майданчиках ([`NightCalendar.FindFirstOpenAsync`](../src/NightPlanner.Api/Persistence/NightCalendar.cs)), бо серія не прив'язана до майданчика.

## Прогноз на горизонт

`POST /api/forecasts` відповідає на питання: «що встигнемо за наступні 30 ночей?» Він нічого не публікує й не змінює квот. Обчислення йде у фоні: [`ForecastHandler`](../src/NightPlanner.Api/Features/Forecasts/Run/ForecastHandler.cs).

### Як моделюються ночі

[`ForecastLoader`](../src/NightPlanner.Api/Features/Forecasts/Run/ForecastLoader.cs) один раз читає всі дані горизонту. Далі [`HorizonForecaster.Run`](../src/NightPlanner.Planning/Forecasting/HorizonForecaster.cs) проходить ночі за датою, ніби кожна попередня вже виконана:

- запланований блок більше не розглядається і вважається завершеним наприкінці свого призначення, тож залежні від нього можуть іти далі;
- його хвилини віднято від залишку квоти програми;
- пропущені екземпляри серій рахує [`SimulatedSeries`](../src/NightPlanner.Planning/Forecasting/SimulatedSeries.cs), і серія, що перевищила поріг, зупиняється.

Ніч без плану заповнює обрана стратегія. В опублікованому плані лише заповнюється вільний час. Правила ті самі, що й у розділі [3](03-planning-engine.md).

### Справедливість

Стратегія дбає про бали, а не про рівномірність, тому деякі програми можуть відставати. З `fairness=true` програма, що відстає від своєї частки, отримує додаткові бали:

- цільова частка — її квота відносно квот усіх програм з блоками, що чекають;
- фактична частка — її хвилини серед усіх запланованих у горизонті, разом з опублікованими планами;
- бонус — 100 × відставання, але не більше 30 балів ([`FairnessShares`](../src/NightPlanner.Planning/Forecasting/FairnessShares.cs)).

Бонус змінює лише порядок вибору. Він малий порівняно з різницею між категоріями, тому здебільшого вирішує між блоками з близьким балом. `PlanValue` рахується без нього, тому прогнози з бонусом і без нього можна порівнювати.

### Результат

[`HorizonForecaster.Summarize`](../src/NightPlanner.Planning/Forecasting/HorizonForecaster.cs) повертає:

- плани кожної ночі;
- для кожної програми — заплановані хвилини, відсоток виконання, частки;
- `atRisk` — критичні за часом блоки, строк яких мине в межах горизонту, а місця для них не знайшлося.

---

Назад: [7. Зміни умов](07-replanning.md) · Далі: [9. Вільний час і звіти](09-availability-and-reports.md)