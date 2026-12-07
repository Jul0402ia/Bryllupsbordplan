using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bryllupsbordplan.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RoomDimensions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DepthCm",
                table: "RoomSettings",
                type: "INTEGER",
                nullable: false,
                defaultValue: 800);

            migrationBuilder.AddColumn<int>(
                name: "WidthCm",
                table: "RoomSettings",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1280);

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DepthCm",
                table: "RoomSettings");

            migrationBuilder.DropColumn(
                name: "WidthCm",
                table: "RoomSettings");
        }
    }
}
