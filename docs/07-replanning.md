# 7. Зміни умов

Опублікований план зустрічається з реальністю. Розділ описує чотири події: нова погода, обслуговування телескопа, дані про Місяць і термінове спостереження.

## Спільне перепланування

Погода й обслуговування діють однаково: частина призначень стає неможливою, а решту треба зберегти. Принцип — **не чіпати те, що лишилося допустимим**. Люди вже розраховують на ці призначення.

Алгоритм — [`NightReplanner`](../src/NightPlanner.Planning/Replanning/NightReplanner.cs):

1. **Зняти неможливе.** [`NightReplanner.RemoveViolating`](../src/NightPlanner.Planning/Replanning/NightReplanner.cs) знімає ще не розпочаті призначення, що порушують задане правило: I4 для погоди, I13 для обслуговування.
2. **Зняти наслідки.** Без попередника залежний блок теж недопустимий. Такі призначення знімаються по одному, доки не лишиться нових порушень.
3. **Заповнити вільний час.** [`NightReplanner.Fill`](../src/NightPlanner.Planning/Replanning/NightReplanner.cs) додає блоки жадібним проходом. Він лише додає, тож наявні призначення зберігають телескоп і час.

Якщо зачеплено кілька ночей, спершу знімаються призначення в усіх, а тоді ночі заповнюються по черзі. Так блок, знятий з пізнішої ночі, може потрапити в ранішу.

У базі це застосовує [`PlanReplanner.ReplanAsync`](../src/NightPlanner.Api/Features/Plans/Replan/PlanReplanner.cs): повертає зняті блоки в `Pending`, планує нові, записує версію. Чим відрізняються події, описує [`ReplanTrigger`](../src/NightPlanner.Api/Features/Plans/Replan/ReplanTrigger.cs): правило, причина повернення блока, причина версії й автор.

## Погода

`POST /api/sites/{siteId}/weather-updates` приймає від 1 до 168 годин прогнозу ([`SubmitWeatherUpdateEndpoint`](../src/NightPlanner.Api/Features/WeatherUpdates/Submit/SubmitWeatherUpdateEndpoint.cs)). Клієнт сам обирає `updateId`, тому повторне надсилання не створює другої задачі.

Далі у фоні [`WeatherUpdateHandler.HandleAsync`](../src/NightPlanner.Api/Features/WeatherUpdates/Process/WeatherUpdateHandler.cs) в одній транзакції:

1. Зберігає новий прогноз, замінюючи наявні години.
2. Блокує всі ночі, які він зачіпає, навіть без плану: саме зараз хтось може публікувати його за старим прогнозом.
3. Переплановує опубліковані плани.
4. Зберігає результат задачі: що знято, що додано, як змінилася цінність.

## Обслуговування

`POST /api/telescopes/{id}/maintenance-windows` робить те саме, але одразу, без черги ([`CreateMaintenanceWindowHandler`](../src/NightPlanner.Api/Features/MaintenanceWindows/Create/CreateMaintenanceWindowHandler.cs)). Є додаткова перевірка: якщо на телескопі в цей час уже триває спостереження, вікно відхиляється (409 `maintenance_observation_running`).

Старт спостереження теж перевіряє вікна, бо блок може запізнитися й зайти в обслуговування.

## Місяць

`POST /api/sites/{siteId}/moon-data` лише зберігає погодинні дані ([`SubmitMoonDataHandler`](../src/NightPlanner.Api/Features/MoonData/SubmitMoonDataHandler.cs)). Опубліковані плани при цьому не змінюються: дані враховують наступні побудови й перевірки через правило I14.

## Термінове спостереження (ToO)

Наднова не чекатиме завтрашнього плану. `POST /api/sites/{siteId}/too` вставляє спостереження в опублікований план, за потреби витісняючи інші блоки ([`CreateTooHandler`](../src/NightPlanner.Api/Features/TargetsOfOpportunity/CreateTooHandler.cs)).

ToO — це звичайний [`ObservationBlock`](../src/NightPlanner.Domain/ObservationBlocks/ObservationBlock.cs) без програми, його створює [`ObservationBlock.CreateTargetOfOpportunity`](../src/NightPlanner.Domain/ObservationBlocks/ObservationBlock.cs). Він не має квоти й залежностей.

Мета — витіснити якнайменшу сумарну цінність:

1. Беруться всі ночі майданчика, що перетинають вікно запиту.
2. Для кожного телескопа [`DisplacementSearch`](../src/NightPlanner.Planning/TargetsOfOpportunity/DisplacementSearch.cs) знаходить найдешевший момент початку. Ціна — цінність блоків, які перетинаються з ToO, разом із залежними від них.
3. [`OpportunityPlanner.Plan`](../src/NightPlanner.Planning/TargetsOfOpportunity/OpportunityPlanner.cs) обирає найдешевшу ніч, а за рівності — найраніший початок.
4. [`OpportunityNight.Place`](../src/NightPlanner.Planning/TargetsOfOpportunity/OpportunityNight.cs) прибирає витіснені блоки, ставить ToO й шукає витісненим нове місце тієї самої ночі.

Не витісняються блоки, що вже почалися, та інші ToO.

Відповідь показує кожен витіснений блок і його нове місце, якщо воно знайшлося. Якщо місця немає взагалі, відповідь — 422 `too_not_placeable` з причиною для кожного телескопа, і нічого не змінюється.

Чому витіснення справді мінімальне, доведено в [ALGORITHMS.md](../ALGORITHMS.md), M5.

---

Назад: [6. Фонові задачі](06-background-jobs.md) · Далі: [8. Серії та прогноз](08-series-and-forecast.md)