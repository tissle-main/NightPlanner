# 9. Вільний час і звіти

Операції цього розділу лише читають дані. Вони показують, де ще є місце і як використовується наявне.

## Пошук вільного часу

`GET /api/availability` знаходить найближчі проміжки, у які вміститься спостереження заданої тривалості. Можна вказати потрібні можливості інструмента, погоду й ціль.

Ідея проста: уявити пробний блок такої тривалості й запитати рушій, коли він міг би початися. [`AvailabilitySearch.Find`](../src/NightPlanner.Planning/Availability/AvailabilitySearch.cs) будує цей блок без програми, тому квота, залежності й час перемикання на нього не діють, а погода, видимість, обслуговування й зайнятість — діють. Окремої реалізації цих умов немає.

Відповідь перетворюється назад на проміжок. Якщо блок на 60 хвилин може початися будь-коли з 22:00 до 23:30, то вільний час — 22:00–00:30.

[`AvailabilityReader`](../src/NightPlanner.Api/Features/Availability/AvailabilityReader.cs) не читає весь семестр одразу. Він бере ночі порціями за часом і зупиняється, щойно знайдено достатньо проміжків, раніших за наступну непрочитану ніч.

Зайнятим час роблять лише опубліковані плани. Чернетки не враховуються.

## Використання телескопів

`GET /api/reports/telescope-utilization` показує, яка частина придатного часу зайнята спостереженнями:

```
utilization = (виконані + заплановані + архівні хвилини) / (хвилини ночей − хвилини закриття)
```

1. [`TelescopeUtilizationReader`](../src/NightPlanner.Api/Features/Reports/TelescopeUtilization/TelescopeUtilizationReader.cs) отримує з бази хвилини для кожного телескопа й ночі.
2. [`SiteClosure.MinutesOf`](../src/NightPlanner.Planning/Reports/SiteClosure.cs) рахує, скільки ночі майданчик був закритий. Час без прогнозу теж рахується як закритий.
3. [`UtilizationReport.Build`](../src/NightPlanner.Planning/Reports/UtilizationReport.cs) групує за телескопом, майданчиком або тижнем.

Якщо майданчик був закритий увесь час, коефіцієнт — `null`, а не нуль: ділити немає на що ([`UtilizationRow.Utilization`](../src/NightPlanner.Planning/Reports/UtilizationRow.cs)).

## Квоти програм

`GET /api/reports/program-quotas` повертає для кожної програми виділені, використані, зарезервовані й вільні хвилини, а також попит — тривалість блоків, що чекають. Поле `pressure` показує відношення попиту до залишку: чим воно більше, тим менше шансів виконати все.

Усе рахує база одним запитом ([`ProgramQuotasEndpoint`](../src/NightPlanner.Api/Features/Reports/ProgramQuotas/ProgramQuotasEndpoint.cs)), бо сортування за `pressure` має відбутися до поділу на сторінки. Доступні сортування — у [`ProgramQuotasSort`](../src/NightPlanner.Api/Features/Reports/ProgramQuotas/ProgramQuotasSort.cs).

---

Назад: [8. Серії та прогноз](08-series-and-forecast.md) · Далі: [10. Імпорт розкладу](10-schedule-imports.md)