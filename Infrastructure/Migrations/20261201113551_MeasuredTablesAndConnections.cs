using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bryllupsbordplan.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MeasuredTablesAndConnections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LengthCm",
                table: "Tables",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Rotation",
                table: "Tables",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "WidthCm",
                table: "Tables",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TableConnections",
                columns: table => new
                {
                    FirstTableId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SecondTableId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TableConnections", x => new { x.FirstTableId, x.SecondTableId });
                    table.CheckConstraint("DifferentTables", "FirstTableId <> SecondTableId");
                    table.ForeignKey(
                        name: "FK_TableConnections_Tables_FirstTableId",
                        column: x => x.FirstTableId,
                        principalTable: "Tables",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TableConnections_Tables_SecondTableId",
                        column: x => x.SecondTableId,
                        principalTable: "Tables",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.Sql("""
                INSERT INTO TableConnections (FirstTableId, SecondTableId)
                SELECT LeftTableId, RightTableId FROM TableLinks
                """);
            migrationBuilder.DropTable(name: "TableLinks");

            migrationBuilder.CreateIndex(
                name: "IX_TableConnections_SecondTableId",
                table: "TableConnections",
                column: "SecondTableId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new NotSupportedException("The previous schema cannot represent measured, rotated or multi-sided table groups.");
    }
}
