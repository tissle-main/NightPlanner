# 4. Плани ночі

Рушій із розділу [3](03-planning-engine.md) лише обчислює. Цей розділ описує, що відбувається з планом у системі: від чернетки до виконаного спостереження. Код — у [`Features/Plans/`](../src/NightPlanner.Api/Features/Plans/) і [`Features/Assignments/`](../src/NightPlanner.Api/Features/Assignments/).

```mermaid
flowchart LR
    Build[Побудова] --> Draft[Draft]
    Draft -->|публікація| Published[Published, версія 1]
    Published -->|ручна зміна, погода, відкат...| Next[Published, версія N + 1]
    Next --> Next
```

## Чернетка

`POST /api/sites/{siteId}/nights/{date}/plans` викликає [`BuildDraftHandler.HandleAsync`](../src/NightPlanner.Api/Features/Plans/BuildDraft/BuildDraftHandler.cs):

1. Перевіряє, що ніч ще не закінчилася. Якщо на неї вже є опублікований план, endpoint відповідає 409 ще раніше.
2. Читає знімок в одній транзакції, щоб усі запити бачили той самий стан.
3. Будує план поза транзакцією: [`NightPlanBuilder.Build`](../src/NightPlanner.Planning/NightPlanBuilder.cs).
4. Зберігає чернетку й список непризначених блоків ([`DraftWriter`](../src/NightPlanner.Api/Features/Plans/DraftWriter.cs)).

Чернетка нічого не резервує й не змінює стану блоків. Тому їх можна побудувати кілька й порівняти. Якщо дані згодом зміняться, це виявить публікація.

## Публікація

`POST /api/plans/{planId}/publish` викликає [`PublishPlanHandler.HandleAsync`](../src/NightPlanner.Api/Features/Plans/Publish/PublishPlanHandler.cs):

1. Бере блокування ночі та програм через [`PlanOpener.OpenAsync`](../src/NightPlanner.Api/Features/Plans/PlanOpener.cs). До кінця транзакції ніхто інший не змінить цей план і ці квоти.
2. Перевіряє, що план — чернетка, ніч триває або ще попереду, а іншого опублікованого плану на неї немає.
3. Перевіряє план усіма правилами на свіжих даних. За порушень відповідь — 409 `plan_conflict` зі списком, і нічого не змінюється.
4. Переводить блоки в `Scheduled`, резервуючи хвилини.
5. Записує версію 1.

Повторний запит із тим самим `Idempotency-Key` поверне ту саму відповідь (розділ [11](11-platform.md)).

Обмеження бази даних теж не дозволить двох опублікованих планів на одну ніч: частковий унікальний індекс описано в [`NightPlanConfiguration`](../src/NightPlanner.Api/Persistence/Configurations/NightPlanConfiguration.cs).

## Ручні зміни

`PATCH /api/plans/{planId}/assignments` приймає списки `add`, `move` і `remove`. [`ChangeAssignmentsHandler`](../src/NightPlanner.Api/Features/Plans/ChangeAssignments/ChangeAssignmentsHandler.cs) застосовує всі зміни до плану, а тоді перевіряє результат цілком. Тому можна, наприклад, поміняти два блоки місцями одним запитом: проміжний стан не перевіряється.

Перемістити чи видалити можна лише блок, який ще не розпочато. Терміновий запит вручну не змінюється (`too_fixed`).

## Версії

Кожна зміна опублікованого плану створює [`PlanVersion`](../src/NightPlanner.Domain/Plans/PlanVersion.cs): повну копію призначень із номером, причиною, автором і часом. Причини перелічено в [`PlanVersionCause`](../src/NightPlanner.Domain/Plans/PlanVersionCause.cs).

Версію створює сам план: [`NightPlan.RecordChange`](../src/NightPlanner.Domain/Plans/NightPlan.cs) порівнює призначення до й після зміни. Якщо нічого не змінилося, версії не буде.

Різницю між версіями рахує [`PlanDiff.Between`](../src/NightPlanner.Domain/Plans/PlanDiff.cs): що додано, видалено, переміщено й скільки лишилося без змін. Окремо її не зберігають, бо вона випливає з двох копій. Маршрути — у [`PlanVersionsEndpoints`](../src/NightPlanner.Api/Features/Plans/Versions/PlanVersionsEndpoints.cs).

## Відкат

`POST …/versions/{number}/rollback` повертає план до старої версії ([`RollbackHandler`](../src/NightPlanner.Api/Features/Plans/Rollback/RollbackHandler.cs)):

1. [`PlanVersion.RestoreOver`](../src/NightPlanner.Domain/Plans/PlanVersion.cs) визначає, що треба змінити. Блоки, які вже почалися, лишаються на поточних місцях.
2. Результат перевіряється **чинними** правилами: з часу тієї версії могла змінитися погода, квота чи стан блоків. За порушень — 409.
3. Створюється нова версія з причиною `Rollback`. Історія не переписується.

## Виконання

Оператор веде спостереження трьома запитами до `/api/assignments/{id}` ([`AssignmentLifecycleHandler`](../src/NightPlanner.Api/Features/Assignments/AssignmentLifecycleHandler.cs)):

| Запит | Що відбувається |
|---|---|
| `start` | блок стає `InProgress`. Перевіряється, що ніч триває, телескоп вільний і не на обслуговуванні, а попередники завершені |
| `complete` | блок стає `Completed`, резерв стає витратою квоти |
| `fail` | блок знімається з плану й повертається в `Pending`, резерв звільняється. Після третього збою — `Abandoned` |

Збій знімає блок із плану навмисно: інакше після нового планування він мав би два місця одночасно.

## Закриття

Домен має перехід `Published → Closed` ([`NightPlan.Close`](../src/NightPlanner.Domain/Plans/NightPlan.cs)), і закритий план не можна змінити. Зараз його викликає лише генератор даних для минулих ночей. Операції API, яка закриває план, немає.

---

Назад: [3. Рушій планування](03-planning-engine.md) · Далі: [5. Конфігурація ночі й усі майданчики](05-consortium.md)