using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ComplectGroup.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPartAssemblyPki : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DrawingCode",
                table: "Parts",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsPurchased",
                table: "Parts",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "DrawingCode",
                table: "Assemblies",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsPurchased",
                table: "Assemblies",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DrawingCode",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "IsPurchased",
                table: "Parts");

            migrationBuilder.DropColumn(
                name: "DrawingCode",
                table: "Assemblies");

            migrationBuilder.DropColumn(
                name: "IsPurchased",
                table: "Assemblies");
        }
    }
}
