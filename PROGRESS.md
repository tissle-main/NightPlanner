## День 1 — 2026-12-21 · тег day-01 · 4 год
Зроблено: Додано рішення, проєкти, основні моделі та тести. Проєкт в докері запускається, тести проходять.
Проблеми: Закінчились ліміти на використання CLAUDE Code. Завтра reset.
План на завтра: M1.

## День 2 — 2026-12-22 · тег day-02 · 8 год
Зроблено: Функціональні вимоги M2, M3, M4
Проблеми: В процесі реалізації потрібні були зміни до доменної моделі. Деякі пункти вимог відкладені, бо відносяться до подальших вимог.
План на завтра: M5, M6, M7.

## День 3 — 2026-12-23 · тег day-03 · 8 год
Зроблено: Функціональні вимоги M5, M6, M7, M8
План на завтра: M9, M10, M11, M12.

## День 4 — 2026-12-24 · тег day-04 · 6 год
Зроблено: Функціональні вимоги M9, M10, M11, M12
План на завтра: M13, M14, M15.

## День 5 — 2026-12-25 · тег day-05 · X год
Зроблено: Функціональні вимоги M13, M14, M15

### M15: обсяг змін
Файли наявних правил, стратегій, ToO, перепланування, оптимізації порядку й пошуку вільного часу не змінено. Нові правила — це `MaintenanceWindowRule` (I13), `MoonRule` (I14) і два рядки в `RuleSet`.

Чому змінено кожен наявний файл (шляхи без префікса проєкту — у `src/NightPlanner.Api`, `Domain/`, `Planning/` і `DataGen/` — у відповідних проєктах):

| Файл | Причина |
|---|---|
| `Features/WeatherUpdates/Process/WeatherUpdateHandler.cs` | Зняття призначень і заповнення звільненого часу (M6) винесено без змін поведінки в `PlanReplanner`: обслуговування перепланує так само. В обробнику лишилася тільки робота з прогнозом |
| `ReplannedNight`, `ReplannedNightResponse`, `AddedAssignmentResponse`, `RemovedAssignmentResponse` | Перенесено з `WeatherUpdates` у `Plans/Replan`, змінено лише простір імен |
| `Features/WeatherUpdates/WeatherUpdateResult.cs` | `using` на нове місце цих типів |
| `Features/Plans/PlansFeature.cs` | Реєстрація `PlanReplanner` |
| `Features/Assignments/AssignmentLifecycleHandler.cs` | Спостереження не можна почати, якщо воно припаде на обслуговування: запізнілий OB міг лишитися в плані |
| `Features/Availability/AvailabilityReader.cs` | Пошук вільного часу (M11) передає вікна обслуговування у знімок; сам алгоритм не змінено |
| `Features/ObservationBlocks/*`, `Features/Series/Submit/*` | Два необов'язкові місячні обмеження в запитах, відповіді й створенні OB |
| `Features/TargetsOfOpportunity/CreateTooRequest.cs`, `TooMapping.cs` | Ті самі обмеження для ToO |
| `Features/TargetsOfOpportunity/CreateTooHandler.cs` | Ті самі обмеження; ціль нового ToO додано до знімка, бо `MoonRule` потребує її координат |
| `Persistence/AppDbContext.cs`, `ObservationBlockConfiguration.cs`, `AppDbContextModelSnapshot.cs` | Дві нові таблиці, два стовпці OB та їхні check-обмеження |
| `Persistence/PlanningSnapshotLoader.cs` | Завантаження місячних даних, вікон обслуговування й обмежень OB |
| `Program.cs`, `Seeding/DataSetWriter.cs` | Реєстрація двох зрізів; запис двох нових наборів даних |
| `Domain/Common/ErrorCodes.cs` | Коди нових помилок |
| `Domain/ObservationBlocks/ObservationBlock.cs`, `Domain/Series/SeriesTemplate.cs`, `CadenceSeries.cs` | Місячні обмеження OB та екземплярів серії |
| `Domain/Plans/PlanVersionCause.cs` | Причина версії плану `Maintenance` |
| `Planning/Rules/RuleSet.cs` | Два рядки: реєстрація `MoonRule` і `MaintenanceWindowRule` |
| `Planning/Rules/RuleCodes.cs`, `UnscheduledReasons.cs` | Код I13 і причини `MOON`, `MAINTENANCE` |
| `Planning/Rules/NightConditions.cs` | Доступ нових правил до нових даних; наявні методи не змінено |
| `Planning/Snapshots/PlanningSnapshot.cs`, `PlanningBlock.cs` | Поля для нових даних |
| `DataGen/DataGenerator.cs`, `DataSet.cs`, `Internal/BlockDraft.cs`, `Internal/WorkloadGenerator.cs` | Місячні дані, вікна обслуговування й обмеження для частини OB. Випадкові числа беруться з окремих потоків, тому решта даних не змінилася |
| Тести: `Fakes/*` у Planning.Tests | Нові дані у випадкових ночах і незалежна перевірка I13 та I14 в `PlanOracle` |
| Тести: `ContentTests`, `DataSetHash`, `DeterminismTests` | Перевірка нових даних генератора; новий еталонний хеш, бо він охоплює нові дані |
| Тести: `ObservationBlockTests`, `AvailabilityTests`, `SeedCommandTests`, `WeatherUpdatesTests` | Нові випадки для M15; у `WeatherUpdatesTests` лише `using` |
| `README.md`, `ARCHITECTURE.md`, `ALGORITHMS.md` | Опис M15, припущення й оновлені заміри |

