using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoatchingManagement.Migrations
{
    /// <inheritdoc />
    public partial class UpdaedIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StudentFeeLedgers_SessionId_FeeMonth_FeeYear",
                table: "StudentFeeLedgers");

            migrationBuilder.CreateIndex(
                name: "IX_StudentFeeLedgers_SessionId_FeeMonth_FeeYear_Head",
                table: "StudentFeeLedgers",
                columns: new[] { "SessionId", "FeeMonth", "FeeYear", "Head" },
                unique: true,
                filter: "[SessionId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StudentFeeLedgers_SessionId_FeeMonth_FeeYear_Head",
                table: "StudentFeeLedgers");

            migrationBuilder.CreateIndex(
                name: "IX_StudentFeeLedgers_SessionId_FeeMonth_FeeYear",
                table: "StudentFeeLedgers",
                columns: new[] { "SessionId", "FeeMonth", "FeeYear" },
                unique: true,
                filter: "[SessionId] IS NOT NULL");
        }
    }
}
