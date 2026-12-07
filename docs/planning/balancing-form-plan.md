# Форма балансировки производства и создание плана

Статус: план (не реализовано)
Дата: 2026-12-07
Контекст: раздел «Планы», пример — `2026-12-03 Сводный план производства(1).xlsx`

---

## 1. Цель

Дать планировщику один экран, на котором он:

1. Видит неотгруженные комплектации за выбранный период отгрузки.
2. Видит потребность по деталям с учётом склада и уже отгруженного.
3. Вручную вводит количество в план по каждой строке «комплектация + деталь».
4. Сразу видит трудоёмкость по бригадам/переделам и загрузку относительно доступного фонда времени.
5. Одним действием сохраняет результат в производственный план (черновик), пригодный для дальнейшего плана бригад.

Балансировка остаётся ручной: система считает данные и подсказывает, но решение принимает пользователь.

---

## 2. Что уже есть в системе

| Компонент | Что используем |
|---|---|
| `Complectation`, `Position`, `PositionShipment`, `ShippingTransaction` | Потребность, даты отгрузки, остаток к отгрузке |
| `WarehouseItem.AvailableQuantity` | Наличие на складе |
| `PartOperation` | Нормы по операциям, бригада, тип операции |
| `OperationType.OperationGroup` | Переделы (группы операций) |
| `Brigade` | Бригады |
| `Assembly`, `AssemblyComponent` | Сборочная единица, в которую входит деталь |
| `ProductionPlan`, `ProductionPlanItem`, `PlannedOperation` | Сохранение плана и данных для плана бригад |
| `ComplectationsController.ReportByDates` | Готовая логика сводной таблицы и дефицита |
| `ProductionPlans/Consolidated` | Пример таблицы «деталь × бригада» с нормой/планом/фактом |

Важно: в `PartOperation` уже есть `BrigadeId`, `OperationTypeId`, `PlannedLaborHours` и `IsActive`. Этого достаточно, чтобы построить нормы по бригадам и переделам.

---

## 3. Предлагаемый пользовательский сценарий

1. Пользователь открывает «Планы» → кнопка **«Балансировка»** (или пункт меню «Балансировка»).
2. Задаёт:
   - период плана (начало/конец);
   - период отгрузки (диапазон дат);
   - комплектации (все или несколько; только не отгруженные полностью);
   - разделы (все или несколько);
   - при необходимости — переделы/бригады для отображения колонок;
   - галочку «Только дефицитные позиции».
3. Нажимает «Применить» — таблица пересчитывается без перезагрузки страницы (AJAX).
4. Вводит количество в колонке «Кол-во в план». Сразу пересчитываются:
   - выработка по строке;
   - итоги по каждой бригаде/переделу;
   - загрузка и отклонение от фонда;
   - общий итог по плану.
5. При необходимости пользуется быстрыми действиями:
   - «Заполнить по дефициту»;
   - «Заполнить по потребности»;
   - «Очистить»;
   - «Копировать значение вниз» (по видимым строкам).
6. Нажимает «Создать план» → подтверждение → создаётся черновик `ProductionPlan` с позициями и плановыми операциями.
7. Открывается карточка плана (существующий `ProductionPlans/Details`), где план можно утвердить и запустить.

---

## 4. Макет экрана

```
┌──────────────────────────────────────────────────────────────────────────────┐
│ 📊 Балансировка производства                                                  │
├──────────────────────────────────────────────────────────────────────────────┤
│ Период плана: [01.12.2026] – [07.12.2026]   Отгрузка: [01.12] – [14.12]     │
│ Комплектации: [Все (12) ▼]  Разделы: [Все (8) ▼]  Переделы: [Все ▼]         │
│ [x] Только дефицитные позиции                         [Применить] [Сбросить]  │
├──────────────────────────────────────────────────────────────────────────────┤
│ [Заполнить по дефициту] [Заполнить по потребности] [Очистить]  [Создать план]│
│                                                                              │
│ ┌─────────────┬────────┬──────────┬─────────┬──────────┬────────┬─────────┐  │
│ │ План произв.│        │ Передел 1│         │ Передел 2│        │  Итого  │  │
│ │             │        │ Фонд  План  Откл. │ Фонд План Откл. │         │  │
│ │ № компл.    │ Дата   │ Сб.ед.   │ Деталь  │ Потребн. │ Кол-во │ Норма   │  │
│ │             │        │          │         │          │ в план │ мин/шт  │  │
│ │             │        │          │         │          │        │ [Бр1] [Бр2] ... │
│ ├─────────────┼────────┼──────────┼─────────┼──────────┼────────┼─────────┤  │
│ │ 001         │ 03.12  │ Изделие  │ Стойка  │ 100      │ [ 100 ]│ 12.5    │  │
│ │ 001         │ 03.12  │ Изделие  │ Полка   │ 50       │ [  50 ]│ 5.5     │  │
│ │ 002         │ 05.12  │ Рама     │ Стойка  │ 40       │ [   0 ]│ 12.5    │  │
│ └─────────────┴────────┴──────────┴─────────┴──────────┴────────┴─────────┘  │
│ Итого: кол-во 150 · выработка 1 234 мин · фонд 9 600 мин · загрузка 12.8%   │
└──────────────────────────────────────────────────────────────────────────────┘
```

