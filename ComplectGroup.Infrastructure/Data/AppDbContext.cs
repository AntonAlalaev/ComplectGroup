using ComplectGroup.Domain.Entities;
using ComplectGroup.Domain.Entities.Planning;
using ComplectGroup.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ComplectGroup.Infrastructure.Data;

/// <summary>
/// DbContext для приложения ComplectGroup
/// Управляет взаимодействием с БД через Entity Framework Core
/// </summary>
//public class AppDbContext : DbContext
public class AppDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    /// <summary>
    /// Таблица "Главы" (разделы комплектации)
    /// </summary>
    public DbSet<Chapter> Chapters { get; set; } = null!;

    /// <summary>
    /// Таблица "Детали" 
    /// </summary>
    public DbSet<Part> Parts { get; set; } = null!;

    /// <summary>
    /// Таблица "Сборки"
    /// </summary>
    public DbSet<Assembly> Assemblies { get; set; } = null!;

    /// <summary>
    /// Таблица "Состав сборок" (детали и вложенные сборки)
    /// </summary>
    public DbSet<AssemblyComponent> AssemblyComponents { get; set; } = null!;

    /// <summary>
    /// Таблица "Бригады"
    /// </summary>
    public DbSet<Brigade> Brigades { get; set; } = null!;

    /// <summary>
    /// Таблица "Типы операций"
    /// </summary>
    public DbSet<OperationType> OperationTypes { get; set; } = null!;

    /// <summary>
    /// Таблица "Группы операций"
    /// </summary>
    public DbSet<OperationGroup> OperationGroups { get; set; } = null!;

    /// <summary>
    /// Таблица "Операции по деталям" (технологические маршруты)
    /// </summary>
    public DbSet<PartOperation> PartOperations { get; set; } = null!;

    /// <summary>
    /// Гранты прав пользователей (permissions, в т.ч. с привязкой к бригаде)
    /// </summary>
    public DbSet<UserPermissionGrant> UserPermissionGrants { get; set; } = null!;

    /// <summary>
    /// Таблица "Производственные планы"
    /// </summary>
    public DbSet<ProductionPlan> ProductionPlans { get; set; } = null!;

    /// <summary>
    /// Таблица "Позиции производственных планов"
    /// </summary>
    public DbSet<ProductionPlanItem> ProductionPlanItems { get; set; } = null!;

    /// <summary>
    /// Таблица "Плановые операции производственных планов"
    /// </summary>
    public DbSet<PlannedOperation> PlannedOperations { get; set; } = null!;

    /// <summary>
    /// Таблица "Итерации выработки по плановым операциям"
    /// </summary>
    public DbSet<OperationProgressEntry> OperationProgressEntries { get; set; } = null!;

    /// <summary>
    /// Промежуточные склады бригад
    /// </summary>
    public DbSet<BrigadeWarehouse> BrigadeWarehouses { get; set; } = null!;

    /// <summary>
    /// Остатки полуфабрикатов на складах бригад
    /// </summary>
    public DbSet<BrigadeStockItem> BrigadeStockItems { get; set; } = null!;

    /// <summary>
    /// Перемещения полуфабрикатов между складами бригад и готовой продукцией
    /// </summary>
    public DbSet<BrigadeTransfer> BrigadeTransfers { get; set; } = null!;

    /// <summary>
    /// Журнал изменений дневной выработки
    /// </summary>
    public DbSet<OperationProgressAudit> OperationProgressAudits { get; set; } = null!;

    /// <summary>
    /// Таблица "Позиции" (элементы комплектации)
    /// </summary>
    public DbSet<Position> Positions { get; set; } = null!;

    /// <summary>
    /// Таблица "Комплектации"
    /// </summary>
    public DbSet<Complectation> Complectations { get; set; } = null!;


    public DbSet<WarehouseItem> WarehouseItems { get; set; }
    public DbSet<ReceiptTransaction> ReceiptTransactions { get; set; }
    public DbSet<ShippingTransaction> ShippingTransactions { get; set; }
    public DbSet<PositionShipment> PositionShipments { get; set; }

    public DbSet<CorrectionTransaction> CorrectionTransactions { get; set; }


    /// <summary>
    /// Конфигурация моделей при создании БД
    /// </summary>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ===== Конфигурация UserPermissionGrant =====
        modelBuilder.Entity<UserPermissionGrant>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Permission)
                .IsRequired()
                .HasMaxLength(100);
            entity.HasIndex(e => new { e.UserId, e.Permission, e.BrigadeId })
                .HasDatabaseName("IX_UserPermissionGrants_User_Permission_Brigade");
            entity.ToTable("UserPermissionGrants");
        });

        // ===== Конфигурация Chapter =====
        modelBuilder.Entity<Chapter>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name)
                .IsRequired()
                .HasMaxLength(255);
            entity.ToTable("Chapters");
        });

        // ===== Конфигурация Part =====
        modelBuilder.Entity<Part>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name)
                .IsRequired()
                .HasMaxLength(255);
            
            // Foreign Key для Chapter
            entity.HasOne(e => e.Chapter)
                .WithMany()
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);
            
            entity.ToTable("Parts");
        });

        // ===== Конфигурация Assembly =====
        modelBuilder.Entity<Assembly>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Name)
                .IsRequired()
                .HasMaxLength(255);

            entity.Property(e => e.Description)
                .HasMaxLength(1000);

            entity.HasIndex(e => e.Name)
                .IsUnique();

            // Состав сборки удаляется вместе со сборкой
            entity.HasMany(e => e.Components)
                .WithOne(c => c.Assembly)
                .HasForeignKey(c => c.AssemblyId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            entity.ToTable("Assemblies");
        });

        // ===== Конфигурация AssemblyComponent =====
        modelBuilder.Entity<AssemblyComponent>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Quantity)
                .IsRequired();

            // Деталь, входящая в сборку
            entity.HasOne(e => e.Part)
                .WithMany()
                .HasForeignKey(e => e.PartId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Cascade);

            // Вложенная сборка
            entity.HasOne(e => e.ComponentAssembly)
                .WithMany()
                .HasForeignKey(e => e.ComponentAssemblyId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Cascade);

            // В одной сборке деталь/вложенная сборка встречается только одной строкой
            entity.HasIndex(e => new { e.AssemblyId, e.PartId })
                .IsUnique();
            entity.HasIndex(e => new { e.AssemblyId, e.ComponentAssemblyId })
                .IsUnique();

            entity.HasIndex(e => e.PartId);
            entity.HasIndex(e => e.ComponentAssemblyId);

            entity.ToTable("AssemblyComponents");
        });

        // ===== Конфигурация Position =====
        modelBuilder.Entity<Position>(entity =>
        {
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.Quantity)
                .IsRequired();
            
            // Foreign Key для Part
            entity.HasOne(e => e.Part)
                .WithMany()
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);
            
            // Foreign Key для Complectation
            entity.HasOne<Complectation>()
                .WithMany(c => c.Positions)
                .HasForeignKey(p => p.ComplectationId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);
            
            // Связь с PositionShipment (один к одному)
            entity.HasOne(e => e.Shipment)
                .WithOne(ps => ps.Position)
                .HasForeignKey<PositionShipment>(ps => ps.PositionId)
                .OnDelete(DeleteBehavior.Cascade);
            
            entity.ToTable("Positions");
        });

        // ===== Конфигурация Complectation =====
        modelBuilder.Entity<Complectation>(entity =>
        {
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.Number)
                .IsRequired()
                .HasMaxLength(50);
            
            entity.Property(e => e.Manager)
                .IsRequired()
                .HasMaxLength(255);
            
            entity.Property(e => e.Address)
                .IsRequired()
                .HasMaxLength(500);
            
            entity.Property(e => e.Customer)
                .IsRequired()
                .HasMaxLength(255);
            
            entity.Property(e => e.ShippingDate)
                .IsRequired();
            
            entity.Property(e => e.CreatedDate);
            
            entity.Property(e => e.ShippingTerms)
                .HasMaxLength(500);
            
            entity.Property(e => e.TotalWeight)
                .HasPrecision(10, 2);
            
            entity.Property(e => e.TotalVolume)
                .HasPrecision(10, 2);

            // ← Статус отгрузки комплектации
            entity.Property(e => e.Status)
                .IsRequired()
                .HasDefaultValue(ComplectationStatus.Draft)
                .HasConversion<int>(); // Сохраняется как int в БД

            // ← Дата фактической полной отгрузки
            entity.Property(e => e.FullyShippedDate);            
            
            // Связь с Positions (один ко многим)
            entity.HasMany(e => e.Positions)
                .WithOne()
                .OnDelete(DeleteBehavior.Cascade);
            
            entity.ToTable("Complectations");
        });

        // ===== Конфигурация WarehouseItem =====
        modelBuilder.Entity<WarehouseItem>(entity =>
        {
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.AvailableQuantity)
                .IsRequired();
            
            entity.Property(e => e.ReservedQuantity)
                .IsRequired();
            
            entity.Property(e => e.LastModifiedDate)
                .IsRequired();
            
            // Foreign Key для Part
            entity.HasOne(e => e.Part)
                .WithMany()
                .HasForeignKey(e => e.PartId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);
            
            entity.ToTable("WarehouseItems");
        });

        // ===== Конфигурация ReceiptTransaction =====
        modelBuilder.Entity<ReceiptTransaction>(entity =>
        {
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.Quantity)
                .IsRequired();
            
            entity.Property(e => e.ReceiptDate)
                .IsRequired();
            
            entity.Property(e => e.Notes)
                .HasMaxLength(500);

            entity.Property(e => e.Source)
                .IsRequired()
                .HasDefaultValue(ReceiptSource.Purchase)
                .HasConversion<int>();

            // Foreign Key для Part
            entity.HasOne(e => e.Part)
                .WithMany()
                .HasForeignKey(e => e.PartId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);

            // Foreign Key для ProductionPlan (необязательная связь)
            entity.HasOne(e => e.ProductionPlan)
                .WithMany()
                .HasForeignKey(e => e.ProductionPlanId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.ToTable("ReceiptTransactions");
        });

        // ===== Конфигурация ShippingTransaction =====
        modelBuilder.Entity<ShippingTransaction>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Quantity)
                .IsRequired();

            entity.Property(e => e.ShippingDate)
                .IsRequired();

            entity.Property(e => e.Notes)
                .HasMaxLength(500);

            // Foreign Key для Part
            entity.HasOne(e => e.Part)
                .WithMany()
                .HasForeignKey(e => e.PartId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);

            // Foreign Key для Position (необязательная связь для корректировок)
            entity.HasOne(e => e.Position)
                .WithMany()
                .HasForeignKey(e => e.PositionId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.ToTable("ShippingTransactions");
        });

        // ===== Конфигурация PositionShipment =====
        modelBuilder.Entity<PositionShipment>(entity =>
        {
            entity.HasKey(e => e.Id);
            
            entity.Property(e => e.ShippedQuantity)
                .IsRequired();
            
            entity.Property(e => e.FirstShippedDate);
            
            entity.Property(e => e.LastShippedDate);
            
            // Foreign Key для Position (один к одному)
            entity.HasOne(e => e.Position)
                .WithOne(p => p.Shipment)
                .HasForeignKey<PositionShipment>(ps => ps.PositionId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);
            
            entity.ToTable("PositionShipments");
        });

        // ===== Конфигурация CorrectionTransaction =====
        // Настройка корректировки пересортицы
        modelBuilder.Entity<CorrectionTransaction>(entity =>
        {
            entity.HasKey(c => c.Id);
            
            entity.Property(c => c.CorrectionNumber)
                .IsRequired()
                .HasMaxLength(50);
            
            entity.Property(c => c.Quantity)
                .IsRequired();
            
            entity.Property(c => c.CorrectionDate)
                .IsRequired();
            
            entity.Property(c => c.Notes)
                .HasMaxLength(500);
            
            entity.Property(c => c.CreatedBy)
                .HasMaxLength(100);
            
            // Связь со старой деталью
            entity.HasOne(c => c.OldPart)
                .WithMany()
                .HasForeignKey(c => c.OldPartId)
                .OnDelete(DeleteBehavior.Restrict);
            
            // Связь с новой деталью
            entity.HasOne(c => c.NewPart)
                .WithMany()
                .HasForeignKey(c => c.NewPartId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ===== Конфигурация Brigade =====
        modelBuilder.Entity<Brigade>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Name)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(e => e.Description)
                .HasMaxLength(1000);

            entity.Property(e => e.IsActive)
                .IsRequired()
                .HasDefaultValue(true);

            entity.Property(e => e.Headcount)
                .IsRequired()
                .HasDefaultValue(1);

            entity.Property(e => e.ShiftMinutes)
                .IsRequired()
                .HasDefaultValue(480);

            entity.Property(e => e.ShiftsPerDay)
                .IsRequired()
                .HasDefaultValue(1);

            entity.Property(e => e.WorkingDaysPerWeek)
                .IsRequired()
                .HasDefaultValue(5);

            entity.HasOne(e => e.OperationGroup)
                .WithMany()
                .HasForeignKey(e => e.OperationGroupId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(e => e.Name)
                .IsUnique();

            entity.ToTable("Brigades");
        });

        // ===== Конфигурация OperationGroup =====
        modelBuilder.Entity<OperationGroup>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Name)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(e => e.Description)
                .HasMaxLength(1000);

            entity.HasIndex(e => e.Name)
                .IsUnique();

            entity.ToTable("OperationGroups");
        });

        // ===== Конфигурация OperationType =====
        modelBuilder.Entity<OperationType>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Code)
                .IsRequired()
                .HasMaxLength(50);

            entity.Property(e => e.Name)
                .IsRequired()
                .HasMaxLength(200);

            entity.HasIndex(e => e.Code)
                .IsUnique();

            // Связь OperationGroup -> OperationType (при удалении группы операция остаётся без группы)
            entity.HasOne(e => e.OperationGroup)
                .WithMany(g => g.OperationTypes)
                .HasForeignKey(e => e.OperationGroupId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.SetNull);

            entity.ToTable("OperationTypes");
        });

        // ===== Конфигурация PartOperation =====
        modelBuilder.Entity<PartOperation>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.SequenceNumber)
                .IsRequired();

            entity.Property(e => e.PlannedLaborHours)
                .HasPrecision(10, 2)
                .IsRequired();

            entity.Property(e => e.Notes)
                .HasMaxLength(2000);

            entity.Property(e => e.IsActive)
                .IsRequired()
                .HasDefaultValue(true);

            // Связь Part -> PartOperation (каскадное удаление)
            entity.HasOne(e => e.Part)
                .WithMany(p => p.Operations)
                .HasForeignKey(e => e.PartId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            // Связь Brigade -> PartOperation
            entity.HasOne(e => e.Brigade)
                .WithMany(b => b.Operations)
                .HasForeignKey(e => e.BrigadeId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);

            // Связь OperationType -> PartOperation
            entity.HasOne(e => e.OperationType)
                .WithMany(o => o.Operations)
                .HasForeignKey(e => e.OperationTypeId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);

            // Уникальный порядок операции в рамках детали
            entity.HasIndex(e => new { e.PartId, e.SequenceNumber })
                .IsUnique();

            entity.ToTable("PartOperations");
        });

        // ===== Конфигурация ProductionPlan =====
        modelBuilder.Entity<ProductionPlan>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.PeriodStart)
                .IsRequired();

            entity.Property(e => e.PeriodEnd)
                .IsRequired();

            entity.Property(e => e.Status)
                .IsRequired()
                .HasDefaultValue(ProductionPlanStatus.Draft)
                .HasConversion<int>();

            entity.Property(e => e.Kind)
                .IsRequired()
                .HasDefaultValue(ProductionPlanKind.Manual)
                .HasConversion<int>();

            entity.Property(e => e.Notes)
                .HasMaxLength(2000);

            entity.HasMany(e => e.Items)
                .WithOne(i => i.ProductionPlan)
                .HasForeignKey(i => i.ProductionPlanId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.ToTable("ProductionPlans");
        });

        // ===== Конфигурация ProductionPlanItem =====
        modelBuilder.Entity<ProductionPlanItem>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Quantity)
                .IsRequired();

            entity.Property(e => e.SourceRequirementId);

            entity.Property(e => e.SourcePositionId);

            entity.Property(e => e.ShipmentDate);

            entity.Property(e => e.Priority)
                .IsRequired()
                .HasDefaultValue(2);

            entity.HasOne(e => e.ProductionPlan)
                .WithMany(p => p.Items)
                .HasForeignKey(e => e.ProductionPlanId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Part)
                .WithMany()
                .HasForeignKey(e => e.PartId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.Complectation)
                .WithMany()
                .HasForeignKey(e => e.ComplectationId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasMany(e => e.PlannedOperations)
                .WithOne(o => o.ProductionPlanItem)
                .HasForeignKey(o => o.ProductionPlanItemId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(e => new { e.ProductionPlanId, e.PartId, e.ComplectationId })
                .IsUnique();

            entity.ToTable("ProductionPlanItems");
        });

        // ===== Конфигурация PlannedOperation =====
        modelBuilder.Entity<PlannedOperation>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.PlannedQuantity)
                .IsRequired()
                .HasDefaultValue(0);

            entity.Property(e => e.PlannedHours)
                .HasPrecision(10, 2)
                .IsRequired();

            entity.Property(e => e.Status)
                .IsRequired()
                .HasDefaultValue(PlannedOperationStatus.Pending)
                .HasConversion<int>();

            entity.Property(e => e.ActualHours)
                .HasPrecision(10, 2);

            entity.Property(e => e.CompletedAt);

            entity.Property(e => e.SkipReason)
                .HasMaxLength(1000);

            entity.HasOne(e => e.ProductionPlanItem)
                .WithMany(i => i.PlannedOperations)
                .HasForeignKey(e => e.ProductionPlanItemId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.PartOperation)
                .WithMany()
                .HasForeignKey(e => e.PartOperationId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.Brigade)
                .WithMany()
                .HasForeignKey(e => e.BrigadeId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(e => e.ProductionPlanItemId);

            entity.ToTable("PlannedOperations");
        });

        // ===== Конфигурация OperationProgressEntry =====
        modelBuilder.Entity<OperationProgressEntry>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.EntryDate)
                .IsRequired();

            entity.Property(e => e.Quantity)
                .IsRequired();

            entity.Property(e => e.Hours)
                .HasPrecision(10, 2)
                .IsRequired();

            entity.Property(e => e.Notes)
                .HasMaxLength(1000);

            entity.Property(e => e.UserId)
                .HasMaxLength(450)
                .IsRequired();

            entity.Property(e => e.CreatedAt)
                .IsRequired();

            entity.HasOne(e => e.PlannedOperation)
                .WithMany(o => o.ProgressEntries)
                .HasForeignKey(e => e.PlannedOperationId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(e => e.PlannedOperationId);
            entity.HasIndex(e => e.EntryDate);

            entity.ToTable("OperationProgressEntries");
        });

        // ===== Конфигурация BrigadeWarehouse =====
        modelBuilder.Entity<BrigadeWarehouse>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Name)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(e => e.IsActive)
                .IsRequired()
                .HasDefaultValue(true);

            entity.HasOne(e => e.Brigade)
                .WithOne(b => b.Warehouse)
                .HasForeignKey<BrigadeWarehouse>(e => e.BrigadeId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(e => e.BrigadeId)
                .IsUnique();

            entity.ToTable("BrigadeWarehouses");
        });

        // ===== Конфигурация BrigadeStockItem =====
        modelBuilder.Entity<BrigadeStockItem>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Quantity)
                .IsRequired();

            entity.Property(e => e.Kind)
                .IsRequired()
                .HasConversion<int>()
                .HasDefaultValue(BrigadeStockKind.SemiFinished);

            entity.Property(e => e.LastModifiedDate)
                .IsRequired();

            entity.HasOne(e => e.BrigadeWarehouse)
                .WithMany(w => w.StockItems)
                .HasForeignKey(e => e.BrigadeWarehouseId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Part)
                .WithMany()
                .HasForeignKey(e => e.PartId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(e => new { e.BrigadeWarehouseId, e.PartId, e.Kind })
                .IsUnique();

            entity.ToTable("BrigadeStockItems");
        });

        // ===== Конфигурация BrigadeTransfer =====
        modelBuilder.Entity<BrigadeTransfer>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Quantity)
                .IsRequired();

            entity.Property(e => e.Kind)
                .IsRequired()
                .HasConversion<int>();

            entity.Property(e => e.UserId)
                .HasMaxLength(450)
                .IsRequired();

            entity.Property(e => e.Notes)
                .HasMaxLength(1000);

            entity.Property(e => e.IsReversed)
                .IsRequired()
                .HasDefaultValue(false);

            entity.HasOne(e => e.Part)
                .WithMany()
                .HasForeignKey(e => e.PartId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.FromBrigadeWarehouse)
                .WithMany()
                .HasForeignKey(e => e.FromBrigadeWarehouseId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.ToBrigadeWarehouse)
                .WithMany()
                .HasForeignKey(e => e.ToBrigadeWarehouseId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.ProductionPlan)
                .WithMany()
                .HasForeignKey(e => e.ProductionPlanId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(e => e.PlannedOperation)
                .WithMany()
                .HasForeignKey(e => e.PlannedOperationId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(e => e.OperationProgressEntry)
                .WithMany()
                .HasForeignKey(e => e.OperationProgressEntryId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(e => e.PartId);
            entity.HasIndex(e => e.TransferDate);
            entity.HasIndex(e => e.OperationProgressEntryId);

            entity.ToTable("BrigadeTransfers");
        });

        // ===== Конфигурация OperationProgressAudit =====
        modelBuilder.Entity<OperationProgressAudit>(entity =>
        {
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Action)
                .IsRequired()
                .HasConversion<int>();

            entity.Property(e => e.OldHours)
                .HasPrecision(10, 2);

            entity.Property(e => e.NewHours)
                .HasPrecision(10, 2);

            entity.Property(e => e.UserId)
                .HasMaxLength(450)
                .IsRequired();

            entity.Property(e => e.Reason)
                .HasMaxLength(1000);

            entity.HasOne(e => e.PlannedOperation)
                .WithMany()
                .HasForeignKey(e => e.PlannedOperationId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(e => e.PlannedOperationId);
            entity.HasIndex(e => e.ChangedAt);

            entity.ToTable("OperationProgressAudits");
        });

    }
}
