using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HomeMenu.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddUserRole : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Role",
                table: "Users",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            // При обновлении старой базы сохраняем все записи и назначаем первого владельца.
            migrationBuilder.Sql("UPDATE Users SET Role = 1 WHERE Id = (SELECT MIN(Id) FROM Users)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Role",
                table: "Users");
        }
    }
}
