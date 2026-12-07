using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bryllupsbordplan.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class GuestNeedColors : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Color",
                table: "GuestNeeds",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Color",
                table: "GuestNeeds");
        }
    }
}
