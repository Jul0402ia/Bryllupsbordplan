using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bryllupsbordplan.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ChairEdgeAngle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "EdgeAngle",
                table: "Seats",
                type: "REAL",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EdgeAngle",
                table: "Seats");
        }
    }
}
