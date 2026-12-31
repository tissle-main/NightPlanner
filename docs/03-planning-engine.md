# 3. Рушій планування

Рушій відповідає на питання: «які блоки, де й коли виконати цієї ночі?» Його код — проєкт [`src/NightPlanner.Planning/`](../src/NightPlanner.Planning/). Він не звертається ні до бази, ні до годинника: отримує всі дані параметром і повертає результат. Однакові дані завжди дають однаковий план.

## Шлях від даних до чернетки

```mermaid
flowchart LR
    DB[(База)] --> Snapshot[Знімок ночі]
    Snapshot --> Rules[Правила: коли блок може початися]
    Rules --> Strategy[Стратегія: які блоки взяти]
    Strategy --> Order[Оптимізація порядку, за бажанням]
    Order --> Draft[Чернетка й причини непризначення]
```

Цей шлях цілком видно в [`NightPlanBuilder.Build`](../src/NightPlanner.Planning/NightPlanBuilder.cs).

## Крок 1. Знімок

[`PlanningSnapshot`](../src/NightPlanner.Planning/Snapshots/PlanningSnapshot.cs) містить усе потрібне про ніч: телескопи з установленими інструментами, цілі, погоду, Місяць, обслуговування, видимість, програми, блоки й поточний момент. Його один раз збирає з бази [`PlanningSnapshotLoader.LoadCandidatesAsync`](../src/NightPlanner.Api/Persistence/PlanningSnapshotLoader.cs).

Усередині рушія час рахується у хвилинах від початку ночі, переводить його [`NightConditions`](../src/NightPlanner.Planning/Rules/NightConditions.cs). Стан плану, який заповнюється, — це [`PlanState`](../src/NightPlanner.Planning/Rules/PlanState.cs): призначення за блоком, телескопом та інструментом і хвилини кожної програми.

## Крок 2. Правила

Перевіряти кожну хвилину ночі для кожного блока довго. Тому рушій запитує інакше: «у які моменти цей блок узагалі може початися?» Відповідь — множина проміжків [`StartWindows`](../src/NightPlanner.Planning/Rules/StartWindows.cs), і кожне правило її звужує.

Приклад: блок триває 60 хвилин, ціль видно 22:00–02:00. Після правила видимості початок можливий від 22:00 до 01:00. Якщо погода придатна лише з 23:00, лишається 23:00–01:00. Якщо телескоп зайнятий 23:00–00:00, лишається 00:00–01:00.

Правило реалізує [`IPlanningRule`](../src/NightPlanner.Planning/Rules/IPlanningRule.cs) і має дві операції:

- `Restrict` звужує множину початків. Нею користується пошук місця.
- `Check` перевіряє готове призначення. Нею користуються публікація, ручні зміни, відкат.

Умова записана один раз. Для правил про окремий блок `Check` питає, чи переживе початок той самий `Restrict` ([`StartRule`](../src/NightPlanner.Planning/Rules/StartRule.cs)). Правила про відстань між двома призначеннями мають спільну основу [`SeparationRule`](../src/NightPlanner.Planning/Rules/SeparationRule.cs).

Усі правила зареєстровано в [`RuleSet`](../src/NightPlanner.Planning/Rules/RuleSet.cs), саме в такому порядку:

| Код | Правило | Що вимагає | Причина, якщо місця не лишилося |
|---|---|---|---|
| I5 | [`InstalledInstrumentRule`](../src/NightPlanner.Planning/Rules/InstalledInstrumentRule.cs) | потрібний інструмент установлено | блок не розглядається |
| I10 | [`SingleAssignmentRule`](../src/NightPlanner.Planning/Rules/SingleAssignmentRule.cs) | блок не заплановано двічі | — |
| `NOT_IN_PAST` | [`NotInPastRule`](../src/NightPlanner.Planning/Rules/NotInPastRule.cs) | початок не в минулому | `NOT_VISIBLE` |
| I1 | [`NightBoundsRule`](../src/NightPlanner.Planning/Rules/NightBoundsRule.cs) | у межах ночі | `NOT_VISIBLE` |
| I2 | [`VisibilityRule`](../src/NightPlanner.Planning/Rules/VisibilityRule.cs) | ціль видно весь час | `NOT_VISIBLE` |
| I3 | [`StartConstraintRule`](../src/NightPlanner.Planning/Rules/StartConstraintRule.cs) | у вікні старту блока | `TIME_CONSTRAINT` |
| I3 | [`NightRangeRule`](../src/NightPlanner.Planning/Rules/NightRangeRule.cs) | у ночах екземпляра серії | `TIME_CONSTRAINT` |
| I4 | [`WeatherRule`](../src/NightPlanner.Planning/Rules/WeatherRule.cs) | погода не гірша за обмеження блока, майданчик відкрито | `WEATHER` |
| I14 | [`MoonRule`](../src/NightPlanner.Planning/Rules/MoonRule.cs) | Місяць не заважає | `MOON` |
| I13 | [`MaintenanceWindowRule`](../src/NightPlanner.Planning/Rules/MaintenanceWindowRule.cs) | телескоп не на обслуговуванні | `MAINTENANCE` |
| I8 | [`DependencyRule`](../src/NightPlanner.Planning/Rules/DependencyRule.cs) | попередник завершується раніше, з потрібною паузою | `DEPENDENCY_UNMET` |
| I9 | [`QuotaRule`](../src/NightPlanner.Planning/Rules/QuotaRule.cs) | вистачає квоти програми | `QUOTA_EXCEEDED` |
| I6 | [`TelescopeOverlapRule`](../src/NightPlanner.Planning/Rules/TelescopeOverlapRule.cs) | телескоп вільний | `NO_FREE_TIME` |
| I7 | [`ChangeOverRule`](../src/NightPlanner.Planning/Rules/ChangeOverRule.cs) | є час змінити інструмент | `NO_FREE_TIME` |
| I12 | [`SlewRule`](../src/NightPlanner.Planning/Rules/SlewRule.cs) | є час навести телескоп | `NO_FREE_TIME` |
| I11 | [`InstrumentOverlapRule`](../src/NightPlanner.Planning/Rules/InstrumentOverlapRule.cs) | інструмент не зайнятий на іншому телескопі | `NO_FREE_TIME` |

