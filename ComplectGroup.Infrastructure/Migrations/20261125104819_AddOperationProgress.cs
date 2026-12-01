using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ComplectGroup.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddOperationProgress : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PlannedQuantity",
                table: "PlannedOperations",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            // Заполняем плановое количество по существующим операциям из позиций плана
            migrationBuilder.Sql(
                "UPDATE PlannedOperations SET PlannedQuantity = COALESCE((SELECT Quantity FROM ProductionPlanItems WHERE ProductionPlanItems.Id = PlannedOperations.ProductionPlanItemId), 0);");

            migrationBuilder.CreateTable(
                name: "OperationProgressEntries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    PlannedOperationId = table.Column<int>(type: "INTEGER", nullable: false),
                    EntryDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Quantity = table.Column<int>(type: "INTEGER", nullable: false),
                    Hours = table.Column<decimal>(type: "TEXT", precision: 10, scale: 2, nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    UserId = table.Column<string>(type: "TEXT", maxLength: 450, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OperationProgressEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OperationProgressEntries_PlannedOperations_PlannedOperationId",
                        column: x => x.PlannedOperationId,
                        principalTable: "PlannedOperations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OperationProgressEntries_EntryDate",
                table: "OperationProgressEntries",
                column: "EntryDate");

            migrationBuilder.CreateIndex(
                name: "IX_OperationProgressEntries_PlannedOperationId",
                table: "OperationProgressEntries",
                column: "PlannedOperationId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OperationProgressEntries");

            migrationBuilder.DropColumn(
                name: "PlannedQuantity",
                table: "PlannedOperations");
        }
    }
}