Особенности:

- Шапка таблицы **липкая** (sticky), первые 4 колонки тоже sticky.
- Горизонтальная прокрутка для широкой таблицы.
- Строка итогов внизу таблицы и/или под шапкой — как в Excel.
- Отрицательное отклонение (перегрузка) — красным, близко к фонду — жёлтым, есть запас — зелёным.
- Для деталей без норм — «—» и подсказка «нет технологического маршрута».
- Для строк с дефицитом — бейдж «дефицит N».

---

## 5. Фильтры и правила отбора

### 5.1 Период плана

Отдельные поля `planPeriodStart` / `planPeriodEnd`. Используются:

- при создании `ProductionPlan`;
- для расчёта фонда времени (рабочие дни периода);
- для проверки пересечения с другими активными планами.

По умолчанию — текущая неделя (как в существующем `ProductionPlans/Create`).

### 5.2 Период отгрузки

`shippingFrom` / `shippingTo` (включительно) по `Complectation.ShippingDate`.

Если не задан — все даты.

### 5.3 Комплектации

- Список: только `Status != FullyShipped`, `!IsIgnored`; `Archived` тоже исключать (подтвердить).
- Мультивыбор: «все» или несколько.
- В списке показывать: номер, дату отгрузки, заказчика, статус.
- Поиск по номеру/заказчику.
- Кнопки «Выбрать все» / «Снять все».
- Если комплектация частично отгружена — берём остаток по каждой позиции:
  `remaining = Position.Quantity - Σ ShippingTransaction.Quantity по PositionId`.

### 5.4 Разделы

Мультивыбор по `Part.Chapter`. По умолчанию все. В списке — только разделы, встречающиеся в выбранных комплектациях (плюс, возможно, все).

### 5.5 Только дефицитные позиции

См. п. 6.1. Фильтр применяется к строкам таблицы.

### 5.6 Переделы/бригады (видимость колонок)

Необязательный фильтр: показывать все переделы или выбранные. На расчёт строк не влияет, только на набор колонок.

---

## 6. Строки и расчёты

### 6.1 Строка таблицы

Одна строка = **комплектация + деталь**.

Если в одной комплектации одна и та же деталь встречается в нескольких позициях — количества суммируются в одну строку.

Одна и та же деталь в разных комплектациях даёт **разные строки** (это требование пользователя).

Сортировка:

1. `ShippingDate` (по возрастанию);
2. номер комплектации (естественная сортировка, как в `Browse`);
3. название детали.

Полей строки:

| Поле | Расчёт |
|---|---|
| `ComplectationId`, `Number`, `ShippingDate` | Из комплектации |
| `PartId`, `PartName`, `ChapterId/Name` | Из детали |
| `AssemblyName` / `AssemblyPath` | Ближайшая сборка(и), в которые входит деталь; если нет — пусто |
| `RemainingQuantity` (потребность строки) | `Σ max(0, Position.Quantity - shipped)` по позициям этой детали в этой комплектации |
| `TotalDemand` (общая потребность по детали) | `Σ RemainingQuantity` по всем выбранным комплектациям |
| `WarehouseQuantity` | `WarehouseItem.AvailableQuantity` |
| `TotalDeficit` | `max(0, TotalDemand - WarehouseQuantity)` — как в сводной таблице |
| `RowDeficit` | Часть общего дефицита, отнесённая на эту строку при распределении склада по датам отгрузки |
| `TotalNormHours` / `TotalNormMinutes` | Сумма активных `PartOperation.PlannedLaborHours` по детали |
| `NormByBrigade` | Словарь `brigadeId → нормо-часы/минуты на 1 шт.` |
| `NormByGroup` | Словарь `operationGroupId → нормо-часы/минуты на 1 шт.` |
| `PlanQuantity` | Вводит пользователь |

### 6.2 Потребность и дефицит

Рекомендуемая схема (уточнить у пользователя):

1. `RemainingQuantity` — сколько ещё нужно отгрузить по этой комплектации (без склада).
2. `TotalDemand` — сумма остатков по детали по всем выбранным комплектациям.
3. `WarehouseQuantity` — текущий свободный остаток.
4. `TotalDeficit = max(0, TotalDemand - WarehouseQuantity)`.
5. `RowDeficit` — распределяем склад по строкам в порядке даты отгрузки:
   - идём по строкам детали от ранней отгрузки к поздней;
   - каждой строке покрываем `min(remaining, stockLeft)`;
   - `RowDeficit = remaining - covered`;
   - `stockLeft -= covered`.
   Так сумма `RowDeficit` по строкам равна `TotalDeficit`, и видно, какие именно отгрузки не покрыты складом.

