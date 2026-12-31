# 10. Імпорт розкладу

Обсерваторія має історію спостережень в інших системах. Її можна перевірити, а потім завантажити в архів. Код API — у [`Features/ScheduleImports/`](../src/NightPlanner.Api/Features/ScheduleImports/), алгоритми — у [`src/NightPlanner.Planning/ScheduleImports/`](../src/NightPlanner.Planning/ScheduleImports/).

| | Перевірка | Імпорт |
|---|---|---|
| Маршрут | `POST /api/schedule-imports/validate` | `POST /api/schedule-imports` |
| Записів | до 200 000 | до 1 000 000 |
| Відповідь | звіт одразу | 202 і фонова задача |
| Що змінює | нічого | додає записи в архів |

Формат запису однаковий: блок, телескоп, інструмент, початок і кінець.

## Що перевіряється

[`ScheduleImportChecker`](../src/NightPlanner.Planning/ScheduleImports/ScheduleImportChecker.cs) складає звіт із чотирьох списків:

- **некоректні записи** — немає поля, невідомий ідентифікатор, хибний інтервал ([`ImportRecordCheck`](../src/NightPlanner.Planning/ScheduleImports/ImportRecordCheck.cs));
- **перетини на телескопі** — два спостереження одночасно (I6);
- **перетини за інструментом** — інструмент одночасно на двох телескопах (I11);
- **дублікати** — той самий блок у кількох записах.

Загальна кількість завжди точна, а сам список обмежено параметром `limit` ([`Excerpt`](../src/NightPlanner.Planning/ScheduleImports/Excerpt.cs)). Це важливо: якщо перетинаються всі записи, пар можуть бути мільярди.

### Чому це швидко

Порівнювати кожен запис із кожним — O(n²). [`OverlapSearch`](../src/NightPlanner.Planning/ScheduleImports/OverlapSearch.cs) сортує записи за початком. Тоді для кожного досить знати, скільки попередніх ще не закінчилися: саме з ними він перетинається. Це O(n log n), без перебору пар.

Правила I6 та I11 тут реалізовано окремо від рушія, бо обсяги зовсім інші. Щоб дві реалізації не розійшлися, тест порівнює їхні результати на випадкових даних.

## Імпорт архіву

### Приймання

[`SubmitScheduleImportEndpoint`](../src/NightPlanner.Api/Features/ScheduleImports/Submit/SubmitScheduleImportEndpoint.cs) пише тіло запиту потоком у файл ([`ImportFileStore`](../src/NightPlanner.Api/Features/ScheduleImports/ImportFileStore.cs)) і ставить задачу в чергу. Файл може мати 256 МБ, тому в пам'ять він цілком не потрапляє.

### Обробка

[`ScheduleImportHandler`](../src/NightPlanner.Api/Features/ScheduleImports/Run/ScheduleImportHandler.cs) проходить три етапи:

1. **Читання** (прогрес до 40 %). [`ImportFileReader`](../src/NightPlanner.Api/Features/ScheduleImports/Run/ImportFileReader.cs) читає JSON-масив або NDJSON запис за записом. [`ImportCollector`](../src/NightPlanner.Planning/ScheduleImports/ImportCollector.cs) лишає коректні записи й рахує хибні.
2. **Порівняння** (до 60 %). [`ArchiveImport`](../src/NightPlanner.Planning/ScheduleImports/ArchiveImport.cs) проходить архів у відсортованому порядку поряд із файлом і позначає конфлікти.
3. **Запис** (до 100 %). [`ArchiveStore.CopyAsync`](../src/NightPlanner.Api/Features/ScheduleImports/Run/ArchiveStore.cs) додає записи частинами по 25 000. Усі частини — в одній транзакції, тож скасований імпорт не лишає нічого.

### Політики

Що робити з конфліктами, визначає параметр `policy` ([`ImportPolicies`](../src/NightPlanner.Planning/ScheduleImports/ImportPolicies.cs)):

| Політика | Що зберігається |
|---|---|
| `reject-all` (стандартна) | усе або, якщо є хоч один конфлікт, нічого |
| `skip-conflicting` | записи без конфліктів |
| `maximize-kept` | найбільша можлива кількість записів без перетинів на телескопі |

`maximize-kept` спершу відкидає дублікати, конфлікти з архівом і за інструментом. Далі на кожному телескопі бере записи за зростанням кінця: хто раніше звільняє телескоп, той лишає більше місця іншим. Доведення оптимальності — в [ALGORITHMS.md](../ALGORITHMS.md), M14.

Повторний імпорт того самого файлу безпечний: записи, які вже є в архіві, рахуються як `alreadyArchived` і не дублюються.

### Що далі з архівом

Архівні спостереження ([`ArchivedAssignment`](../src/NightPlanner.Domain/Archive/ArchivedAssignment.cs)) враховує звіт про використання телескопів. На стани блоків, квоти й плани вони не впливають.

---

Назад: [9. Вільний час і звіти](09-availability-and-reports.md) · Далі: [11. Платформа API](11-platform.md)