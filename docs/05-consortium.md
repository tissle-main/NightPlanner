# 5. Конфігурація ночі й усі майданчики

Попередні розділи розглядали один майданчик з уже встановленими інструментами. Тут — два питання рівнем вище: які інструменти встановити і як спланувати всі майданчики разом.

## Конфігурація ночі

Кількість портів обмежена, тому не кожен інструмент можна встановити. Код — у [`Features/NightConfigurations/`](../src/NightPlanner.Api/Features/NightConfigurations/).

### Пропозиція

`POST /api/nights/{date}/configuration-proposal` підказує найкраще розташування ([`ProposeConfigurationHandler`](../src/NightPlanner.Api/Features/NightConfigurations/Propose/ProposeConfigurationHandler.cs)):

1. Уявляємо, що на кожному телескопі стоять усі сумісні інструменти: [`PlanningSnapshotLoader.LoadConfigurationsAsync`](../src/NightPlanner.Api/Persistence/PlanningSnapshotLoader.cs).
2. Для кожної пари «інструмент, телескоп» рахуємо попит: сумарну цінність блоків, які вона могла б виконати ([`ConfigurationDemand.Of`](../src/NightPlanner.Planning/Configuration/ConfigurationDemand.cs)). Враховуються вимоги до інструмента й видимість, але не погода.
3. Обираємо пари з найбільшою сумою ([`ExactConfiguration.Choose`](../src/NightPlanner.Planning/Configuration/ExactConfiguration.cs)). Інструмент стоїть щонайбільше на одному телескопі, а на телескопі їх не більше, ніж портів.

Вибір точний (угорський алгоритм), а не наближений. Простий варіант «бери найбільше» лишився в [`GreedyConfiguration`](../src/NightPlanner.Planning/Configuration/GreedyConfiguration.cs) лише для порівняння.

Пропозиція нічого не зберігає.

### Зміна

`PUT /api/sites/{siteId}/nights/{date}/configuration` задає повний список інструментів ночі ([`ChangeConfigurationHandler`](../src/NightPlanner.Api/Features/NightConfigurations/Change/ChangeConfigurationHandler.cs)). [`Night.Reconfigure`](../src/NightPlanner.Domain/Nights/Night.cs) перевіряє його весь до того, як щось змінити.

Якщо опублікований план використовує інструмент, який знімають, відповідь — 409 з порушеннями I5. Зміна блокує той самий рядок ночі, що й публікація, тому ці дві операції не можуть розминутися.

## Чернетки для всіх майданчиків

`POST /api/nights/{date}/plans` будує чернетки всіх майданчиків одночасно ([`BuildNightDraftsHandler`](../src/NightPlanner.Api/Features/Plans/BuildNightDrafts/BuildNightDraftsHandler.cs)). Складність у тому, що майданчики ділять спільне: той самий блок можна виконати на кількох, а квота програми одна на всіх. Якби кожен планував незалежно, блок міг би потрапити у два плани, а квота — вичерпатися двічі.

[`ConsortiumPlanner.BuildAsync`](../src/NightPlanner.Planning/Consortium/ConsortiumPlanner.cs) ділить спільне до паралельної роботи:

| Крок | Як | Що робиться |
|---|---|---|
| 1 | паралельно | кожен майданчик знаходить блоки, які може виконати ([`SitePlanning`](../src/NightPlanner.Planning/Consortium/SitePlanning.cs)) |
| 2 | послідовно | спільні блоки й квоти діляться між майданчиками ([`ConsortiumShares.Split`](../src/NightPlanner.Planning/Consortium/ConsortiumShares.cs)) |
| 3 | паралельно | стратегія заповнює кожен майданчик у межах його частки |
| 4 | послідовно | вільний час дозаповнюється тим, що лишилося |
| 5 | паралельно | визначаються причини непризначення |

Спільний блок отримує майданчик із найменшим попитом на телескоп. Квота ділиться пропорційно попиту.

Потоки не мають спільного змінюваного стану, а послідовні кроки йдуть за ідентифікатором майданчика. Тому результат не залежить від кількості потоків.

Усі чернетки записуються однією транзакцією. Вони разом не перевищують квот, отже, їх можна опублікувати всі. Майданчики без ночі, із закінченою ніччю або вже опублікованим планом потрапляють у `skipped` із причиною.

---

Назад: [4. Плани ночі](04-night-plans.md) · Далі: [6. Фонові задачі](06-background-jobs.md)