Фильтр «Только дефицитные»:

- Вариант A (рекомендуемый): оставлять строки, где `RowDeficit > 0`.
- Вариант B (как в текущем отчёте): оставлять все строки детали, у которой `TotalDeficit > 0`.

В таблице показывать обе величины, чтобы не было путаницы:

- «Потребность по комплектации»;
- «Общая потребность»;
- «Дефицит» (с распределением по датам).

### 6.3 Сборочная единица

Для каждой детали:

- найти все `AssemblyComponent` с `PartId = partId`;
- взять `Assembly.Name` (ближайшие родительские сборки);
- если родительских несколько — показать через запятую;
- если есть вложенность — в tooltip показать путь до верхней сборки (`Узел → Изделие`);
- если деталь не входит ни в одну сборку — пусто.

Реализация: один запрос всех `AssemblyComponent` + `Assembly`, построение словаря `partId → parentAssemblyIds`, рекурсивный подъём с защитой от циклов и memoization. Не делать запрос на каждую строку.

### 6.4 Нормы

Источник — `PartOperation` с `IsActive == true`.

Для детали:

- `normBrigade[b] = Σ PlannedLaborHours` по операциям с `BrigadeId = b`;
- `normGroup[g] = Σ PlannedLaborHours` по операциям, у которых `OperationType.OperationGroupId = g`;
- `totalNorm = Σ PlannedLaborHours` по всем активным операциям;
- если операций нет — 0.

Единицы:

- в БД храним нормо-часы (`decimal`), как сейчас;
- в форме по умолчанию показываем **минуты** (как в Excel: 480 мин/смена), с переключателем «мин / ч»;
- при сохранении плана `PlannedHours = PlanQuantity × PlannedLaborHours` (часы).

Округление:

- расчёты вести в `decimal` на сервере и с округлением до 2–3 знаков в UI;
- в JS использовать числа с округлением при выводе, не накапливать ошибку в промежуточных суммах.

### 6.5 Колонки по бригадам/переделам

Рекомендуемый вариант — **двухуровневая шапка**:

- верхний уровень — передел (`OperationGroup`);
- внутри — бригады, у которых есть операции в этом переделе;
- для каждой бригады две колонки:
  - «Норма, мин/шт»;
  - «План, мин» (= норма × количество);
- если в переделе одна бригада — визуально почти как в Excel;
- если бригада выполняет операции из нескольких переделов — показывать её в каждом переделе, но **фонд времени учитывать один раз** (см. п. 6.6).

Альтернатива: колонки только по бригадам, а передел — в подписи/группировке. Это проще для плана бригад, но менее наглядно для балансировки по переделам. Рекомендую двухуровневый вариант.

### 6.6 Фонд времени и загрузка

Нужно добавить в `Brigade` параметры мощности (см. п. 7):

- `Headcount` — человек в бригаде;
- `ShiftMinutes` — длительность смены, по умолчанию 480;
- `ShiftsPerDay` — смен в сутки, по умолчанию 1;
- `WorkingDaysPerWeek` — рабочих дней в неделю (5/6/7) или ссылка на производственный календарь;
- `OperationGroupId` — основной передел бригады (nullable), чтобы стабильно группировать колонки.

Расчёт:

```
workingDays = число дней в [planPeriodStart, planPeriodEnd],
              удовлетворяющих графику бригады
fundMinutes = ShiftMinutes × ShiftsPerDay × workingDays × Headcount
plannedMinutes = Σ(planQuantity × normBrigade[b])
deviation = fundMinutes - plannedMinutes
loadPercent = plannedMinutes / fundMinutes × 100
```

Для передела:

```
fundGroup = Σ fundMinutes по бригадам передела (каждая бригада — один раз)
plannedGroup = Σ plannedMinutes по операциям передела
```

Если `Headcount`/смены не заданы — показывать «не настроено» и не вводить в заблуждение; для расчёта можно временно считать 1 человек / 480 мин, но с предупреждением.

Производственный календарь (праздники, сокращённые дни) — отдельная сущность на будущее. В MVP: рабочие дни по дню недели; если нужно — добавить `ProductionCalendarDay` позже.

---

## 7. Изменения модели данных

### 7.1 `ProductionPlanItem`

Добавить:

```csharp
public int? ComplectationId { get; set; }
public Complectation? Complectation { get; set; }

/// <summary>Конкретная позиция комплектации, если строка пришла из одной позиции.</summary>
public int? SourcePositionId { get; set; }

/// <summary>Дата отгрузки на момент планирования (снимок).</summary>
public DateOnly? ShipmentDate { get; set; }
```

Зачем:

