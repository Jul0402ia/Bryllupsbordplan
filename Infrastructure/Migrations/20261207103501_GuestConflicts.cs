using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Bryllupsbordplan.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class GuestConflicts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "GuestConflicts",
                columns: table => new
                {
                    FirstGuestId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SecondGuestId = table.Column<Guid>(type: "TEXT", nullable: false),
                    MinimumBetween = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GuestConflicts", x => new { x.FirstGuestId, x.SecondGuestId });
                    table.CheckConstraint("DifferentGuests", "FirstGuestId <> SecondGuestId");
                    table.CheckConstraint("NonnegativeDistance", "MinimumBetween >= 0");
                    table.ForeignKey(
                        name: "FK_GuestConflicts_Guests_FirstGuestId",
                        column: x => x.FirstGuestId,
                        principalTable: "Guests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_GuestConflicts_Guests_SecondGuestId",
                        column: x => x.SecondGuestId,
                        principalTable: "Guests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GuestConflicts_SecondGuestId",
                table: "GuestConflicts",
                column: "SecondGuestId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GuestConflicts");
        }
    }
}
