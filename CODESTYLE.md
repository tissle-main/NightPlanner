# C# Code Style

Стиль коду для C#, ASP.NET Core, Blazor і тестів. Документ не залежить від конкретного проєкту: правила, специфічні для проєкту (архітектура, бібліотеки, структура папок), описуються окремо, наприклад у `CLAUDE.md` або `README.md`.

Цю незалежність зберігаємо, коли документ змінюється. Сюди не потрапляють назви проєкту, його типів і констант, команди з назвою рішення, назви агентів чи скриптів, перелік бібліотек проєкту. Приклади пишемо на нейтральному домені (замовлення, клієнти, товари). Якщо правило має проєктну частину, загальне правило лишається тут, а проєктні подробиці записуємо в документації проєкту з посиланням на ідентифікатор правила.

## Як читати

- Кожне правило має ідентифікатор (`FMT-1`, `LAM-3`…), на який можна посилатися в рев'ю.
- Позначка **[збірка: ID]** — правило перевіряє аналізатор через `.editorconfig` (див. [Додаток](#додаток-інструменти)). **[рев'ю]** — аналізатора немає, правило перевіряють люди.
- Приклади мають мітки `//так` і `//не так`. Приклади самі відповідають усім правилам документа.
- Якщо два правила суперечать одне одному, діє вужче (конкретніше). Якщо ситуацію не описано, дотримуйся найближчого правила й питай.
- Попередження збірку не зупиняють, але код зливаємо без попереджень.

## Як перевіряти

Стосується і людей, і AI-асистентів.

Написання коду й прохід по стилю — дві окремі операції. Під час написання увага на поведінці, а не на оформленні.

1. Під час написання дотримуємося лише **правил структури**: їх дорого виправляти потім, бо вони змінюють розкладку файлів, сигнатури чи поведінку. Це FMT-1, FMT-3, TYP-2, TYP-5, TYP-6, ASY-1, ASY-2, DAT-1, DAT-2, LOG-3 і TST-1…TST-5.
2. Коли зміна збирається й проходить тести, робимо окремий прохід по стилю: `dotnet format`, а потім перегляд diff за правилами з позначкою **[рев'ю]**, бо аналізатор їх не ловить. Прохід змінює лише оформлення, не поведінку. Найкраще його робить окремий рецензент зі свіжим поглядом (для AI-асистента — окремий агент), а не автор коду.
3. Після проходу ще раз запускаємо збірку, перевірку аналізаторів і тести.
4. Правило, яке може перевірити аналізатор, переводимо в `.editorconfig` і позначаємо **[збірка: ID]**: що перевіряє збірка, про те не мусять пам'ятати ні автор, ні рецензент.

## Зміст

1. [Файли й формат](#1-файли-й-формат-fmt)
2. [Іменування](#2-іменування-nam)
3. [Дужки, пробіли, перенесення](#3-дужки-пробіли-перенесення-lay)
4. [Порожні рядки](#4-порожні-рядки-bln)
5. [Коментарі](#5-коментарі-cmt)
6. [Змінні й створення об'єктів](#6-змінні-й-створення-обєктів-var)
7. [Аргументи](#7-аргументи-arg)
8. [Умови й локальні методи](#8-умови-й-локальні-методи-flw)
9. [Методи й властивості](#9-методи-й-властивості-mem)
10. [Лямбди](#10-лямбди-lam)
11. [Типи](#11-типи-typ)
12. [Порядок членів і регіони](#12-порядок-членів-і-регіони-ord)
13. [Razor](#13-razor-rzr)
14. [Асинхронність](#14-асинхронність-asy)
15. [Дані й час](#15-дані-й-час-dat)
16. [Логування](#16-логування-log)
17. [Тести](#17-тести-tst)
18. [Додаток: інструменти](#додаток-інструменти)

## 1. Файли й формат (FMT)

- **FMT-1.** Код, ідентифікатори, коментарі, повідомлення логів і винятків — англійською. Тексти інтерфейсу — мовою продукту.
- **FMT-2.** Відступ 4 пробіли; у JSON, YAML, XML, `.csproj`/`.props`, Razor, HTML, CSS — 2. Кодування UTF-8, переводи рядків LF. Файл закінчується останнім рядком коду, без завершального переводу рядка.
- **FMT-3.** Кожен тип (клас, record, struct, interface, enum, delegate) — в окремому файлі з назвою типу: `OrderStatus.cs`. Винятків немає: це стосується й маленьких records. Вкладені типи не використовуємо, виносимо на рівень простору імен. [рев'ю]
- **FMT-4.** Простори імен file-scoped і збігаються зі шляхом папки. [збірка: IDE0161]
- **FMT-5.** `using` над простором імен, спершу `System.*`. Implicit usings увімкнені.
- **FMT-6.** Папку чи простір імен не називаємо `System`: це ламає розв'язання `System.*`.

## 2. Іменування (NAM)

- **NAM-1.** Типи, методи, властивості — `PascalCase`. Локальні змінні й параметри — `camelCase`. Інтерфейси — `I…`.
- **NAM-2.** Поля: `public` — `PascalCase`; усі інші — `camelCase` без префікса. Константи та `static readonly` поля — `PascalCase` незалежно від доступу. [збірка: IDE1006]
- **NAM-3.** `this.` пишемо лише перед непублічними полями екземпляра: `this.orders.Add(order)`. До властивостей, методів, подій і публічних полів звертаємося без `this.`: `Name = name`, `Validate()`. [збірка: IDE0009, IDE0003]

  Обмеження аналізатора: IDE0009 не розрізняє доступ і вимагає `this.` також перед публічними полями екземпляра. Якщо таке поле з'явиться, перевірку для нього вимикаємо локально з поясненням.
- **NAM-4.** Параметри первинного конструктора:
  - якщо параметр використовується в членах класу як поле (захоплюється), його назва — `this<Name>`: `thisRepository`, `thisLogger`;
  - якщо параметр потрібен лише для ініціалізації (передається в базовий конструктор чи в ініціалізатор поля), назва звичайна, `camelCase`;
  - у позиційному `record` параметри завжди `PascalCase`, бо стають властивостями. Якщо властивості потребують перевірки чи перетворення, record робимо непозиційним з явним конструктором (TYP-5), і параметри там звичайні, `camelCase`.

  Збірка це не перевіряє. [рев'ю]

  ```csharp
  public sealed class OrderService(
      IOrderRepository thisRepository,
      TimeProvider thisTimeProvider
  ) : IOrderService
  {
      public async Task ApproveAsync(Guid id, CancellationToken cancellationToken)
      {
          Order order = await thisRepository.GetAsync(id, cancellationToken);
          order.Approve(thisTimeProvider.GetUtcNow());
      }
  }

  public sealed class OrdersApiTests(ApiFactory factory)
  {
      private readonly HttpClient client = factory.CreateClient();  //factory потрібен лише для ініціалізації
  }

  public sealed record Money(decimal Amount, string Currency);
  ```
- **NAM-5.** Асинхронні методи мають суфікс `Async`.

## 3. Дужки, пробіли, перенесення (LAY)

- **LAY-1.** Фігурні дужки завжди, навіть для однорядкового `if`. [збірка: IDE0011]
- **LAY-2.** Відкривна `{` завжди на новому рядку: типи, члени, інструкції, лямбди, ініціалізатори, Razor (`@code`, `@if`). Винятки: список аксесорів автовластивості (`{ get; set; }`) і інтерполяція рядків. Ініціалізатор в одному рядку теж розгортаємо. [рев'ю]

  ```csharp
  //так
  HttpClient client = new()
  {
      BaseAddress = baseUri,
  };

  //не так
  HttpClient client = new() { BaseAddress = baseUri };
  ```
- **LAY-3.** Між ключовим словом і `(` пробілу немає: `if(`, `else if(`, `while(`, `for(`, `foreach(`, `switch(`, `catch(`, `when(`, `using(`, `lock(`. У Razor так само: `@if(…)`, `@foreach(…)`. [рев'ю]
- **LAY-4.** У лямбдах перед `(` пробілу немає, зокрема між типом повернення й параметрами: `static bool(HealthCheckRegistration _) =>`, `int() =>`. [рев'ю]
- **LAY-5.** Якщо параметри чи аргументи розбито на кілька рядків, закривна `)` стоїть на окремому рядку з відступом початку виразу. Якщо останній аргумент — блокова лямбда, дужка закривається одразу після `}`: `});`.

  ```csharp
  public sealed class OrderService(
      IOrderRepository thisRepository,
      TimeProvider thisTimeProvider
  ) : IOrderService

  return new OrderResponse(
      Id: order.Id,
      Total: order.Total
  );
  ```
- **LAY-6.** Вираз пишемо в один рядок, навіть довгий: присвоєння, `??`, `?:`, логічні й арифметичні оператори, рядкові константи. Якщо перенесення не уникнути, після такої інструкції ставимо порожній рядок. Аргументи на окремих рядках і блокові лямбди перенесенням не вважаються, їх задають LAY-5, LAY-10, ARG-1 і LAM-1.

  ```csharp
  //так
  string connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Default") ?? FallbackConnectionString;
  DbContextOptionsBuilder<AppDbContext> options = new();

  //не так
  string connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Default")
      ?? FallbackConnectionString;
  ```
- **LAY-7.** Ланцюжок викликів не переносимо. Якщо він не вміщується в рядок, розбиваємо на змінні з явними типами, а builder-и, що змінюють самі себе, — на окремі інструкції. Короткий ланцюжок в одному рядку допустимий: `services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");`.

  ```csharp
  //так
  LoggerConfiguration loggerConfiguration = new();
  loggerConfiguration.WriteTo.Console(formatProvider: CultureInfo.InvariantCulture);
  Log.Logger = loggerConfiguration.CreateLogger();

  IQueryable<Order> activeOrders = db.Orders.Where(static o => o.IsActive);
  List<Order> orders = await activeOrders.ToListAsync(cancellationToken);

  //не так
  Log.Logger = new LoggerConfiguration()
      .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
      .CreateLogger();
  ```
- **LAY-8.** Обмеження `where`: одне обмеження, яке вміщується в рядок, пишемо в рядку оголошення. Якщо не вміщується або обмежень два й більше — кожне `where` з нового рядка з відступом. [рев'ю]

  ```csharp
  //так
  public interface IRepository<TEntity> where TEntity : class

  public sealed class Cache<TKey, TValue>
      where TKey : notnull
      where TValue : class
  {
      …
  }

  //не так
  public sealed class Cache<TKey, TValue> where TKey : notnull where TValue : class
  ```
- **LAY-9.** Список базових типів та інтерфейсів: якщо весь список вміщується на екрані, пишемо його в рядку оголошення, незалежно від кількості. Якщо ні — `:` лишається в тому ж рядку, що й оголошення (на новий рядок його не переносимо), а кожен тип іде з нового рядка з відступом. Те саме після `)` первинного конструктора. [рев'ю]

  ```csharp
  //так
  public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime

  public sealed class OrderProcessor :
      BackgroundService,
      IOrderProcessor,
      IAsyncDisposable,
      IHealthCheck
  {
      …
  }

  internal sealed class OrderRepository(
      AppDbContext thisDb,
      ILogger<OrderRepository> thisLogger
  ) :
      IOrderRepository,
      IOrderReadRepository
  {
      …
  }

  //не так
  public sealed class OrderProcessor
      : BackgroundService,
      IOrderProcessor
  ```
- **LAY-10.** Якщо рядок не вміщується на екрані, його можна скоротити, перенісши аргументи одного з викликів у ньому на нові рядки: кожен аргумент — з окремого рядка, з іменем параметра (ARG-1), закривна `)` — за LAY-5. Переносимо аргументи всього виклику, а не їх частину. Сам вираз навколо виклику (оператори, ланцюжок) лишається в рядку за LAY-6 і LAY-7. [рев'ю]

  ```csharp
  //так
  UserResponse user = await thisIdentityService.FindByCredentialsAsync(
      email: command.Email.Trim(),
      password: command.Password,
      cancellationToken: cancellationToken
  ) ?? throw new AuthenticationFailedException("Invalid email or password.");

  //не так
  UserResponse user = await thisIdentityService.FindByCredentialsAsync(command.Email.Trim(), command.Password,
      cancellationToken) ?? throw new AuthenticationFailedException("Invalid email or password.");
  ```

  Виняток: якщо в останнього виклику ланцюжка єдиний аргумент — лямбда з тілом-виразом, її переносимо на новий рядок без імені параметра (ARG-1 тут не діє), а закривна `)` стоїть на окремому рядку за LAY-5.

  ```csharp
  //так
  return joined.OrderBy(static x => x.User.CreatedAt).ThenBy(static x => x.User.Id).Select(
      static x => new UserRow(x.User.Id, x.User.Email, x.RoleId, x.User.CreatedAt)
  );

  //не так
  return joined.OrderBy(static x => x.User.CreatedAt).ThenBy(static x => x.User.Id).Select(
      selector: static x => new UserRow(x.User.Id, x.User.Email, x.RoleId, x.User.CreatedAt)
  );
  ```

## 4. Порожні рядки (BLN)

Усередині методу:

- **BLN-1.** Рядки групуємо логічно: група — одна завершена дія (реєстрація сервісів; обчислення значення разом з його використанням; middleware; запуск). Між групами — один порожній рядок, усередині групи порожніх рядків немає. Ключовий крок, з якого починається новий етап (як `builder.Build()`), відкриває наступну групу.
- **BLN-2.** Над коментарем (`//`, `///`) завжди порожній рядок. Виняток — коментар одразу після `{`.
- **BLN-3.** Після `}` порожній рядок без потреби не ставимо: закривна дужка вже відокремлює блок.

  ```csharp
  //так
  WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
  builder.Services.AddSingleton(TimeProvider.System);
  builder.Services.AddProblemDetails();

  Assembly assembly = Assembly.GetExecutingAssembly();
  AssemblyInformationalVersionAttribute? versionAttribute = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
  AppVersion version = new(versionAttribute?.InformationalVersion ?? "unknown");
  builder.Services.AddSingleton(version);

  WebApplication app = builder.Build();
  if(args.Contains("--migrate"))
  {
      //Applies migrations and exits; used by the deployment job.
      await app.Services.MigrateDatabaseAsync();
      return 0;
  }
  app.UseExceptionHandler();
  app.UseStatusCodePages();

  await app.RunAsync();
  return 0;

  //не так: рядки однієї дії розірвані
  RouteGroupBuilder group = app.MapGroup("/api/orders");

  group.MapGet("/", GetOrders);

  return app;
  ```

У типі:

- **BLN-4.** Члени ділимо на групи за видом (ORD-1): константи, поля, властивості, конструктори, методи, extension-методи, оператори. Між членами однієї групи порожніх рядків немає (крім BLN-5), між групами й між регіонами — один порожній рядок.

  ```csharp
  //так
  private readonly HttpClient client = factory.CreateClient();

  public Task<Order?> GetAsync(Guid id, CancellationToken cancellationToken)
  {
      …
  }
  public Task SaveAsync(Order order, CancellationToken cancellationToken)
  {
      …
  }

  //не так
  public Task<Order?> GetAsync(Guid id, CancellationToken cancellationToken)
  {
      …
  }

  public Task SaveAsync(Order order, CancellationToken cancellationToken)
  {
      …
  }
  ```
- **BLN-5.** Якщо елемент (тип чи член типу, зокрема в `@code` Razor) має атрибути, над першим атрибутом ставимо порожній рядок, навіть усередині однієї групи BLN-4. Це стосується й атрибутів у рядку оголошення (`[Parameter] public …`). Винятки, як у BLN-2 та ORD-3: елемент іде одразу після `{` або `#region`. Атрибути параметрів і лямбд правило не зачіпає. [рев'ю]

  ```csharp
  //так
  private readonly HttpClient client = factory.CreateClient();

  [Fact]
  public async Task GetOrder_ReturnsOrder()
  {
      …
  }

  [Fact]
  public async Task GetOrder_ReturnsNotFound_WhenIdIsUnknown()
  {
      …
  }

  //не так
  [Fact]
  public async Task GetOrder_ReturnsOrder()
  {
      …
  }
  [Fact]
  public async Task GetOrder_ReturnsNotFound_WhenIdIsUnknown()
  {
      …
  }
  ```

## 5. Коментарі (CMT)

- **CMT-1.** Коментар пишемо лише для неочевидного: чому зроблено саме так, обхід обмеження, прихована залежність. Що робить код, видно з назв. Це стосується й конфігурації (`.csproj`, Dockerfile, compose, nginx).
- **CMT-2.** Коментар до типу чи члена типу пишемо XML-документацією, а не `//`. Якщо елемент можна описати (що це чи що робить), пишемо `<summary>`, а пояснення «чому» — у `<remarks>`. Якщо описувати нічого, крім неочевидного рішення, достатньо `<remarks>`. `//` лишається для коментарів усередині тіл і в конфігураційних файлах. Документацію всім членам підряд не додаємо: діє CMT-1. [рев'ю]

  ```csharp
  //так
  /// <summary>Half-open UTC interval [Start, End) with minute precision.</summary>
  /// <remarks>Intervals that only touch do not overlap.</remarks>
  public sealed record TimeInterval

  /// <remarks>Named ScienceProgram so it does not clash with the host's top-level Program class.</remarks>
  public sealed class ScienceProgram(…)

  //не так
  //Half-open [Start, End): intervals that only touch do not overlap.
  public sealed record TimeInterval
  ```
- **CMT-3.** Після `//` пробілу немає: `//Liveness: …`, `return 0; //exit code`. Після `///` пробіл є: `/// <summary>…</summary>`.

## 6. Змінні й створення об'єктів (VAR)

- **VAR-1.** Тип змінної пишемо явно. `var` допустимий лише для: (1) анонімного типу; (2) виразу з приведенням (`(T)x`, `x as T`); (3) дуже складного типу з багатьма вкладеними параметрами-типами — тут перевірку вимикаємо локально з поясненням. [збірка: IDE0008]

  Обмеження аналізатора: для вбудованих типів (`string`, `int`, `decimal`…) він вимагає явний тип навіть із приведенням, тож пишемо `decimal total = (decimal)value;`. А `new T()` і фабрики на кшталт `T.Parse(…)` він вважає очевидними й `var` там не ловить — тип усе одно пишемо явно. [рев'ю]

  ```csharp
  //так
  Order order = await repository.GetAsync(orderId, cancellationToken);
  var row = new { order.Id, order.Status };  //анонімний тип
  var invoice = (Invoice)entry.Entity;       //приведення типу
  var customer = entity as Customer;         //приведення типу

  #pragma warning disable IDE0008 //Complex nested generic type.
  var lookup = orders.GroupBy(static o => o.CustomerId).ToDictionary(static g => g.Key, static g => g.ToLookup(static o => o.Status));
  #pragma warning restore IDE0008

  //не так
  var order = await repository.GetAsync(orderId, cancellationToken);
  var price = new Money(Amount: 10m, Currency: "UAH");  //аналізатор пропустить, але це порушення
  ```
- **VAR-2.** Коли тип уже написаний зліва (змінна, поле, властивість), праворуч — скорочений `new(…)`. Коли типу зліва немає (аргумент, `return`, `throw`), пишемо `new Type(…)`. [збірка: IDE0090]

  ```csharp
  //так
  Money price = new(Amount: 10m, Currency: "UAH");

  //не так
  Money price = new Money(Amount: 10m, Currency: "UAH");
  ```
- **VAR-3.** Колекції створюємо через collection expressions: `private readonly List<Order> orders = [];`, `[a, b]`. [збірка: IDE0028, IDE0300, IDE0301, IDE0303]

## 7. Аргументи (ARG)

- **ARG-1.** Якщо аргументи виклику стоять на нових рядках, кожен пишемо з іменем параметра. Стосується методів, конструкторів і `new(…)`. Виняток — єдиний аргумент-лямбда за LAY-10.

  ```csharp
  //так
  Order? order = await client.GetFromJsonAsync<Order>(
      requestUri: new Uri("/api/orders/1", UriKind.Relative),
      cancellationToken: cancellationToken
  );

  //не так
  Order? order = await client.GetFromJsonAsync<Order>(
      new Uri("/api/orders/1", UriKind.Relative),
      cancellationToken
  );
  ```
- **ARG-2.** Константний аргумент (`true`, `false`, `null`, число, рядок), зміст якого незрозумілий без підказки, пишемо з іменем параметра навіть в одному рядку: `new RetryPolicy(MaxAttempts: 3, DelaySeconds: 5)`, `CreateUser(name, isAdmin: false)`. Якщо зміст очевидний з методу чи типу, ім'я не потрібне: `new Uri("/api/orders", UriKind.Relative)`, `MapGroup("/api/orders")`, `new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)`.

## 8. Умови й локальні методи (FLW)

- **FLW-1.** Умова в `if`, `else if`, `while`, `for`, `foreach`, `switch`, `when` має бути простою: одна перевірка або один виклик. Складний вираз (кілька умов через `&&`/`||`, заперечення складеної умови, обчислення, LINQ-ланцюжок у `foreach`) виносимо в локальний метод з назвою, що пояснює сенс. Локальний метод оголошуємо в кінці основного методу через порожній рядок; якщо він нічого не захоплює — `static`.

  ```csharp
  //так
  public void Ship(Order order)
  {
      if(!CanShip(order))
      {
          throw new OrderNotReadyException(order.Id);
      }
      order.MarkShipped();

      static bool CanShip(Order order)
      {
          return order.Status == OrderStatus.Approved && order.Items.Count > 0 && order.PaidAt is not null;
      }
  }

  //не так
  if(order.Status == OrderStatus.Approved && order.Items.Count > 0 && order.PaidAt is not null)
  {
      …
  }
  ```
- **FLW-2.** Локальні методи пишемо лише тоді, коли вони потрібні: для FLW-1 або коли фрагмент використовується тільки в цьому методі й без окремої назви метод читається гірше. Простий вираз чи одноразовий рядок не виносимо.
- **FLW-3.** Тернарний оператор `?:` — лише для простого вибору між двома значеннями. Умова проста за FLW-1, а кожна гілка — одне значення, змінна, властивість чи один виклик без вкладених викликів в аргументах. Вкладені тернарні оператори заборонені, зокрема в Razor-розмітці. Складний вибір пишемо через `if`/`else`, `switch`-вираз або виносимо в локальний метод (FLW-1). [рев'ю]

  ```csharp
  //так
  string label = order.IsPaid ? "Оплачено" : "Очікує оплати";
  return user is null ? null : ToResponse(user);

  string status = order.Status switch
  {
      OrderStatus.Completed => "Завершено",
      OrderStatus.Failed => "Помилка",
      _ => "У роботі",
  };

  //не так
  string status = order.Status == OrderStatus.Completed ? "Завершено" : order.Status == OrderStatus.Failed ? "Помилка" : "У роботі";
  decimal price = order.IsPaid && order.Items.Count > 0 ? order.Items.Sum(static i => i.Price * i.Quantity) : CalculateEstimate(order, GetRate(order.Currency));
  ```

## 9. Методи й властивості (MEM)

- **MEM-1.** Методи, конструктори, оператори й локальні функції мають блокове тіло `{ }`, навіть з одного рядка. [збірка: IDE0021–IDE0024, IDE0061]

  ```csharp
  //так
  public override string ToString()
  {
      return this.name;
  }

  //не так
  public override string ToString() => this.name;
  ```
- **MEM-2.** Автовластивість — в одному рядку: `public string Name { get; set; }`.
- **MEM-3.** Тіло-вираз на рівні властивості чи індексатора (`public decimal Total => …;`) не пишемо, завжди список аксесорів. [збірка: IDE0025, IDE0026]
- **MEM-4.** Простий `get` може бути виразом: `get => this.grams / GramsPerKilogram;`. `set` та `init` завжди мають блокове тіло. [рев'ю]

  ```csharp
  //так
  public decimal Kilograms
  {
      get => this.grams / GramsPerKilogram;
  }

  public string Title
  {
      get => this.title;
      set
      {
          this.title = value.Trim();
      }
  }

  //не так
  public decimal Kilograms => this.grams / GramsPerKilogram;
  public string Title
  {
      get => this.title;
      set => this.title = value.Trim();
  }
  ```

## 10. Лямбди (LAM)

- **LAM-1.** Форма лямбди залежить від кількості параметрів і місця: [рев'ю]

  | Випадок | Типи параметрів і тип повернення | Тіло | Розташування |
  |---|---|---|---|
  | 1 параметр, аргумент методу | не пишемо | вираз — лише простий і не void, інакше `{ }` | у рядку виклику |
  | 0 параметрів, аргумент методу | пишемо: `int() => …` | вираз — лише простий і не void, інакше `{ }` | у рядку виклику |
  | 2+ параметрів, аргумент методу | пишемо: `void(IServiceProvider services, HttpClient client) => …` | завжди `{ }` | з нового рядка, як іменований аргумент |
  | присвоюється змінній, полю чи властивості | пишемо завжди, навіть для 1 параметра | завжди `{ }` | — |

  Простий вираз — одна коротка дія в один рядок, без `await` в аргументах і без ланцюжків. Void-лямбди (як `Action<T>`-конфігуратори `AddX(options => …)`) завжди мають блокове тіло.

  Виняток — лямбди в запитах до БД (`IQueryable`, `Expression<…>`): дерево виразів не допускає блокового тіла, тому тіло завжди вираз, будь-якої складності, а типи параметрів і тип повернення не пишемо (результатом часто є анонімний тип). Лямбда з 2+ параметрами (`Join`, `GroupJoin`, `SelectMany`) іде з нового рядка як іменований аргумент. LAM-2 діє як завжди.

  ```csharp
  //запит до БД
  IQueryable<OrderRow> rows = db.Orders.Join(
      inner: db.Customers,
      outerKeySelector: static o => o.CustomerId,
      innerKeySelector: static c => c.Id,
      resultSelector: static (o, c) => new OrderRow(o.Id, c.Name, o.CreatedAt)
  );
  ```

  ```csharp
  //1 параметр
  services.AddSingleton(static _ => TimeProvider.System);
  app.MapScalarApiReference(static options =>
  {
      options.WithTitle("Orders API");
  });

  //0 параметрів
  Task<int> countTask = Task.Run(static int() => CountPendingOrders());

  //2+ параметрів
  services.AddHttpClient(
      name: "orders",
      configureClient: static void(IServiceProvider services, HttpClient client) =>
      {
          client.BaseAddress = services.GetRequiredService<ApiOptions>().BaseUri;
      }
  );
  RouteHandlerBuilder getOrder = group.MapGet(
      pattern: "/{id:guid}",
      handler: static async Task<Results<Ok<OrderResponse>, NotFound>>(Guid id, IOrderService service, CancellationToken cancellationToken) =>
      {
          OrderResponse? order = await service.GetAsync(id, cancellationToken);
          if(order is null)
          {
              return TypedResults.NotFound();
          }
          return TypedResults.Ok(order);
      }
  );

  //присвоєння
  HealthCheckOptions liveOptions = new()
  {
      Predicate = static bool(HealthCheckRegistration _) =>
      {
          return false;
      },
  };

  //не так
  Predicate = _ => false                                                  //присвоєння: потрібна повна форма
  app.MapScalarApiReference(options => options.WithTitle("Orders API"));  //void-лямбда з тілом-виразом
  services.AddHttpClient("orders", (services, client) => { … });          //2 параметри без типів і без імені аргументу
  ```
- **LAM-2.** Лямбда, яка нічого не захоплює (локальні змінні, параметри, `this`, поля екземпляра), позначається `static`. Константи й статичні члени використовувати можна. Компілятор забороняє захоплення в `static`-лямбді, але пропущений `static` не ловить. [рев'ю]
- **LAM-3.** LINQ пишемо лише викликами методів (`Where`, `Select`, `OrderBy`…), синтаксис запитів (`from … in … select …`) не використовуємо. `Join`, `GroupJoin` і `SelectMany` у запитах до БД пишемо за винятком для `IQueryable` з LAM-1. [рев'ю]

  ```csharp
  //так
  IQueryable<Order> paidOrders = db.Orders.Where(static o => o.IsPaid).OrderBy(static o => o.CreatedAt);

  //не так
  IQueryable<Order> paidOrders = from o in db.Orders
                                 where o.IsPaid
                                 orderby o.CreatedAt
                                 select o;
  ```

## 11. Типи (TYP)

- **TYP-1.** Класи за замовчуванням `sealed`. [збірка: CA1852 — лише для `internal`; `public` — рев'ю]
- **TYP-2.** Видимість мінімальна: реалізації `internal`, назовні виставляються інтерфейси й extension-методи реєстрації.
- **TYP-3.** Модифікатор доступу пишемо завжди, зокрема для членів інтерфейсу. [збірка: IDE0040]
- **TYP-4.** Члени інтерфейсу мають усі модифікатори явно: `public abstract` для члена без реалізації, `virtual` — з реалізацією за замовчуванням, `static abstract`/`static virtual` — для статичного, `sealed` — для закритого. [рев'ю, крім доступу]

  ```csharp
  //так
  public interface IOrderRepository
  {
      public abstract Task<Order?> GetAsync(Guid id, CancellationToken cancellationToken);
  }

  //не так
  public interface IOrderRepository
  {
      Task<Order?> GetAsync(Guid id, CancellationToken cancellationToken);
  }
  ```
- **TYP-5.** Конструктор пишемо як primary constructor скрізь, де це можливо: залежності, ініціалізація полів і властивостей, виклик базового конструктора. Перевірку аргументів виносимо в статичний метод, який викликає ініціалізатор. Звичайний конструктор — лише коли primary неможливий: потрібно кілька конструкторів з різною логікою або ініціалізацію не виразити ініціалізаторами. [збірка: IDE0290 ловить лише конструктори, що просто присвоюють параметри; решта — рев'ю]

  ```csharp
  //так
  public sealed class DomainException(string code, string message) : Exception(message)
  {
      public string Code { get; } = code;
  }

  public sealed class Customer(string name)
  {
      #region Static
      private static string RequireName(string name)
      {
          if(string.IsNullOrWhiteSpace(name))
          {
              throw new DomainException("customer_name_required", "Customer name is required.");
          }
          return name.Trim();
      }
      #endregion

      #region Instance
      public string Name { get; private set; } = RequireName(name);
      #endregion
  }

  //не так
  public sealed class DomainException : Exception
  {
      public string Code { get; }

      public DomainException(string code, string message) : base(message)
      {
          Code = code;
      }
  }
  ```

  Виняток — `record`, властивості якого перевіряються чи перетворюються. Параметр позиційного record, для якого немає однойменної властивості, компілятор перетворює на ще одну публічну властивість: вона дублює дані, обходить перевірку, потрапляє в рівність, `Deconstruct`, `with` і серіалізацію. Тому позиційний record — лише коли параметри стають властивостями без змін, а інакше record непозиційний з явним конструктором. [рев'ю]

  ```csharp
  //так
  public sealed record Money(decimal Amount, string Currency);

  public sealed record Percentage
  {
      public decimal Value { get; }

      public Percentage(decimal value)
      {
          Value = RequireRange(value);
      }
  }

  //не так: параметр маскує однойменну властивість, а з малої літери став би другою властивістю
  public sealed record Percentage(decimal Value)
  {
      public decimal Value { get; } = RequireRange(Value);
  }
  ```
- **TYP-6.** DTO, запити, відповіді та value objects — `sealed record`.
- **TYP-7.** Nullable увімкнено. `!` допустимий лише в тестах після перевірки на `null`.
- **TYP-8.** До успадкованого члена, який у класі не перевизначено, звертаємося через `base.`: `base.StateHasChanged()`, `base.Database`. До перевизначеного (`override`) — без префікса; `base.` для нього лише для виклику батьківської реалізації всередині перевизначення. [рев'ю]

  ```csharp
  //так
  public override async ValueTask DisposeAsync()
  {
      await base.DisposeAsync();
      await this.container.DisposeAsync();
  }

  private async Task RefreshAsync()
  {
      this.order = await Api.GetOrderAsync(OrderId);
      await base.InvokeAsync(base.StateHasChanged);
  }

  //не так
  await InvokeAsync(StateHasChanged);
  ```

## 12. Порядок членів і регіони (ORD)

- **ORD-1.** Члени впорядковуємо за трьома ключами по черзі. Статичні члени — за тими ж правилами. [рев'ю]
  1. **Вид:** константи → поля → властивості → конструктори → методи → extension-методи (`this T x`) → оператори → блоки `extension(T x) { … }`.
     - Властивості: автовластивості → напівавтоматичні (з `field`) → звичайні → індексатори.
     - Оператори: `implicit` (у наш тип → з нашого) → `explicit` (у наш тип → з нашого) → унарні → арифметичні → логічні (порівняння, рівність) → побітові.
  2. **Доступ:** `private` → `private protected` → `protected` → `internal` → `protected internal` → `public`.
  3. **Модифікатори:** `abstract` → `virtual` → решта (зокрема `override`); `readonly` → без `readonly`.
- **ORD-2.** Члени розкладаємо по регіонах у такому порядку. Порожні регіони не створюємо. Порядок ORD-1 діє всередині кожного регіону. [рев'ю]
  1. `Static` — статичні члени, зокрема константи. У статичному класі не робимо.
  2. `Instance` — нестатичні члени. Якщо інших регіонів немає, не робимо.
  3. `Base` — перевизначення (`override`) членів базового класу.
  4. `<Назва інтерфейсу>` — реалізація інтерфейсу, по регіону на інтерфейс у порядку списку базових типів. Назва як у списку: `IOrderRepository`, `IRequestHandler<GetOrderQuery, OrderResponse>`.
  5. `Types` — вкладені типи (на випадок винятку з FMT-3).
  6. Особливі регіони з власною назвою (наприклад, `Extern`) — у самому кінці.
- **ORD-3.** Після `#region` і перед `#endregion` порожніх рядків немає. `#endregion` без назви.

  ```csharp
  internal sealed partial class OrderRepository(
      AppDbContext thisDb,
      ILogger<OrderRepository> thisLogger
  ) : IOrderRepository
  {
      #region Static
      private const int MaxPageSize = 100;

      [LoggerMessage(Level = LogLevel.Warning, Message = "Order {OrderId} not found")]
      private static partial void LogOrderNotFound(ILogger logger, Guid orderId);
      #endregion

      #region IOrderRepository
      public async Task<Order?> GetAsync(Guid id, CancellationToken cancellationToken)
      {
          …
      }
      #endregion
  }

  public readonly struct Weight(decimal grams)
  {
      #region Static
      private const decimal GramsPerKilogram = 1000m;

      public static implicit operator Weight(decimal grams)
      {
          …
      }
      public static explicit operator decimal(Weight weight)
      {
          …
      }
      public static Weight operator +(Weight left, Weight right)
      {
          …
      }
      public static bool operator >(Weight left, Weight right)
      {
          …
      }
      #endregion

      #region Instance
      private readonly decimal grams = grams;

      public decimal Kilograms
      {
          get => this.grams / GramsPerKilogram;
      }
      #endregion

      #region Base
      public override string ToString()
      {
          …
      }
      #endregion
  }
  ```

## 13. Razor (RZR)

- **RZR-1.** Регіонів у Razor немає. Код ділимо на блоки `@code` без назв, розділені порожнім рядком: [рев'ю]
  1. параметри (`[Parameter]`, `[CascadingParameter]`) і перевизначені методи `ComponentBase` (`OnInitializedAsync`, `OnParametersSetAsync`, `ShouldRender`…);
  2. решта коду: поля, власні методи.

  Якщо один із блоків порожній, лишається один `@code`. Усередині блоку діє ORD-1.

  ```razor
  @code
  {
      [Parameter, EditorRequired] public Guid OrderId { get; set; }

      protected override Task OnParametersSetAsync()
      {
          return LoadAsync();
      }
  }

  @code
  {
      private OrderResponse? order;

      private async Task LoadAsync()
      {
          …
      }
  }
  ```
- **RZR-2.** Компонент, який повторюється, виносимо в окремий `.razor` з `[Parameter]`.
- **RZR-3.** Помилки запитів показуємо користувачу, а не ковтаємо.
- **RZR-4.** Значення параметрів компонентів і атрибутів у розмітці, які є C#-виразом, пишемо через `@` і без лапок: простий вираз (змінна, властивість, ланцюжок через `.`, група методів, `true`, `typeof(…)`) — `Name=@value`, решта (лямбди, оператори, інтерполяція, виклики з кількома аргументами) — `Name=@(…)`. Це стосується й директивних атрибутів: `@bind`, `@bind-Value`, `@onclick`, `@key`. Рядкові літерали (`Title="Замовлення"`, `class="…"`), значення, де `@`-вираз змішано з текстом (`class="size-2 @(…)"`), і `Context="…"`, який задає ім'я змінної, пишемо в лапках. [рев'ю]

  ```razor
  @* так *@
  <EditForm Model=@this.form OnValidSubmit=@SubmitAsync class="space-y-4">
      <InputText id="email" @bind-Value=@this.form.Email />
      <ValidationMessage For=@(() => this.form.Email) />
  </EditForm>
  <OrderRow @key=@order.Id Order=@order IsSelected=@(order.Id == this.selectedId) Title="Замовлення" />

  @* не так *@
  <EditForm Model="this.form" OnValidSubmit="@SubmitAsync">
      <InputText @bind-Value="@this.form.Email" />
      <ValidationMessage For="() => this.form.Email" />
  </EditForm>
  <OrderRow Order="order" IsSelected="@(order.Id == this.selectedId)" Title=@("Замовлення") />
  ```

## 14. Асинхронність (ASY)

- **ASY-1.** Усі операції вводу-виводу асинхронні. `.Result` і `.Wait()` заборонені.
- **ASY-2.** `CancellationToken cancellationToken` — останній параметр асинхронного методу. Токен передаємо далі в усі виклики.
- **ASY-3.** `ConfigureAwait(false)` не пишемо. [збірка: CA2007 вимкнено]

## 15. Дані й час (DAT)

- **DAT-1.** Гроші, вага та інші точні величини — лише `decimal`.
- **DAT-2.** Час завжди в UTC. Поточний час беремо з `TimeProvider`, а не з `DateTime.Now`/`UtcNow`, щоб підмінювати в тестах.
- **DAT-3.** Форматування й парсинг чисел і дат — з `CultureInfo.InvariantCulture`. [збірка: CA1305]
- **DAT-4.** URI передаємо як `Uri`, а не `string`: `new Uri("/api/orders", UriKind.Relative)`. [збірка: CA2234]

## 16. Логування (LOG)

- **LOG-1.** Логуємо через `ILogger<T>` і методи з `[LoggerMessage]`. [збірка: CA1848]
- **LOG-2.** Повідомлення — шаблон із плейсхолдерами `{Name}`, без інтерполяції.
- **LOG-3.** Паролі, токени, рядки підключення та вміст файлів не логуємо.

## 17. Тести (TST)

- **TST-1.** Назва тесту описує поведінку в PascalCase. Різні логічні частини назви розділяємо `_`, слова всередині частини підкреслення не розділяє. Порядок частин: метод, який тестуємо (якщо тест стосується конкретного методу), далі що відбувається, далі за потреби умова чи контекст (`When…`, `Outside…`). Відсутні частини не додаємо. [рев'ю]

  ```csharp
  //так
  public void Ship_Throws_WhenOrderIsNotPaid()
  public void Ship_MarksOrderAsShipped()
  public void CalculateTotal_IncludesDiscount_WhenCustomerIsRegular()

  //тест endpoint чи сценарію, а не конкретного методу
  public async Task HealthIsHealthy_WhenDatabaseIsReachable()

  //не так
  public void Ship_throws_when_order_is_not_paid()
  public void ShipThrowsWhenOrderIsNotPaid()
  public void Ship_Throws_When_Order_Is_Not_Paid()
  ```
- **TST-2.** Структура Arrange / Act / Assert. Кожна секція починається з коментаря `//Arrange`, `//Act`, `//Assert`; перед коментарем порожній рядок (крім першого після `{`). Якщо секції немає, коментар не пишемо.
- **TST-3.** Значення для перевірки отримуємо в `Act`, а не всередині перевірки.

  ```csharp
  [Fact]
  public async Task HealthIsHealthy_WhenDatabaseIsReachable()
  {
      //Act
      HttpResponseMessage response = await this.client.GetAsync(new Uri("/health", UriKind.Relative), cancellationToken);
      string body = await response.Content.ReadAsStringAsync(cancellationToken);

      //Assert
      response.StatusCode.Should().Be(HttpStatusCode.OK);
      body.Should().Be("Healthy");
  }
  ```

  Те саме в TUnit. Assertions асинхронні, тому кожен `Assert.That` очікуємо через `await`: без нього перевірка не виконується, і тест проходить завжди. `CancellationToken` TUnit передає параметром тесту.

  ```csharp
  //так
  [Test]
  public async Task HealthIsHealthy_WhenDatabaseIsReachable(CancellationToken cancellationToken)
  {
      //Act
      HttpResponseMessage response = await this.client.GetAsync(new Uri("/health", UriKind.Relative), cancellationToken);
      string body = await response.Content.ReadAsStringAsync(cancellationToken);

      //Assert
      await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
      await Assert.That(body).IsEqualTo("Healthy");
  }

  //не так
  Assert.That(body).IsEqualTo("Healthy");
  await Assert.That(await response.Content.ReadAsStringAsync(cancellationToken)).IsEqualTo("Healthy");
  ```
- **TST-4.** Unit-тести не звертаються до БД і мережі. Залежності замінюємо вручну написаними stub-класами в папці `Fakes/` тестового проєкту.
- **TST-5.** Інтеграційні тести працюють зі справжньою БД у контейнері, не залежать від порядку виконання й створюють власні дані. Поведінку, що залежить від БД (транзакції, блокування, обмеження, конкурентні запити), перевіряємо лише ними. In-memory провайдери БД не використовуємо.

## Додаток: інструменти

### Налаштування `.editorconfig`

| Правило | Налаштування |
|---|---|
| FMT-2 | `indent_size`, `end_of_line = lf`, `insert_final_newline = false` |
| FMT-4 | `csharp_style_namespace_declarations = file_scoped` |
| NAM-2 | `dotnet_naming_rule.*`: константи й `static readonly` — `PascalCase` (оголошені першими, тож мають пріоритет), `public` поля — `PascalCase`, решта полів — `camelCase`; IDE1006 — warning |
| NAM-3 | `dotnet_style_qualification_for_field = true`, `dotnet_style_qualification_for_property/method/event = false`, IDE0009 й IDE0003 — warning |
| LAY-1 | `csharp_prefer_braces = true`, IDE0011 — warning |
| LAY-3 | `csharp_space_after_keywords_in_control_flow_statements = false` |
| VAR-1 | `csharp_style_var_for_built_in_types = false`, `csharp_style_var_when_type_is_apparent = true`, `csharp_style_var_elsewhere = false`, IDE0008 — warning |
| VAR-2 | `csharp_style_implicit_object_creation_when_type_is_apparent = true`, IDE0090 — warning |
| VAR-3 | `dotnet_style_prefer_collection_expression = when_types_exactly_match`, IDE0028, IDE0300, IDE0301, IDE0303 — warning; IDE0305 — none, бо `[.. query]` замість `.ToList()` читається гірше |
| MEM-1 | `csharp_style_expression_bodied_methods/constructors/operators/local_functions = false`, IDE0021–IDE0024, IDE0061 — warning |
| MEM-3 | `csharp_style_expression_bodied_properties/indexers = false`, IDE0025, IDE0026 — warning |
| TYP-1 | CA1852 — warning (лише `internal` типи) |
| TYP-3 | `dotnet_style_require_accessibility_modifiers = always`, IDE0040 — warning |
| TYP-5 | `csharp_style_prefer_primary_constructors = true`, IDE0290 — warning |
| ASY-3 | CA2007 — none |
| — | IDE0055 (форматування) — none, див. нижче |

### Команди

```powershell
dotnet format style <рішення> --verify-no-changes       # перевірка стилю
dotnet format analyzers <рішення> --verify-no-changes   # перевірка аналізаторів
dotnet format style <рішення>                           # автовиправлення
dotnet format analyzers <рішення>
```

### Обмеження

- `dotnet format` без підкоманди та `dotnet format whitespace` не запускаємо: форматер Roslyn вимагає пробіл у `bool (T x) =>` і повертає його всупереч LAY-4. З тієї ж причини IDE0055 вимкнено, а пробіли й відступи перевіряє рев'ю.
- IDE0320 (пропущений `static` у лямбді) не спрацьовує під час збірки, тож LAM-2 — на рев'ю.
- IDE0027 (тіло аксесора) не розрізняє `get` і `set`, тож MEM-4 — на рев'ю.
- Нові файли від `dotnet new` і `dotnet ef migrations add` створюються із завершальним переводом рядка — прибираємо вручну.