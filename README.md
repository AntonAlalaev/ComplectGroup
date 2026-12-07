# 🪐 ComplectGroup («Сатурн»)

**Система управления производством малого предприятия: от заказа клиента до отгрузки готовой продукции**

[![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![ASP.NET Core](https://img.shields.io/badge/ASP.NET%20Core-8.0-512BD4?logo=asp.net.core)](https://docs.microsoft.com/aspnet/core)
[![EF Core](https://img.shields.io/badge/EF%20Core-8.0-512BD4?logo=entityframework)](https://docs.microsoft.com/ef/core)
[![SQLite](https://img.shields.io/badge/SQLite-3-003B57?logo=sqlite)](https://www.sqlite.org/)
[![Тесты](https://img.shields.io/badge/тесты-116%20passing-brightgreen)](#-тесты)

---

## 📖 О проекте

**ComplectGroup** — веб-система полного цикла для небольшого производства:

```
Заказ клиента (комплектация)  →  Потребность  →  Балансировка  →  Производственный план
       ↓                                                              ↓
  Отгрузка клиенту  ←  Склад ГП  ←  Сдача из плана  ←  Планы бригад (сменная выработка)
       ↑                              ↑                          ↓
  Закупки на склад  ←──────────────────────────────  Склады бригад (полуфабрикаты)
```

Бригада ежедневно отмечает свою выработку — общий план, склады и отчёты
обновляются автоматически.

### ✨ Основные возможности

**Заказы и номенклатура**
- 📋 **Комплектации** — заказы клиентов с позициями и датами отгрузки
- 📊 **Импорт из Excel** — массовая загрузка, валидация файлов перед импортом
- ⚙️🔩 **Номенклатура** — разделы, детали (с фильтрами «есть/нет маршрут», «есть/нет остаток»), сборки

**Нормирование**
- 👥 **Бригады** — мощность: численность, смены, длительность смены, рабочие дни
- 🔧 **Типы и группы операций** (переделы)
- 📋 **Маршруты деталей** — последовательность операций и нормо-часы на 1 шт

**Планирование и производство**
- 📊 **Балансировка** — распределение дефицита по позициям плана с учётом склада
  и фондов времени бригад; замороженные колонки, живые итоги загрузки
- 📅 **Производственные планы** — жизненный цикл Черновик → Утверждён → В работе → Закрыт;
  приоритеты позиций; перебалансировка остатка в новый план; закрытие со сводкой
- 👷 **Планы бригад** — представление общего плана по бригаде; сменная выработка
  с правкой/удалением и журналом аудита
- 🏭 **Склады бригад** — полуфабрикаты движутся между переделами автоматически,
  финальный передел сдаёт готовую продукцию на склад ГП

**Склад**
- 📦 **Приёмка** — вручную, по плану, по комплектации; закупки без плана/маршрута
  (с поставщиком и датой), карточка движения по детали
- 🚛 **Отгрузка** — по позиции или массово по комплектации
- 🔄 **Корректировка пересортицы** + полные истории всех операций

**Отчёты и управление**
- 📈 **Дашборд «План / Факт»** — прогресс планов и загрузка бригад
- 🚦 **Прогресс по заказам** — каждая комплектация: дедлайн, позиции, отгружено,
  план/выпуск, дефицит, статус-лампочка (⏰🔴🟡🟢)
- 📉 **Потребность и дефицит** — «список горящего» диспетчера (+ Excel-экспорт)
- 📜 **Журнал выработки** — все правки дневной выработки по всем бригадам
- 📋 **Сменный планшет цеха** — «Мой день» всех бригад одним экраном
- ⬇ **Excel-экспорт** — дефицит и план по бригадам

---

## 🏗️ Архитектура

Классическая многослойная архитектура (Clean Architecture):

```
ComplectGroup/
├── ComplectGroup.Domain/          # Домен: сущности без зависимостей
│   └── Entities/
│       ├── Complectation.cs, Position.cs, Part.cs, Chapter.cs, Assembly.cs
│       ├── WarehouseItem.cs, ReceiptTransaction.cs, ShippingTransaction.cs
│       ├── CorrectionTransaction.cs, PositionShipment.cs
│       └── Planning/              # Производственное планирование
│           ├── Brigade.cs, OperationType.cs, OperationGroup.cs, PartOperation.cs
│           ├── ProductionPlan.cs, ProductionPlanItem.cs, PlannedOperation.cs
│           ├── OperationProgressEntry.cs, OperationProgressAudit.cs
│           ├── BrigadeWarehouse.cs, BrigadeStockItem.cs, BrigadeTransfer.cs
│           └── ProductionPlanKind.cs, BrigadeStockKind.cs, ...
│
├── ComplectGroup.Application/     # Бизнес-логика: сервисы, DTO, интерфейсы
│   ├── Services/                  # ProductionPlanService, BrigadeStockService,
│   │                              # BalancingService, BrigadePlanService,
│   │                              # WarehouseService, ProductionControlService, ...
│   ├── DTOs/                      # Транспортные объекты
│   └── Interfaces/                # Контракты репозиториев и сервисов
│
├── ComplectGroup.Infrastructure/  # EF Core, репозитории, Identity
│   ├── Data/AppDbContext.cs       # Конфигурация всех сущностей
│   ├── Migrations/                # 21 миграция
│   ├── Repositories/              # Включая DbTransactionRunner (атомарность)
│   └── Identity/                  # ASP.NET Core Identity
│
└── ComplectGroup.Web/             # MVC: контроллеры, представления
    ├── Controllers/               # Planning, ProductionPlans, Balancing,
    │                              # BrigadePlans, Warehouse, Reports, ...
    ├── Views/                     # Razor + Bootstrap 5
    └── Services/                  # Импорт комплектаций из Excel
```

**Ключевые принципы логики:**

- **План бригады — не документ, а представление** поверх производственного плана;
  источники истины нет дублирования
- **Атомарные складские операции** — движение полуфабрикатов выполняется в одной
  транзакции (`IDbTransactionRunner`), любая ошибка откатывает всё
- **SQLite в WAL-режиме** + `busy_timeout` — несколько пользователей работают одновременно
- Полуфабрикаты защищены цепочкой: нельзя вносить выработку без входа с предыдущего
  передела и нельзя править выработку, если детали уже ушли дальше

---

## 🛠️ Технологический стек

| Компонент | Технология | Версия |
|-----------|------------|--------|
| **Фреймворк** | .NET | 8.0 |
| **Веб-фреймворк** | ASP.NET Core MVC | 8.0 |
| **ORM** | Entity Framework Core | 8.0 |
| **База данных** | SQLite (WAL) | 3.x |
| **Аутентификация** | ASP.NET Core Identity | 8.0 |
| **UI** | Razor Views + Bootstrap 5 | — |
| **API-документация** | Swagger/OpenAPI | 6.6.2 |
| **Excel** | EPPlusFree | 4.5.3.8 |
| **Тесты** | xUnit + SQLite in-memory + Moq | — |

---

## 🚀 Быстрый старт

### Требования

- .NET 8.0 SDK ([скачать](https://dotnet.microsoft.com/download/dotnet/8.0))
- Visual Studio 2022, Rider или VS Code

### Запуск в разработке

```bash
git clone <repository-url>
cd ComplectGroup

dotnet restore
dotnet build
dotnet run --project ComplectGroup.Web --urls "http://localhost:5215"
```

Откройте **http://localhost:5215** — миграции применятся автоматически,
при первом запуске база создаётся и наполняется пользователями.

### 📝 Миграции

```bash
dotnet ef migrations add MigrationName \
  --project ComplectGroup.Infrastructure \
  --startup-project ComplectGroup.Web

dotnet ef database update \
  --project ComplectGroup.Infrastructure \
  --startup-project ComplectGroup.Web
```

> Миграции также применяются автоматически при каждом старте приложения.

### 📦 Публикация на сервер

```bash
dotnet publish ComplectGroup.Web -c Release -r win-x64 --self-contained true -o publish
```

Папка `publish/` — автономный комплект (~120 МБ): рантайм .NET включён, на сервере
ничего устанавливать не нужно. Не забудьте положить/заменить `ComplectGroup.db`
рядом с `ComplectGroup.Web.exe`. Папка исключена из git через `.gitignore`.

---

## 👥 Ролевая модель

### Роли

| Роль | Описание |
|------|----------|
| 👑 **Administrator** | Полный доступ ко всем функциям |
| 💼 **Manager** | Комплектации, Excel, складские операции |
| 👨‍💼 **SeniorOperator** | Приход, отгрузка, корректировки |
| 👷 **Operator** | Базовые складские операции |
| 👁️ **Guest** | Только просмотр |

### Тестовые учётные данные (создаются при первом запуске)

| Роль | Email | Пароль |
|------|-------|--------|
| Administrator | admin@complectgroup.com | Admin123! |
| Manager | manager@complectgroup.com | Manager123! |
| SeniorOperator | senior@complectgroup.com | Senior123! |
| Operator | operator@complectgroup.com | Operator123! |
| Guest | guest@complectgroup.com | Guest123! |

Права: `CanView`, `CanReceive`, `CanShip`, `CanCorrect`, `CanImportComplectations`,
`CanEditComplectations`, `CanDeleteComplectations`, `CanManageParts`, `CanManageChapters`,
`CanIgnoreComplectations` и др.

---

## 🧪 Тесты

**116 тестов** (unit + интеграционные на SQLite in-memory):

```bash
dotnet test
```

Покрыты ключевые сценарии:

- Балансировка: расчёт дефицита, распределение склада, фонды бригад, форма
- Склады бригад: движение полуфабрикатов по переделам, сдача на склад ГП,
  корректировка сдачи, блокировки, пропуск операции с переносом запаса
- Выработка: добавление/правка/удаление с реверсом складов и журналом аудита
- Закупки: приёмка без плана/маршрута, накопление, поставщик
- Планы: перебалансировка остатка, закрытие со сводкой, приоритеты и сортировка
- Производственный контроль: прогресс комплектаций, просрочки

---

## 📚 Документация

- **[Сквозная инструкция пользователя](Документация/Инструкция/README.md)** — полный цикл
  со 25 скриншотами: комплектации → нормирование → балансировка → планы бригад →
  сдача → отгрузка → отчёты, FAQ по типовым ситуациям
- **[Проектный документ балансировки](docs/planning/balancing-form-plan.md)** — детальное
  проектирование формы балансировки

---

## 💾 База данных

SQLite (`ComplectGroup.Web/ComplectGroup.db`), WAL-режим. Основные таблицы:

**Заказы и номенклатура:** `Complectations`, `Positions`, `Parts`, `Chapters`, `Assemblies`, `AssemblyComponents`

**Склад:** `WarehouseItems`, `ReceiptTransactions`, `ShippingTransactions`, `CorrectionTransactions`, `PositionShipments`

**Планирование и производство:**

| Таблица | Описание |
|---------|----------|
| `Brigades` | Бригады и параметры мощности |
| `OperationTypes`, `OperationGroups` | Справочник операций и переделов |
| `PartOperations` | Маршруты деталей (нормы) |
| `ProductionPlans`, `ProductionPlanItems` | Производственные планы и позиции |
| `PlannedOperations` | Операции плана (план/факт по бригадам) |
| `OperationProgressEntries` | Сменная выработка |
| `OperationProgressAudits` | Журнал изменений выработки |
| `BrigadeWarehouses`, `BrigadeStockItems` | Склады бригад (полуфабрикаты / ГП) |
| `BrigadeTransfers` | Перемещения между складами |

### Миграции (21)

`InitialCreate` → `AddWarehouseAndTransactions` → `AddComplectationStatus...` → `AddIdentityTables` →
`AddCorrectionTransaction` → `AddIsIgnoredToComplectation` → `AddUserIdToTransactions` →
`MakeShippingTransactionPositionOptional` → `AddPartPlanning` → `AddProductionPlanning` →
`AddReceiptSource` → `AddPlannedOperationActualQuantity` → `AddOperationProgress` →
`AddOperationGroups` → `AddAssemblies` → `AddBalancingSupport` → `AddBrigadeWarehouses` →
`AddBrigadeStockKind` → `AddReceiptSupplier` → `AddPlanItemPriority`

---

## ⚙️ Конфигурация

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Data Source=ComplectGroup.db"
  }
}
```

При старте автоматически: применяются миграции → включается `PRAGMA journal_mode=WAL`
и `busy_timeout=5000` → при пустой базе создаются пользователи.

---

## 🔌 API

Swagger в режиме разработки: **http://localhost:5215/swagger**

| Контроллер | Описание |
|------------|----------|
| `ApiChaptersController` | Разделы |
| `ApiComplectationsController` | Комплектации |
| `ApiPartsController` | Детали |

---

## 📸 Скриншоты

![Главная страница](Screenshot.png)

Больше скриншотов — в [инструкции пользователя](Документация/Инструкция/README.md).

---

## 🤝 Вклад в проект

1. Создайте форк репозитория
2. Создайте ветку (`git checkout -b feature/AmazingFeature`)
3. Закоммитьте изменения (`git commit -m 'Add some AmazingFeature'`)
4. Отправьте (`git push origin feature/AmazingFeature`) и откройте Pull Request

---

## 📄 Лицензия

MIT. См. [LICENSE](LICENSE).

---

<p align="center">
  <strong>🪐 Сатурн — от заказа клиента до готовой продукции!</strong>
</p>
