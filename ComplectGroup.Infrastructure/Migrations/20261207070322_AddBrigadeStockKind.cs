using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ComplectGroup.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddBrigadeStockKind : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BrigadeStockItems_BrigadeWarehouseId_PartId",
                table: "BrigadeStockItems");

            migrationBuilder.AddColumn<int>(
                name: "Kind",
                table: "BrigadeStockItems",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_BrigadeStockItems_BrigadeWarehouseId_PartId_Kind",
                table: "BrigadeStockItems",
                columns: new[] { "BrigadeWarehouseId", "PartId", "Kind" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BrigadeStockItems_BrigadeWarehouseId_PartId_Kind",
                table: "BrigadeStockItems");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "BrigadeStockItems");

            migrationBuilder.CreateIndex(
                name: "IX_BrigadeStockItems_BrigadeWarehouseId_PartId",
                table: "BrigadeStockItems",
                columns: new[] { "BrigadeWarehouseId", "PartId" },
                unique: true);
        }
    }
}