Правила I7–I10, I12 і правило ночей серії не застосовуються до термінових запитів. Кожне правило саме повідомляє про це властивістю `AppliesToTargetOfOpportunity`.

**Як додати правило:** створити клас і додати рядок у `RuleSet.Standard`. Стратегії, публікація, перепланування й пошук вільного часу врахують його без змін. Так було додано I13 та I14.

## Крок 3. Оцінка блоків

Стратегії потрібно знати, що важливіше. [`ObservationScore.Of`](../src/NightPlanner.Planning/Scoring/ObservationScore.cs) рахує бал:

- категорія програми: A — 100, B — 60, C — 30;
- плюс 2 за кожну ніч очікування, але не більше 30;
- плюс 50, якщо блок критичний за часом.

Цінність плану (`PlanValue`) — сума «бал × тривалість у годинах» усіх призначених блоків.

## Крок 4. Стратегія

Стратегії реалізують [`IPlanningStrategy`](../src/NightPlanner.Planning/Strategies/IPlanningStrategy.cs) і перелічені в [`PlanningStrategies`](../src/NightPlanner.Planning/Strategies/PlanningStrategies.cs).

**`baseline`** ([`BaselineStrategy`](../src/NightPlanner.Planning/Strategies/BaselineStrategy.cs), стандартна) — жадібний прохід [`GreedyFill`](../src/NightPlanner.Planning/Strategies/GreedyFill.cs):

1. Блоки стають у чергу за спаданням балу.
2. Кожен отримує найраніше допустиме місце ([`PlacementSearch.FindEarliest`](../src/NightPlanner.Planning/Strategies/PlacementSearch.cs)).
3. Коли блок призначено, залежні від нього повертаються в чергу: тепер для них може знайтися місце.

**`local-search`** ([`LocalSearchStrategy`](../src/NightPlanner.Planning/Strategies/LocalSearchStrategy.cs)) починає з того самого плану й покращує його замінами. Якщо непризначений блок цінніший за всі блоки разом, які треба прибрати заради нього, заміна відбувається. Після проходу вільний час знову заповнюється. Пошук завершується, коли покращень немає, або після 20 проходів.

Друга стратегія дає більшу `PlanValue`, але менше блоків: довгі витісняють короткі. Порівняння — в [ALGORITHMS.md](../ALGORITHMS.md), M3.

**Як додати стратегію:** створити клас і додати його в `PlanningStrategies.All`.

## Крок 5. Оптимізація порядку

Необов'язковий крок (`optimizeOrder=true`). Телескоп втрачає час на наведення й зміну інструментів. [`OrderOptimizer`](../src/NightPlanner.Planning/Ordering/OrderOptimizer.cs) переставляє призначення кожного телескопа, щоб цих втрат було менше, а звільнений час заповнює новими блоками. Жоден блок не зникає й не переходить на інший телескоп, тому цінність плану не зменшується.

Ходи й перевірка порядку — у [`TelescopeOrder`](../src/NightPlanner.Planning/Ordering/TelescopeOrder.cs) та [`OrderMoves`](../src/NightPlanner.Planning/Ordering/OrderMoves.cs), втрати рахує [`PlanOverhead`](../src/NightPlanner.Planning/Ordering/PlanOverhead.cs).

## Крок 6. Причини непризначення

Для кожного блока, що не потрапив у план, [`BlockingRule.Find`](../src/NightPlanner.Planning/BlockingRule.cs) застосовує правила по черзі до всіх телескопів та інструментів. Перше правило, після якого не лишилося жодного можливого початку, і є причиною. Тому порядок правил у таблиці вище має значення.

Блок, для якого цієї ночі не встановлено жодного придатного інструмента, у списку непризначених відсутній.

## Перевірка готового плану

Ті самі правила перевіряють план, коли його публікують або змінюють. [`NightPlanChecker`](../src/NightPlanner.Planning/NightPlanChecker.cs) має чотири варіанти:

| Метод | Коли | Особливість |
|---|---|---|
| [`NightPlanChecker.Check`](../src/NightPlanner.Planning/NightPlanChecker.cs) | публікація | усі правила для всього плану |
| [`NightPlanChecker.CheckChange`](../src/NightPlanner.Planning/NightPlanChecker.cs) | ручна зміна | давні порушення незмінених призначень не заважають |
| [`NightPlanChecker.CheckRollback`](../src/NightPlanner.Planning/NightPlanChecker.cs) | відкат | вибачаються лише призначення, що вже почалися |
| [`NightPlanChecker.CheckConfiguration`](../src/NightPlanner.Planning/NightPlanChecker.cs) | зміна інструментів | лише правило I5 |

Блоки опублікованого плану вже враховано у квоті. Щоб не порахувати їх двічі, [`UnplannedSnapshot.WithoutPlan`](../src/NightPlanner.Planning/Snapshots/UnplannedSnapshot.cs) перед перевіркою повертає знімок у стан «цього плану ще немає».

---

Назад: [2. Блоки спостережень](02-observation-blocks.md) · Далі: [4. Плани ночі](04-night-plans.md)