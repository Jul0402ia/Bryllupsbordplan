using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bryllupsbordplan.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class TableColorsAndRows : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Color",
                table: "Tables",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TableLinks",
                columns: table => new
                {
                    LeftTableId = table.Column<Guid>(type: "TEXT", nullable: false),
                    RightTableId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TableLinks", x => x.LeftTableId);
                    table.CheckConstraint("DifferentTables", "LeftTableId <> RightTableId");
                    table.ForeignKey(
                        name: "FK_TableLinks_Tables_LeftTableId",
                        column: x => x.LeftTableId,
                        principalTable: "Tables",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TableLinks_Tables_RightTableId",
                        column: x => x.RightTableId,
                        principalTable: "Tables",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TableLinks_RightTableId",
                table: "TableLinks",
                column: "RightTableId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TableLinks");

            migrationBuilder.DropColumn(
                name: "Color",
                table: "Tables");
        }
    }
}
