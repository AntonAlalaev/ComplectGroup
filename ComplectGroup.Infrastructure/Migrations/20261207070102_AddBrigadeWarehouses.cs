using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ComplectGroup.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddBrigadeWarehouses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BrigadeWarehouses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    BrigadeId = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BrigadeWarehouses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BrigadeWarehouses_Brigades_BrigadeId",
                        column: x => x.BrigadeId,
                        principalTable: "Brigades",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OperationProgressAudits",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    PlannedOperationId = table.Column<int>(type: "INTEGER", nullable: false),
                    OperationProgressEntryId = table.Column<int>(type: "INTEGER", nullable: true),
                    Action = table.Column<int>(type: "INTEGER", nullable: false),
                    EntryDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    OldQuantity = table.Column<int>(type: "INTEGER", nullable: false),
                    NewQuantity = table.Column<int>(type: "INTEGER", nullable: false),
                    OldHours = table.Column<decimal>(type: "TEXT", precision: 10, scale: 2, nullable: false),
                    NewHours = table.Column<decimal>(type: "TEXT", precision: 10, scale: 2, nullable: false),
                    UserId = table.Column<string>(type: "TEXT", maxLength: 450, nullable: false),
                    ChangedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OperationProgressAudits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OperationProgressAudits_PlannedOperations_PlannedOperationId",
                        column: x => x.PlannedOperationId,
                        principalTable: "PlannedOperations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BrigadeStockItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    BrigadeWarehouseId = table.Column<int>(type: "INTEGER", nullable: false),
                    PartId = table.Column<int>(type: "INTEGER", nullable: false),
                    Quantity = table.Column<int>(type: "INTEGER", nullable: false),
                    LastModifiedDate = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BrigadeStockItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BrigadeStockItems_BrigadeWarehouses_BrigadeWarehouseId",
                        column: x => x.BrigadeWarehouseId,
                        principalTable: "BrigadeWarehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BrigadeStockItems_Parts_PartId",
                        column: x => x.PartId,
                        principalTable: "Parts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BrigadeTransfers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TransferDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    PartId = table.Column<int>(type: "INTEGER", nullable: false),
                    Quantity = table.Column<int>(type: "INTEGER", nullable: false),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    FromBrigadeWarehouseId = table.Column<int>(type: "INTEGER", nullable: true),
                    ToBrigadeWarehouseId = table.Column<int>(type: "INTEGER", nullable: true),
                    ProductionPlanId = table.Column<int>(type: "INTEGER", nullable: true),
                    PlannedOperationId = table.Column<int>(type: "INTEGER", nullable: true),
                    OperationProgressEntryId = table.Column<int>(type: "INTEGER", nullable: true),
                    UserId = table.Column<string>(type: "TEXT", maxLength: 450, nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    IsReversed = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: false),
                    ReversedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ReversedBy = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BrigadeTransfers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BrigadeTransfers_BrigadeWarehouses_FromBrigadeWarehouseId",
                        column: x => x.FromBrigadeWarehouseId,
                        principalTable: "BrigadeWarehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BrigadeTransfers_BrigadeWarehouses_ToBrigadeWarehouseId",
                        column: x => x.ToBrigadeWarehouseId,
                        principalTable: "BrigadeWarehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BrigadeTransfers_OperationProgressEntries_OperationProgressEntryId",
                        column: x => x.OperationProgressEntryId,
                        principalTable: "OperationProgressEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_BrigadeTransfers_Parts_PartId",
                        column: x => x.PartId,
                        principalTable: "Parts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BrigadeTransfers_PlannedOperations_PlannedOperationId",
                        column: x => x.PlannedOperationId,
                        principalTable: "PlannedOperations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_BrigadeTransfers_ProductionPlans_ProductionPlanId",
                        column: x => x.ProductionPlanId,
                        principalTable: "ProductionPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BrigadeStockItems_BrigadeWarehouseId_PartId",
                table: "BrigadeStockItems",
                columns: new[] { "BrigadeWarehouseId", "PartId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BrigadeStockItems_PartId",
                table: "BrigadeStockItems",
                column: "PartId");

            migrationBuilder.CreateIndex(
                name: "IX_BrigadeTransfers_FromBrigadeWarehouseId",
                table: "BrigadeTransfers",
                column: "FromBrigadeWarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_BrigadeTransfers_OperationProgressEntryId",
                table: "BrigadeTransfers",
                column: "OperationProgressEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_BrigadeTransfers_PartId",
                table: "BrigadeTransfers",
                column: "PartId");

            migrationBuilder.CreateIndex(
                name: "IX_BrigadeTransfers_PlannedOperationId",
                table: "BrigadeTransfers",
                column: "PlannedOperationId");

            migrationBuilder.CreateIndex(
                name: "IX_BrigadeTransfers_ProductionPlanId",
                table: "BrigadeTransfers",
                column: "ProductionPlanId");

            migrationBuilder.CreateIndex(
                name: "IX_BrigadeTransfers_ToBrigadeWarehouseId",
                table: "BrigadeTransfers",
                column: "ToBrigadeWarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_BrigadeTransfers_TransferDate",
                table: "BrigadeTransfers",
                column: "TransferDate");

            migrationBuilder.CreateIndex(
                name: "IX_BrigadeWarehouses_BrigadeId",
                table: "BrigadeWarehouses",
                column: "BrigadeId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OperationProgressAudits_ChangedAt",
                table: "OperationProgressAudits",
                column: "ChangedAt");

            migrationBuilder.CreateIndex(
                name: "IX_OperationProgressAudits_PlannedOperationId",
                table: "OperationProgressAudits",
                column: "PlannedOperationId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BrigadeStockItems");

            migrationBuilder.DropTable(
                name: "BrigadeTransfers");

            migrationBuilder.DropTable(
                name: "OperationProgressAudits");

            migrationBuilder.DropTable(
                name: "BrigadeWarehouses");
        }
    }
}
