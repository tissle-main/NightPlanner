# 1. Предметна область

Тут описано поняття, з яких складається система. Усі вони — класи проєкту [`src/NightPlanner.Domain/`](../src/NightPlanner.Domain/). Решта розділів спирається на ці назви.

## Де спостерігають

- **Майданчик** ([`Site`](../src/NightPlanner.Domain/Sites/Site.cs)) має назву й часовий пояс.
- **Телескоп** ([`Telescope`](../src/NightPlanner.Domain/Sites/Telescope.cs)) належить майданчику. Він має від 1 до 3 портів для інструментів, час перемикання інструмента, швидкість наведення й час стабілізації.
- **Інструмент** ([`Instrument`](../src/NightPlanner.Domain/Sites/Instrument.cs)) має набір можливостей, наприклад `imaging` або `filter:R`. Він сумісний лише з певними телескопами свого майданчика. Формат можливостей перевіряє [`Capabilities`](../src/NightPlanner.Domain/Common/Capabilities.cs).

## Коли спостерігають

**Ніч** ([`Night`](../src/NightPlanner.Domain/Nights/Night.cs)) належить одному майданчику і має початок та кінець в UTC. Дата ночі — це місцева дата її початку, її обчислює [`Night.DateOf`](../src/NightPlanner.Domain/Nights/Night.cs). Тому ніч, що почалася ввечері 14 березня, лишається «ніччю 14 березня» й після півночі.

Ніч зберігає **конфігурацію**: який інструмент на якому телескопі стоїть. [`Night.Install`](../src/NightPlanner.Domain/Nights/Night.cs) не дозволить поставити інструмент на несумісний телескоп, на два телескопи одразу або понад кількість портів.

Усі проміжки часу напіввідкриті, `[початок, кінець)`. Тому спостереження 22:00–23:00 і 23:00–00:00 не перетинаються. Це правило записане в [`TimeInterval.Overlaps`](../src/NightPlanner.Domain/Common/TimeInterval.cs).

## Які умови

Прогноз і дані про Місяць зберігаються погодинно:

- [`WeatherForecastHour`](../src/NightPlanner.Domain/Weather/WeatherForecastHour.cs) — хмарність, якість зображення (seeing), вологість, вітер. Якщо вологість понад 85 % або вітер понад 15 м/с, майданчик закрито: [`WeatherForecastHour.IsSiteClosed`](../src/NightPlanner.Domain/Weather/WeatherForecastHour.cs).
- [`MoonHour`](../src/NightPlanner.Domain/Moon/MoonHour.cs) — чи Місяць над горизонтом, його освітленість і координати.
- [`VisibilityWindow`](../src/NightPlanner.Domain/Targets/VisibilityWindow.cs) — коли ціль видно певної ночі.
- [`MaintenanceWindow`](../src/NightPlanner.Domain/Sites/MaintenanceWindow.cs) — коли телескоп недоступний через обслуговування.

Година без прогнозу вважається непридатною: система не припускає, що погода буде гарною.

## Що спостерігають

**Ціль** ([`Target`](../src/NightPlanner.Domain/Targets/Target.cs)) — точка неба з координатами. Кут між двома цілями рахує [`SkyDirection.DegreesTo`](../src/NightPlanner.Domain/Targets/SkyDirection.cs), а час наведення телескопа — [`SlewTime.Minutes`](../src/NightPlanner.Domain/Targets/SlewTime.cs).

**Наукова програма** ([`ScienceProgram`](../src/NightPlanner.Domain/Programs/ScienceProgram.cs)) має категорію A, B або C, керівника і квоту хвилин. Квота складається з трьох чисел:

| Поле | Значення |
|---|---|
| `AllocatedMinutes` | виділено програмі |
| `ReservedMinutes` | зарезервовано під заплановані блоки |
| `UsedMinutes` | витрачено на виконані спостереження |

Завжди виконується `Used + Reserved ≤ Allocated`. Змінити квоту можна лише трьома методами:

