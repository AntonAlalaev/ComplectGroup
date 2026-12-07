using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ComplectGroup.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddOperationGroups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "OperationGroupId",
                table: "OperationTypes",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OperationGroups",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OperationGroups", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OperationTypes_OperationGroupId",
                table: "OperationTypes",
                column: "OperationGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_OperationGroups_Name",
                table: "OperationGroups",
                column: "Name",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_OperationTypes_OperationGroups_OperationGroupId",
                table: "OperationTypes",
                column: "OperationGroupId",
                principalTable: "OperationGroups",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OperationTypes_OperationGroups_OperationGroupId",
                table: "OperationTypes");

            migrationBuilder.DropTable(
                name: "OperationGroups");

            migrationBuilder.DropIndex(
                name: "IX_OperationTypes_OperationGroupId",
                table: "OperationTypes");

            migrationBuilder.DropColumn(
                name: "OperationGroupId",
                table: "OperationTypes");
        }
    }
}