`git diff --stat` гілки M15 відносно `main` (без цього файлу):

```
ALGORITHMS.md                                                                               |   75 ++--
ARCHITECTURE.md                                                                             |   35 +-
README.md                                                                                   |   46 ++-
src/NightPlanner.Api/Features/Assignments/AssignmentLifecycleHandler.cs                     |   17 +
src/NightPlanner.Api/Features/Availability/AvailabilityReader.cs                            |   10 +
src/NightPlanner.Api/Features/MaintenanceWindows/BrowseMaintenanceWindowsEndpoint.cs        |   40 ++
src/NightPlanner.Api/Features/MaintenanceWindows/Create/CreateMaintenanceWindowEndpoint.cs  |   52 +++
src/NightPlanner.Api/Features/MaintenanceWindows/Create/CreateMaintenanceWindowHandler.cs   |  118 ++++++
src/NightPlanner.Api/Features/MaintenanceWindows/Create/CreateMaintenanceWindowRequest.cs   |    3 +
src/NightPlanner.Api/Features/MaintenanceWindows/Create/CreateMaintenanceWindowValidator.cs |   13 +
src/NightPlanner.Api/Features/MaintenanceWindows/Create/CreatedMaintenanceWindowResponse.cs |    5 +
src/NightPlanner.Api/Features/MaintenanceWindows/MaintenanceWindowResponse.cs               |    3 +
src/NightPlanner.Api/Features/MaintenanceWindows/MaintenanceWindowsFeature.cs               |   20 +
src/NightPlanner.Api/Features/MoonData/MoonDataCodes.cs                                     |    7 +
src/NightPlanner.Api/Features/MoonData/MoonDataFeature.cs                                   |   13 +
src/NightPlanner.Api/Features/MoonData/MoonDataHour.cs                                      |   24 ++
src/NightPlanner.Api/Features/MoonData/MoonDataResponse.cs                                  |    3 +
src/NightPlanner.Api/Features/MoonData/SubmitMoonDataEndpoint.cs                            |   79 ++++
src/NightPlanner.Api/Features/MoonData/SubmitMoonDataHandler.cs                             |   41 ++
src/NightPlanner.Api/Features/MoonData/SubmitMoonDataRequest.cs                             |    8 +
src/NightPlanner.Api/Features/MoonData/SubmitMoonDataValidator.cs                           |   39 ++
src/NightPlanner.Api/Features/ObservationBlocks/ObservationBlockProjection.cs               |    2 +
src/NightPlanner.Api/Features/ObservationBlocks/ObservationBlockResponse.cs                 |    2 +
src/NightPlanner.Api/Features/ObservationBlocks/Submit/NewObservationBlock.cs               |    4 +-
src/NightPlanner.Api/Features/ObservationBlocks/Submit/SubmitObservationBlocksHandler.cs    |    4 +-
src/NightPlanner.Api/Features/Plans/PlansFeature.cs                                         |    2 +
src/NightPlanner.Api/Features/{WeatherUpdates => Plans/Replan}/AddedAssignmentResponse.cs   |    2 +-
src/NightPlanner.Api/Features/Plans/Replan/PlanReplanner.cs                                 |  119 ++++++
src/NightPlanner.Api/Features/{WeatherUpdates => Plans/Replan}/RemovedAssignmentResponse.cs |    2 +-
src/NightPlanner.Api/Features/Plans/Replan/ReplanTrigger.cs                                 |    6 +
src/NightPlanner.Api/Features/{WeatherUpdates/Process => Plans/Replan}/ReplannedNight.cs    |    3 +-
src/NightPlanner.Api/Features/{WeatherUpdates => Plans/Replan}/ReplannedNightResponse.cs    |    2 +-
src/NightPlanner.Api/Features/Series/Submit/SubmitSeriesHandler.cs                          |    4 +-
src/NightPlanner.Api/Features/Series/Submit/SubmitSeriesRequest.cs                          |    4 +-
src/NightPlanner.Api/Features/TargetsOfOpportunity/CreateTooHandler.cs                      |   18 +-
src/NightPlanner.Api/Features/TargetsOfOpportunity/CreateTooRequest.cs                      |    4 +-
src/NightPlanner.Api/Features/TargetsOfOpportunity/TooMapping.cs                            |    6 +-
src/NightPlanner.Api/Features/WeatherUpdates/Process/WeatherUpdateHandler.cs                |  103 +----
src/NightPlanner.Api/Features/WeatherUpdates/WeatherUpdateResult.cs                         |    2 +
src/NightPlanner.Api/Persistence/AppDbContext.cs                                            |    9 +
src/NightPlanner.Api/Persistence/Configurations/MaintenanceWindowConfiguration.cs           |   22 +
src/NightPlanner.Api/Persistence/Configurations/MoonHourConfiguration.cs                    |   35 ++
src/NightPlanner.Api/Persistence/Configurations/ObservationBlockConfiguration.cs            |    8 +
src/NightPlanner.Api/Persistence/Migrations/20261225153441_MaintenanceAndMoon.Designer.cs   | 1528 +++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++
src/NightPlanner.Api/Persistence/Migrations/20261225153441_MaintenanceAndMoon.cs            |  124 ++++++
src/NightPlanner.Api/Persistence/Migrations/AppDbContextModelSnapshot.cs                    |  115 ++++++
src/NightPlanner.Api/Persistence/PlanningSnapshotLoader.cs                                  |   35 ++
src/NightPlanner.Api/Persistence/SiteLock.cs                                                |   12 +
src/NightPlanner.Api/Program.cs                                                             |    6 +
src/NightPlanner.Api/Seeding/DataSetWriter.cs                                               |    2 +
src/NightPlanner.DataGen/DataGenerator.cs                                                   |    2 +
src/NightPlanner.DataGen/DataSet.cs                                                         |    3 +
src/NightPlanner.DataGen/Internal/BlockDraft.cs                                             |    4 +-
src/NightPlanner.DataGen/Internal/MaintenanceGenerator.cs                                   |   45 +++
src/NightPlanner.DataGen/Internal/MoonGenerator.cs                                          |   59 +++
src/NightPlanner.DataGen/Internal/WorkloadGenerator.cs                                      |   25 +-
src/NightPlanner.Domain/Common/ErrorCodes.cs                                                |   11 +
src/NightPlanner.Domain/Moon/MoonHour.cs                                                    |   73 ++++
src/NightPlanner.Domain/ObservationBlocks/ObservationBlock.cs                               |   31 +-
src/NightPlanner.Domain/Plans/PlanVersionCause.cs                                           |    1 +
src/NightPlanner.Domain/Series/CadenceSeries.cs                                             |    4 +-
src/NightPlanner.Domain/Series/SeriesTemplate.cs                                            |    4 +-
src/NightPlanner.Domain/Sites/MaintenanceWindow.cs                                          |   70 ++++
src/NightPlanner.Planning/Rules/BlockedStarts.cs                                            |   10 +
src/NightPlanner.Planning/Rules/MaintenanceWindowRule.cs                                    |   38 ++
src/NightPlanner.Planning/Rules/MoonRule.cs                                                 |   82 ++++
src/NightPlanner.Planning/Rules/NightConditions.cs                                          |   16 +
src/NightPlanner.Planning/Rules/RuleCodes.cs                                                |    1 +
src/NightPlanner.Planning/Rules/RuleSet.cs                                                  |    2 +
src/NightPlanner.Planning/Rules/UnscheduledReasons.cs                                       |    2 +
src/NightPlanner.Planning/Snapshots/PlanningBlock.cs                                        |    6 +
src/NightPlanner.Planning/Snapshots/PlanningSnapshot.cs                                     |    4 +
tests/NightPlanner.Api.IntegrationTests/Availability/AvailabilityTests.cs                   |   17 +
tests/NightPlanner.Api.IntegrationTests/MaintenanceWindows/MaintenanceRequests.cs           |   37 ++
tests/NightPlanner.Api.IntegrationTests/MaintenanceWindows/MaintenanceWindowsTests.cs       |  314 ++++++++++++++
tests/NightPlanner.Api.IntegrationTests/MoonData/MoonDataTests.cs                           |  276 +++++++++++++
tests/NightPlanner.Api.IntegrationTests/Seeding/SeedCommandTests.cs                         |    2 +
tests/NightPlanner.Api.IntegrationTests/WeatherUpdates/WeatherUpdatesTests.cs               |    1 +
tests/NightPlanner.DataGen.Tests/ContentTests.cs                                            |   44 ++
tests/NightPlanner.DataGen.Tests/DeterminismTests.cs                                        |    2 +-
tests/NightPlanner.DataGen.Tests/Fakes/DataSetHash.cs                                       |   18 +
tests/NightPlanner.Domain.Tests/Moon/MoonHourTests.cs                                       |   57 +++
tests/NightPlanner.Domain.Tests/ObservationBlocks/ObservationBlockTests.cs                  |   29 ++
tests/NightPlanner.Domain.Tests/Sites/MaintenanceWindowTests.cs                             |  120 ++++++
tests/NightPlanner.Planning.Tests/Fakes/MediumNight.cs                                      |    4 +
tests/NightPlanner.Planning.Tests/Fakes/Nights.cs                                           |   18 +
tests/NightPlanner.Planning.Tests/Fakes/Opportunities.cs                                    |   15 +-
tests/NightPlanner.Planning.Tests/Fakes/PlanOracle.cs                                       |   63 ++-
tests/NightPlanner.Planning.Tests/Fakes/RandomNights.cs                                     |   55 ++-
tests/NightPlanner.Planning.Tests/Fakes/RandomSky.cs                                        |   22 +
tests/NightPlanner.Planning.Tests/Rules/MaintenanceWindowRuleTests.cs                       |  121 ++++++
tests/NightPlanner.Planning.Tests/Rules/MoonRuleTests.cs                                    |  176 ++++++++
92 files changed, 4545 insertions(+), 175 deletions(-)
```