- `ComplectationId` — требование пользователя: хранить ссылку на комплектацию; `null` — старое ручное планирование.
- `SourcePositionId` — помогает трассировке, но при агрегации нескольких позиций одной детали может быть `null` (или primary position).
- `ShipmentDate` — снимок даты, чтобы план не «поехал» при изменении комплектации и чтобы план бригады мог сортировать по дате отгрузки.

Индекс:

```csharp
entity.HasIndex(i => new { i.ProductionPlanId, i.PartId, i.ComplectationId })
    .IsUnique();
```

В SQLite `NULL` в уникальном индексе считается различным, поэтому старые ручные позиции без комплектации не конфликтуют. Дополнительно валидировать в сервисе.

Навигация:

```csharp
entity.HasOne(i => i.Complectation)
    .WithMany()
    .HasForeignKey(i => i.ComplectationId)
    .IsRequired(false)
    .OnDelete(DeleteBehavior.Restrict);
```

`Restrict` — нельзя удалить комплектацию, если на неё ссылается план (или `SetNull`, если хотим разрешить; лучше `Restrict` для истории).

### 7.2 `Brigade`

Добавить:

```csharp
public int Headcount { get; set; } = 1;
public int ShiftMinutes { get; set; } = 480;
public int ShiftsPerDay { get; set; } = 1;
public int WorkingDaysPerWeek { get; set; } = 5;
public int? OperationGroupId { get; set; }
public OperationGroup? OperationGroup { get; set; }
```

Обновить:

- `BrigadeDto`, `BrigadeRequest`;
- `BrigadeService` (валидация: 1–1000 человек, 60–1440 минут, 1–3 смены, 1–7 дней);
- `BrigadeFormViewModel` и `Views/Planning/BrigadeForm.cshtml` — поля мощности и выбора передела;
- `AppDbContext` — конфигурация, `HasDefaultValue`.

### 7.3 `ProductionPlan`

Опционально:

- `bool IsBalanced` или `ProductionPlanKind Kind` (`Manual`, `Balanced`) — чтобы отличать планы, созданные балансировкой, и показывать в списке.
- `string? BalanceFilterSummary` — снимок фильтров (даты, комплектации, разделы) для аудита. Можно хранить в `Notes` или отдельным полем.

Рекомендую добавить `ProductionPlanKind` — пригодится для плана бригад и отчётов. Но можно отложить.

### 7.4 Индексы

Добавить/проверить:

- `Complectations(ShippingDate, Status)` — фильтр по датам и статусу;
- `Positions(ComplectationId, PartId)` — уже есть FK, проверить индекс;
- `ShippingTransactions(PositionId)` — для суммы отгрузок;
- `AssemblyComponents(PartId)` — уже есть;
- `PartOperations(PartId)` — уже есть;
- `ProductionPlanItems(ProductionPlanId, PartId, ComplectationId)` — новый уникальный.

### 7.5 Миграция

Одна EF-миграция `AddBalancingSupport`:

- новые поля `ProductionPlanItems`;
- новые поля `Brigades`;
- индексы;
- без изменения существующих данных (все новые поля nullable/с default).

---

## 8. Серверная логика

### 8.1 Новые DTO/модели

`BalanceFilterDto`:

```csharp
public class BalanceFilterDto
{
    public DateTime PlanPeriodStart { get; set; }
    public DateTime PlanPeriodEnd { get; set; }
    public DateOnly? ShippingFrom { get; set; }
    public DateOnly? ShippingTo { get; set; }
    public List<int> ComplectationIds { get; set; } = new();
    public List<int> ChapterIds { get; set; } = new();
    public List<int> OperationGroupIds { get; set; } = new();
    public bool OnlyDeficit { get; set; }
}
```

`BalanceRowDto`:

```csharp
public class BalanceRowDto
{
    public int ComplectationId { get; set; }
    public string ComplectationNumber { get; set; } = "";
    public DateOnly ShippingDate { get; set; }

    public int PartId { get; set; }
    public string PartName { get; set; } = "";
    public int ChapterId { get; set; }
    public string ChapterName { get; set; } = "";
    public string? AssemblyName { get; set; }
    public string? AssemblyPath { get; set; }

    public int RemainingQuantity { get; set; }
    public int TotalDemand { get; set; }
    public int WarehouseQuantity { get; set; }
    public int TotalDeficit { get; set; }
    public int RowDeficit { get; set; }

    public decimal TotalNormHours { get; set; }
    public decimal TotalNormMinutes => TotalNormHours * 60m;

    public List<BalanceBrigadeNormDto> BrigadeNorms { get; set; } = new();
    public List<BalanceGroupNormDto> GroupNorms { get; set; } = new();
}
```

`BalanceBrigadeNormDto`:

```csharp
public class BalanceBrigadeNormDto
{
    public int BrigadeId { get; set; }
    public string BrigadeName { get; set; } = "";
    public int? OperationGroupId { get; set; }
    public string? OperationGroupName { get; set; }
    public decimal NormHours { get; set; }
    public decimal NormMinutes => NormHours * 60m;
}
```

