# 2. Блоки спостережень

Блок з'являється в системі, коли його подає керівник програми. Розділ описує подання, залежності між блоками й відкликання. Код — у [`Features/ObservationBlocks/`](../src/NightPlanner.Api/Features/ObservationBlocks/).

## Подання пакета

`POST /api/programs/{programId}/observation-blocks` приймає від 1 до 500 блоків. Пакет атомарний: зберігаються або всі блоки, або жоден.

Перевірки в [`SubmitObservationBlocksEndpoint`](../src/NightPlanner.Api/Features/ObservationBlocks/Submit/SubmitObservationBlocksEndpoint.cs), до транзакції:

1. Програма існує, і користувач є її керівником.
2. Форма запиту правильна ([`SubmitObservationBlocksValidator`](../src/NightPlanner.Api/Features/ObservationBlocks/Submit/SubmitObservationBlocksValidator.cs)).
3. Блоки пакета не залежать один від одного по колу ([`BatchCycle`](../src/NightPlanner.Api/Features/ObservationBlocks/Submit/BatchCycle.cs)).

Далі [`SubmitObservationBlocksHandler.HandleAsync`](../src/NightPlanner.Api/Features/ObservationBlocks/Submit/SubmitObservationBlocksHandler.cs) в одній транзакції:

1. Блокує рядок програми, щоб її граф залежностей ніхто не змінював одночасно.
2. Створює блоки. Конструктор [`ObservationBlock`](../src/NightPlanner.Domain/ObservationBlocks/ObservationBlock.cs) перевіряє значення, а [`ObservationBlock.RequireCoveredBy`](../src/NightPlanner.Domain/ObservationBlocks/ObservationBlock.cs) — що хоча б один інструмент має всі потрібні можливості.
3. Завантажує наявні блоки, на які посилається пакет.
4. Зберігає нові блоки, щоб вони отримали ідентифікатори, і зв'язує їх залежностями.
5. Записує подання в журнал операцій.

Помилки не зупиняють обробку на першому ж блоці. Вони збираються з усього пакета й повертаються разом, із шляхом до кожного поля. Якщо є хоч одна, транзакція відкочується.

## Залежності

Залежність означає: «цей блок може початися не раніше ніж через `lagMinutes` хвилин після завершення попередника». Блок зберігає список своїх попередників ([`Dependency`](../src/NightPlanner.Domain/ObservationBlocks/Dependency.cs)).

Замінює їх `PUT /api/observation-blocks/{id}/dependencies`. [`ObservationBlock.ReplaceDependencies`](../src/NightPlanner.Domain/ObservationBlocks/ObservationBlock.cs) дозволяє це лише для блока в стані `Pending` і відхиляє:

- залежність від самого себе;
- попередника з іншої програми;
- попередника, який уже ніколи не виконається (`Withdrawn`, `Cancelled`, `Abandoned`, `Missed`);
- повтор того самого попередника.

### Чому не може виникнути цикл

Цикл шукає [`DependencyCycle.Find`](../src/NightPlanner.Planning/Dependencies/DependencyCycle.cs): обхід графа вглиб без рекурсії. Збережений граф завжди без циклів, тому досить перевірити лише нове:

- під час подання — ребра всередині пакета, бо наявні блоки не можуть залежати від нових;
- під час зміни — шляхи від зміненого блока ([`ChangeDependenciesHandler`](../src/NightPlanner.Api/Features/ObservationBlocks/ChangeDependencies/ChangeDependenciesHandler.cs)).

Дві одночасні зміни `A → B` і `B → A` поодинці допустимі, а разом утворюють цикл. Тому обидві операції спершу беруть [`ProgramLock.LockProgramAsync`](../src/NightPlanner.Api/Persistence/ProgramLock.cs) і виконуються по черзі.

## Перегляд

`GET /api/observation-blocks` повертає сторінку з фільтрами й сортуванням ([`BrowseObservationBlocksEndpoints`](../src/NightPlanner.Api/Features/ObservationBlocks/Browse/BrowseObservationBlocksEndpoints.cs), [`ObservationBlockSort`](../src/NightPlanner.Api/Features/ObservationBlocks/Browse/ObservationBlockSort.cs)). Фільтр `satisfiableBy` знаходить блоки, які може виконати інструмент із заданими можливостями.

## Відкликання

`POST /api/observation-blocks/{id}/withdraw` скасовує блок і все, що від нього залежить: без попередника залежні блоки не виконати.

[`WithdrawHandler`](../src/NightPlanner.Api/Features/ObservationBlocks/Withdraw/WithdrawHandler.cs) працює так:

1. [`DependentSearch.Find`](../src/NightPlanner.Planning/Dependencies/DependentSearch.cs) обходить граф у зворотному напрямку й збирає всі залежні блоки, прямі й непрямі.
2. [`WithdrawalCascade.Apply`](../src/NightPlanner.Domain/ObservationBlocks/WithdrawalCascade.cs) переводить відкликаний блок у `Withdrawn`, а залежні в станах `Pending` і `Scheduled` — у `Cancelled`. Розпочаті й виконані блоки не змінюються. Резерв квоти повертається.
3. [`PublishedBlocks.RemoveAsync`](../src/NightPlanner.Api/Features/Plans/PublishedBlocks.cs) знімає блоки з опублікованих планів і створює версії цих планів.
4. У журнал потрапляє відкликання і кожне скасування з посиланням на блок-причину.

Усе це одна транзакція. Є одна складність: спершу треба блокувати ночі, а потім програму, але які ночі зачеплено, стає видно лише під блокуванням програми. [`PublishedBlocks.ChangeLockedAsync`](../src/NightPlanner.Api/Features/Plans/PublishedBlocks.cs) розв'язує це повтором: якщо знайшлася нова ніч, транзакція починається знову вже з її блокуванням.

Звільнений час автоматично не заповнюється. Планувальник може використати його ручною зміною (розділ [4](04-night-plans.md)).

## Журнал операцій

Подання, зміни залежностей, відкликання й каскадні скасування записуються як [`AuditEntry`](../src/NightPlanner.Api/Persistence/AuditEntry.cs) у тій самій транзакції, що й сама операція. Тому відхилена операція сліду не лишає. Читає журнал `GET /api/audit` ([`AuditFeature`](../src/NightPlanner.Api/Features/Audit/AuditFeature.cs)).

---

Назад: [1. Предметна область](01-domain.md) · Далі: [3. Рушій планування](03-planning-engine.md)