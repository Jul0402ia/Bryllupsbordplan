using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bryllupsbordplan.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class DecorationDimensions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DepthCm",
                table: "Decorations",
                type: "INTEGER",
                nullable: false,
                defaultValue: 25);

            migrationBuilder.AddColumn<int>(
                name: "WidthCm",
                table: "Decorations",
                type: "INTEGER",
                nullable: false,
                defaultValue: 25);

            // Old decorations used a fixed size based on their kind, regardless of rotation.
            migrationBuilder.Sql("""
                WITH PreviousSizes(Kind, WidthCm, DepthCm) AS (
                    VALUES (1, 88, 84), (2, 218, 106), (3, 105, 115), (4, 168, 34), (5, 245, 138)
                )
                UPDATE Decorations
                SET WidthCm = PreviousSizes.WidthCm, DepthCm = PreviousSizes.DepthCm
                FROM PreviousSizes WHERE Decorations.Kind = PreviousSizes.Kind;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DepthCm",
                table: "Decorations");

            migrationBuilder.DropColumn(
                name: "WidthCm",
                table: "Decorations");
        }
    }
}