`BalanceResultDto`:

```csharp
public class BalanceResultDto
{
    public List<BalanceRowDto> Rows { get; set; } = new();
    public List<BalanceBrigadeColumnDto> BrigadeColumns { get; set; } = new();
    public List<BalanceGroupSummaryDto> GroupSummaries { get; set; } = new();
    public BalanceTotalsDto Totals { get; set; } = new();
    public List<BalanceComplectationOptionDto> ComplectationOptions { get; set; } = new();
    public List<BalanceChapterOptionDto> ChapterOptions { get; set; } = new();
    public List<BalanceGroupOptionDto> GroupOptions { get; set; } = new();
}
```

`BalanceSaveRequest`:

```csharp
public class BalanceSaveRequest
{
    public DateTime PlanPeriodStart { get; set; }
    public DateTime PlanPeriodEnd { get; set; }
    public string? Notes { get; set; }
    public bool AllowOverlap { get; set; }
    public List<BalanceSaveRowDto> Rows { get; set; } = new();
}

public class BalanceSaveRowDto
{
    public int ComplectationId { get; set; }
    public int PartId { get; set; }
    public int Quantity { get; set; }
    public int? SourcePositionId { get; set; }
}
```

### 8.2 Новый сервис `IBalancingService`

```csharp
public interface IBalancingService
{
    Task<BalanceResultDto> BuildAsync(BalanceFilterDto filter, CancellationToken ct);
    Task<ProductionPlanDto> CreatePlanAsync(BalanceSaveRequest request, CancellationToken ct);
}
```

Зависимости:

- `IComplectationRepository` — комплектации с позициями;
- `IWarehouseService` (или репозитории `IWarehouseItemRepository` + `IShippingTransactionRepository`) — склад и отгрузки;
- `IPartOperationRepository` — нормы;
- `IAssemblyRepository` — сборочные единицы;
- `IBrigadeRepository`, `IOperationGroupRepository` — колонки и фонд;
- `IProductionPlanRepository`, `IPartRepository` — создание плана;
- `ILogger<BalancingService>`.

### 8.3 Алгоритм `BuildAsync`

Псевдокод:

```
1. Загрузить комплектации:
   - Status != FullyShipped, !IsIgnored, (Archived=false)
   - ShippingDate в [ShippingFrom, ShippingTo]
   - если ComplectationIds не пуст — только они
   - Include Positions.Part.Chapter

2. Загрузить все ShippingTransaction по позициям этих комплектаций,
   сгруппировать shippedByPositionId.

3. Сформировать строки:
   для каждой комплектации:
     для каждой позиции:
       remaining = max(0, position.Quantity - shipped)
       если remaining == 0 — пропустить
       агрегировать по (complectationId, partId):
         remaining += ...
         positionIds.Add(...)

4. Загрузить WarehouseItem по partIds → warehouseByPartId.

5. Для каждой детали посчитать TotalDemand по всем строкам.
   TotalDeficit = max(0, TotalDemand - warehouse).
   Распределить склад по строкам детали в порядке ShippingDate:
     RowDeficit = remaining - covered.

6. Загрузить PartOperation по partIds:
   - IsActive
   - Include Brigade
   - Include OperationType.OperationGroup
   Сгруппировать:
     normByPartBrigade[partId][brigadeId] += PlannedLaborHours
     normByPartGroup[partId][groupId] += PlannedLaborHours
     totalNorm[partId] += ...

7. Загрузить AssemblyComponent по partIds + Assembly:
   parentAssemblies[partId] = list of assembly names/paths.

8. Собрать BrigadeColumns:
   - все бригады, у которых есть операции по отобранным деталям;
   - плюс бригады с заполненным OperationGroupId (для пустых колонок, опционально);
   - сгруппировать по OperationGroup (передел);
   - для каждой бригады: id, name, groupId, groupName, headcount, shiftMinutes, shiftsPerDay, workingDaysPerWeek.

9. Посчитать фонд:
   workingDays = CountWorkingDays(planPeriodStart, planPeriodEnd, brigade.WorkingDaysPerWeek)
   fundMinutes = ...

10. Применить фильтры:
    - ChapterIds
    - OnlyDeficit → RowDeficit > 0 (или TotalDeficit > 0 — по решению)
    - OperationGroupIds — только видимость колонок (и, возможно, строк)

11. Отсортировать строки: ShippingDate, ComplectationNumber (natural), PartName.

12. Вернуть BalanceResultDto + options для фильтров.
```

### 8.4 Алгоритм `CreatePlanAsync`

