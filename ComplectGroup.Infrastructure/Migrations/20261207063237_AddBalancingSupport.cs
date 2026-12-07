using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ComplectGroup.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddBalancingSupport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ProductionPlanItems_ProductionPlanId",
                table: "ProductionPlanItems");

            migrationBuilder.AddColumn<int>(
                name: "Kind",
                table: "ProductionPlans",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ComplectationId",
                table: "ProductionPlanItems",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ShipmentDate",
                table: "ProductionPlanItems",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SourcePositionId",
                table: "ProductionPlanItems",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Headcount",
                table: "Brigades",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "OperationGroupId",
                table: "Brigades",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ShiftMinutes",
                table: "Brigades",
                type: "INTEGER",
                nullable: false,
                defaultValue: 480);

            migrationBuilder.AddColumn<int>(
                name: "ShiftsPerDay",
                table: "Brigades",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "WorkingDaysPerWeek",
                table: "Brigades",
                type: "INTEGER",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.CreateIndex(
                name: "IX_ProductionPlanItems_ComplectationId",
                table: "ProductionPlanItems",
                column: "ComplectationId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductionPlanItems_ProductionPlanId_PartId_ComplectationId",
                table: "ProductionPlanItems",
                columns: new[] { "ProductionPlanId", "PartId", "ComplectationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Brigades_OperationGroupId",
                table: "Brigades",
                column: "OperationGroupId");

            migrationBuilder.AddForeignKey(
                name: "FK_Brigades_OperationGroups_OperationGroupId",
                table: "Brigades",
                column: "OperationGroupId",
                principalTable: "OperationGroups",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductionPlanItems_Complectations_ComplectationId",
                table: "ProductionPlanItems",
                column: "ComplectationId",
                principalTable: "Complectations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Brigades_OperationGroups_OperationGroupId",
                table: "Brigades");

            migrationBuilder.DropForeignKey(
                name: "FK_ProductionPlanItems_Complectations_ComplectationId",
                table: "ProductionPlanItems");

            migrationBuilder.DropIndex(
                name: "IX_ProductionPlanItems_ComplectationId",
                table: "ProductionPlanItems");

            migrationBuilder.DropIndex(
                name: "IX_ProductionPlanItems_ProductionPlanId_PartId_ComplectationId",
                table: "ProductionPlanItems");

            migrationBuilder.DropIndex(
                name: "IX_Brigades_OperationGroupId",
                table: "Brigades");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "ProductionPlans");

            migrationBuilder.DropColumn(
                name: "ComplectationId",
                table: "ProductionPlanItems");

            migrationBuilder.DropColumn(
                name: "ShipmentDate",
                table: "ProductionPlanItems");

            migrationBuilder.DropColumn(
                name: "SourcePositionId",
                table: "ProductionPlanItems");

            migrationBuilder.DropColumn(
                name: "Headcount",
                table: "Brigades");

            migrationBuilder.DropColumn(
                name: "OperationGroupId",
                table: "Brigades");

            migrationBuilder.DropColumn(
                name: "ShiftMinutes",
                table: "Brigades");

            migrationBuilder.DropColumn(
                name: "ShiftsPerDay",
                table: "Brigades");

            migrationBuilder.DropColumn(
                name: "WorkingDaysPerWeek",
                table: "Brigades");

            migrationBuilder.CreateIndex(
                name: "IX_ProductionPlanItems_ProductionPlanId",
                table: "ProductionPlanItems",
                column: "ProductionPlanId");
        }
    }
}