- [`ScienceProgram.Reserve`](../src/NightPlanner.Domain/Programs/ScienceProgram.cs) — блок заплановано;
- [`ScienceProgram.Release`](../src/NightPlanner.Domain/Programs/ScienceProgram.cs) — блок знято з плану;
- [`ScienceProgram.Consume`](../src/NightPlanner.Domain/Programs/ScienceProgram.cs) — спостереження виконано, резерв стає витратою.

**Блок спостереження** ([`ObservationBlock`](../src/NightPlanner.Domain/ObservationBlocks/ObservationBlock.cs), OB) — головне поняття системи: одне спостереження однієї цілі тривалістю від 5 до 480 хвилин з вимогами до інструмента, погоди й, за потреби, часу старту та Місяця.

## Життєвий цикл блока

```mermaid
stateDiagram-v2
    [*] --> Pending: подано
    Pending --> Scheduled: Schedule
    Scheduled --> Pending: ReturnToPending
    Scheduled --> InProgress: Start
    InProgress --> Completed: Complete
    InProgress --> Pending: Fail
    InProgress --> Abandoned: Fail, третій збій
    Pending --> Withdrawn: Withdraw
    Scheduled --> Withdrawn: Withdraw
    Pending --> Cancelled: Cancel
    Scheduled --> Cancelled: Cancel
    Pending --> Missed: Miss
    Scheduled --> Missed: Miss
```

| Стан | Що означає |
|---|---|
| `Pending` | чекає на місце в плані |
| `Scheduled` | стоїть в опублікованому плані, хвилини зарезервовано |
| `InProgress` | спостереження триває |
| `Completed` | виконано, хвилини використано |
| `Withdrawn` | відкликав керівник програми |
| `Cancelled` | скасовано разом з іншим блоком або серією |
| `Abandoned` | три невдалі спроби |
| `Missed` | минули всі ночі екземпляра серії |

Стан не можна змінити напряму, лише методом. Методи, які зачіпають квоту, отримують програму параметром: [`ObservationBlock.Schedule`](../src/NightPlanner.Domain/ObservationBlocks/ObservationBlock.cs), [`ObservationBlock.Complete`](../src/NightPlanner.Domain/ObservationBlocks/ObservationBlock.cs), [`ObservationBlock.Fail`](../src/NightPlanner.Domain/ObservationBlocks/ObservationBlock.cs). Тому блок не може стати запланованим без резерву, а стан блока і квота не розходяться.

Коли блок повертається в `Pending`, він запам'ятовує причину ([`ReturnReason`](../src/NightPlanner.Domain/ObservationBlocks/ReturnReason.cs)): витіснено, погода, обслуговування, збій тощо.

## План

**План ночі** ([`NightPlan`](../src/NightPlanner.Domain/Plans/NightPlan.cs)) містить призначення ([`Assignment`](../src/NightPlanner.Domain/Plans/Assignment.cs)): блок, телескоп, інструмент, початок і кінець. План проходить стани `Draft → Published → Closed`, а кожна зміна опублікованого плану дає версію ([`PlanVersion`](../src/NightPlanner.Domain/Plans/PlanVersion.cs)). Докладніше — у розділі [4](04-night-plans.md).

## Як домен відмовляє

Якщо правило порушено, домен кидає [`DomainException`](../src/NightPlanner.Domain/Common/DomainException.cs) з кодом з [`ErrorCodes`](../src/NightPlanner.Domain/Common/ErrorCodes.cs), наприклад `quota_exceeded`. Домен не знає про HTTP: він указує лише вид помилки ([`DomainErrorKind`](../src/NightPlanner.Domain/Common/DomainErrorKind.cs)), а статус відповіді обирає API (розділ [11](11-platform.md)).

Перевірки, спільні для багатьох класів, зібрано в [`Guard`](../src/NightPlanner.Domain/Common/Guard.cs), а спільні межі — в [`Limits`](../src/NightPlanner.Domain/Common/Limits.cs).

---

Далі: [2. Блоки спостережень](02-observation-blocks.md)