```
1. Валидация:
   - periodStart < periodEnd;
   - есть хотя бы одна строка с Quantity > 0;
   - все Quantity >= 0;
   - ComplectationId/PartId существуют;
   - нет пересечения с активным планом (если !AllowOverlap).

2. Объединить дубликаты по (ComplectationId, PartId),
   просуммировать Quantity.

3. Загрузить Part и PartOperation для всех PartId (одним запросом).

4. Создать ProductionPlan:
   PeriodStart, PeriodEnd, Notes, Status=Draft, Kind=Balanced (если добавлено).

5. Для каждой строки:
   - создать ProductionPlanItem
     { PartId, Quantity, ComplectationId, SourcePositionId, ShipmentDate };
   - для каждой активной PartOperation:
       PlannedOperation
       {
         PartOperationId, BrigadeId,
         PlannedQuantity = Quantity,
         PlannedHours = Quantity * PlannedLaborHours,
         Status = Pending
       };
   - если операций нет — item всё равно сохраняем (норма 0).

6. Сохранить, вернуть ProductionPlanDto.
```

Важно: существующий `ProductionPlanService.AddItemAsync` бросает исключение, если у детали нет маршрута. Для балансировки это недопустимо — нужно либо ослабить проверку, либо использовать отдельный метод, который разрешает 0 операций. Рекомендую ослабить и в старом методе: показывать предупреждение, но позволятьplanировать.

### 8.5 Репозитории

Добавить методы с проекциями, чтобы не тянуть лишнее:

```csharp
// IComplectationRepository
Task<List<Complectation>> GetForBalanceAsync(
    DateOnly? from, DateOnly? to, IReadOnlyCollection<int>? ids, CancellationToken ct);

// IShippingTransactionRepository
Task<Dictionary<int, int>> GetShippedQuantitiesByPositionIdsAsync(
    IReadOnlyCollection<int> positionIds, CancellationToken ct);

// IPartOperationRepository
Task<List<PartOperation>> GetActiveByPartIdsAsync(
    IReadOnlyCollection<int> partIds, CancellationToken ct);

// IAssemblyRepository
Task<List<AssemblyComponent>> GetPartParentLinksAsync(
    IReadOnlyCollection<int> partIds, CancellationToken ct);

// IProductionPlanRepository
Task<bool> HasOverlappingActivePlanAsync(...) // уже есть
```

Для `PartOperation` в запрос добавить `ThenInclude(o => o.OperationType).ThenInclude(t => t.OperationGroup)` — сейчас в `PartOperationRepository.Query()` группа не подгружается.

### 8.6 Контроллер и маршруты

Рекомендую отдельный контроллер:

```csharp
[Authorize]
public class BalancingController : Controller
{
    [HttpGet] Balanc() // страница
    [HttpGet] Data(BalanceFilterDto filter) // JSON для AJAX
    [HttpPost, ValidateAntiForgeryToken] Save(BalanceSaveRequest request) // JSON
}
```

Маршруты:

- `GET /Balancing` — страница;
- `GET /Balancing/Data?...` — данные таблицы;
- `POST /Balancing/Save` — создание плана, ответ `{ planId }` или `{ errors: [...] }`.

Размещение в меню:

- кнопка **«Балансировка»** на `Views/ProductionPlans/Index.cshtml` рядом с «Создать план»;
- дополнительно пункт `📊Балансировка` в `_Layout.cshtml` (по желанию, чтобы был быстрый доступ);
- ссылка с `Planning/Index` (раздел нормирования) — опционально.

Права:

- просмотр — `[Authorize]`;
- сохранение — `[Authorize]` (как сейчас создание плана) или новая политика `CanManagePlans`.
- Рекомендую добавить `CanManagePlans` и выдать Administrator + Manager; иначе менеджеры не смогут планировать, если поставить `CanManageParts` (она только у администратора).

---

## 9. Сохранение плана: детали

- Сохраняем только строки с `Quantity > 0`.
- Если пользователь ввёл больше потребности — разрешаем, но показываем предупреждение (перепроизводство может быть осознанным).
- Если по детали нет норм — разрешаем, но предупреждаем: «позиция не попадёт в план бригад, т.к. нет маршрута».
- Если план за период пересекается с активным планом:
  - показываем предупреждение до сохранения (список конфликтующих планов);
  - даём галочку «Разрешить пересечение»;
  - по умолчанию — запрещаем, как в существующем `CreateAsync`.
- После сохранения:
  - `TempData["Success"] = "План #N создан"`;
  - редирект на `ProductionPlans/Details/{id}`;
  - в карточке плана показываем колонки «Комплектация», «Дата отгрузки», «Сборочная единица».

### Учёт уже существующих планов (важно)

Чтобы не планировать одну и ту же потребность дважды:

- посчитать `AlreadyPlannedQuantity` по (PartId, ComplectationId) из планов со статусом Draft/Approved/InProgress;
- показать колонку «Уже в планах»;
- по умолчанию уменьшать доступную потребность на эту величину (или хотя бы предупреждать);
- дать галочку «Учитывать существующие планы».

Это можно сделать в MVP как read-only предупреждение, а полноценное вычитание — во второй итерации.

---

## 10. UI и клиентская логика

### 10.1 Технологии

- ASP.NET MVC Razor, Bootstrap 5 (уже используется).
- Ванильный JS (как в остальных views), без React/Vue.
- Данные для пересчёта встраиваются в JSON (`@Html.Raw(Json.Serialize(...))`) или загружаются через `fetch`.
- AJAX-фильтры: `fetch('/Balancing/Data?...')`, обновление `tbody` и шапки.
- Сохранение введённых количеств при смене фильтров:
  - `Map<"complectationId:partId", quantity>` в памяти;
  - после перерисовки восстанавливать значения;
  - опционально `sessionStorage`, чтобы не терять при случайной перезагрузке.

### 10.2 Пересчёт на лету

На каждое изменение `input[type=number]` (или `change`, с debounce 150–250 мс):

```
rowPlanMinutes = Σ over brigades (quantity × normBrigadeMinutes)
groupPlanMinutes[g] += rowPlanMinutes для операций группы g
brigadePlanMinutes[b] += quantity × normBrigadeMinutes[b]
totals.planMinutes = Σ ...
deviation = fundMinutes - planMinutes
loadPercent = planMinutes / fundMinutes * 100
```

Обновлять:

- ячейки «Выработка план» по каждой бригаде/переделу;
- строку итогов под шапкой;
- нижнюю строку итогов;
- цвета перегрузки.

Не пересчитывать всю таблицу на каждый ввод — обновлять только строку и суммы. Для простоты можно пересчитывать всё, если строк < 1000.

### 10.3 Быстрые действия

- **«Заполнить по дефициту»** — для видимых строк `quantity = max(0, RowDeficit)`.
- **«Заполнить по потребности»** — `quantity = RemainingQuantity`.
- **«Очистить»** — 0.
- **«Заполнить по фонду»** (опционально) — распределить доступный фонд по строкам, но это уже автоматическая балансировка; можно добавить как помощник, но не обязательство.
- **«Копировать вниз»** — для выбранной ячейки/строки (опционально).

### 10.4 Пустые состояния и подсказки

- Нет комплектаций по фильтру → «Нет неотгруженных комплектаций за выбранный период».
- Нет строк → «Нет позиций по выбранным фильтрам».
- Нет норм → «У детали не задан технологический маршрут — выработка будет 0».
- Нет настроек бригады → «У бригады не задана численность/смены — фонд не рассчитан».
- Длинные названия → tooltip.

### 10.5 Экспорт в Excel (опционально, после MVP)

Кнопка «Экспорт»:

- выгружает текущую таблицу с шапкой, итогами и введёнными количествами;
- формат близок к приложенному Excel;
- библиотека: ClosedXML или OpenXML SDK (нужно добавить пакет).

---

## 11. Готовность к плану бригад

Благодаря сохранению в `ProductionPlanItem` ссылки на комплектацию и дату отгрузки, а в `PlannedOperation` — бригады и часы, будущий «план бригады» сможет:

- фильтровать операции по бригаде и периоду;
- показывать строки «комплектация + деталь + дата отгрузки»;
- считать норму на штуку, план шт., план часы, факт шт., факт часы, отклонения;
- группировать по переделу/бригаде;
- использовать тот же фонд времени для расчёта загрузки.

Что стоит учесть уже сейчас:

1. **Одна строка плана = одна комплектация + деталь.** Не мержить разные комплектации в одну позицию.
2. **Дата отгрузки хранится в позиции плана.** Иначе после изменения комплектации план бригады «поедет».
3. **Плановые операции создаются по каждой активной операции маршрута.** Если у детали несколько операций в одной бригаде — сохраняем их отдельно; в плане бригады агрегируем.
4. **Детали без маршрута** сохраняются в плане, но не дают операций; в плане бригад они не появятся — это нужно явно показывать.
5. **Фонд времени бригады** должен быть персистентным (численность, смены, часы), иначе план бригады не сможет считать загрузку.
6. **Признак «план создан балансировкой»** (если добавим `ProductionPlanKind`) поможет отличать такие планы и строить по ним отчёты.

---

## 12. Тестирование

### 12.1 Unit-тесты `BalancingService`

- Фильтр по датам отгрузки (включительно).
- Исключение FullyShipped, IsIgnored, Archived.
- Частично отгруженная комплектация: остаток = Quantity − shipped.
- Фильтр по комплектациям и разделам.
- Агрегация нескольких позиций одной детали в одной комплектации.
- Дубли деталей в разных комплектациях — разные строки.
- `TotalDemand`, `WarehouseQuantity`, `TotalDeficit`.
- Распределение склада по датам (`RowDeficit`), сумма = `TotalDeficit`.
- Фильтр «только дефицит».
- Нормы: активные операции, несколько операций в бригаде/группе, отсутствие маршрута → 0.
- Сборочная единица: прямая, несколько родителей, вложенность, отсутствие.
- Фонд: численность, смены, часы, рабочие дни периода.
- Сортировка строк.

### 12.2 Unit-тесты `CreatePlanAsync`

- Создаётся Draft-план с периодом.
- Позиции только с Quantity > 0.
- `ComplectationId`, `ShipmentDate`, `SourcePositionId` заполнены.
- `PlannedOperation` создаются с правильными `PlannedQuantity` и `PlannedHours`.
- Деталь без маршрута сохраняется, операций 0.
- Дубли строк объединяются.
- Ошибка при пустом плане.
- Ошибка при неверном периоде.
- Проверка пересечения планов и `AllowOverlap`.

### 12.3 Интеграционные тесты

- `GET /Balancing` требует авторизации.
- `GET /Balancing/Data` возвращает JSON с ожидаемой структурой.
- `POST /Balancing/Save` создаёт план и возвращает `planId`.
- Anti-forgery работает.
- Страница содержит ключевые поля/колонки.

### 12.4 Ручная проверка

- 2–3 комплектации, разные даты, часть отгружена.
- Дефицит и профицит склада.
- Деталь в нескольких комплектациях.
- Деталь в сборке и без сборки.
- Деталь с маршрутом и без.
- Несколько бригад в одном переделе.
- Перегрузка фонда — красная строка.
- Сохранение и открытие плана.
- Проверка, что план бригады (после реализации) видит эти данные.

---

## 13. Этапы внедрения

| Этап | Содержание | Оценка |
|---|---|---|
| 0. Согласование | Подтвердить решения из раздела 14, зафиксировать семантику дефицита и колонок | 0.5 дня |
| 1. Модель данных | `ProductionPlanItem` (ComplectationId, SourcePositionId, ShipmentDate), `Brigade` (Headcount, ShiftMinutes, ShiftsPerDay, WorkingDaysPerWeek, OperationGroupId), миграция, формы бригады | 1–1.5 дня |
| 2. Серверная логика | DTO, репозиторные методы, `BalancingService.BuildAsync`, `CreatePlanAsync`, юнит-тесты | 2.5–3.5 дня |
| 3. UI | `Balancing/Index.cshtml`, фильтры, AJAX, таблица, live-пересчёт, сохранение, интеграционные тесты | 2.5–3.5 дня |
| 4. Полировка | Учёт существующих планов, экспорт в Excel, пустые состояния, производительность, документация | 1–2 дня |
| **Итого MVP** | | **7–10 рабочих дней** |

Возможный MVP-срез на 1–2 дня меньше: без экспорта, без учёта существующих планов, без `OperationGroupId` у бригады (группировать по операциям).

---

## 14. Решения, которые нужно подтвердить

1. **Колонки: по переделам или по бригадам?**
   - Рекомендую: верхний уровень — передел, внутри — бригады. Если в переделе одна бригада, получается как в Excel.

2. **Единицы норм: минуты или часы?**
   - Рекомендую: в форме минуты (как в Excel), в БД — часы, с переключателем.

3. **Семантика дефицита:**
   - Рекомендую: показывать «потребность по комплектации», «общую потребность по детали» и «дефицит» с распределением склада по датам; фильтр «только дефицит» — по строке (`RowDeficit > 0`).
   - Альтернатива: фильтр по детали, как в текущем отчёте (`TotalDeficit > 0`).

4. **Фонд времени:**
   - Рекомендую: рабочие дни выбранного периода по графику бригады (5/6/7 дней), а не «20 дней в месяце».
   - Нужны ли праздники/сокращённые дни в MVP? Если да — добавляем производственный календарь.

5. **Учёт уже созданных планов:**
   - Рекомендую: показывать «уже в планах» и по умолчанию вычитать, чтобы не планировать повторно.
   - Или на первом этапе — только предупреждение.

6. **Где разместить:**
   - Рекомендую: кнопка «Балансировка» в разделе «Планы» + отдельный пункт меню (по желанию).

7. **Права:**
   - Оставить `[Authorize]` как сейчас или добавить `CanManagePlans` для Manager/Administrator.

8. **Архивные комплектации:**
   - Исключать `Archived` из балансировки? Рекомендую да.

---

## 15. Идеи по улучшению (после MVP)

- **Подсветка срочности**: строки с отгрузкой на этой неделе — акцентным цветом.
- **Heatmap загрузки** по переделам: зелёный/жёлтый/красный.
- **Tooltip с расшифровкой нормы**: операции, бригады, часы.
- **Сравнение с предыдущим планом**: что изменилось.
- **Сценарии**: сохранить несколько вариантов балансировки до создания плана.
- **Автоподбор** (осторожно): заполнить план по дефициту с учётом фонда, но только как черновик для ручной правки.
- **Экспорт/импорт Excel** для обмена с планировщиками.
- **Печатная форма** сводного плана.
- **Уведомления** о перегрузке бригад.
- **План бригады** на основе сохранённого плана: фильтр по бригаде, факт/план, отклонения.
