

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoatchingManagement.Migrations
{
    /// <inheritdoc />
    public partial class PrepareddatabaseforEnrollmentandfeeStructure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Enrollment_Courses_CourseId",
                table: "Enrollment");

            migrationBuilder.DropForeignKey(
                name: "FK_Enrollment_Students_KeyYear_KeyMon_KeyNo",
                table: "Enrollment");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Enrollment",
                table: "Enrollment");

            migrationBuilder.DropColumn(
                name: "LeavingDate",
                table: "Enrollment");

            migrationBuilder.DropColumn(
                name: "LeavingReason",
                table: "Enrollment");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "Enrollment");

            migrationBuilder.DropColumn(
                name: "StartDate",
                table: "Enrollment");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "Enrollment");

            migrationBuilder.RenameTable(
                name: "Enrollment",
                newName: "Enrollments");

            migrationBuilder.RenameIndex(
                name: "IX_Enrollment_CourseId",
                table: "Enrollments",
                newName: "IX_Enrollments_CourseId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Enrollments",
                table: "Enrollments",
                columns: new[] { "KeyYear", "KeyMon", "KeyNo", "CourseId" });

            migrationBuilder.CreateTable(
                name: "EnrollmentSessions",
                columns: table => new
                {
                    SessionId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    KeyYear = table.Column<int>(type: "int", nullable: false),
                    KeyMon = table.Column<int>(type: "int", nullable: false),
                    KeyNo = table.Column<int>(type: "int", nullable: false),
                    CourseId = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "Active"),
                    LeavingReason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EnrollmentSessions", x => x.SessionId);
                    table.ForeignKey(
                        name: "FK_EnrollmentSessions_Enrollments_KeyYear_KeyMon_KeyNo_CourseId",
                        columns: x => new { x.KeyYear, x.KeyMon, x.KeyNo, x.CourseId },
                        principalTable: "Enrollments",
                        principalColumns: new[] { "KeyYear", "KeyMon", "KeyNo", "CourseId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StudentFeeLedgers",
                columns: table => new
                {
                    FeeLedgerId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SessionId = table.Column<int>(type: "int", nullable: true),
                    FeeMonth = table.Column<int>(type: "int", nullable: false),
                    FeeYear = table.Column<int>(type: "int", nullable: false),
                    TotalAmount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    CreatedAt = table.Column<DateOnly>(type: "date", nullable: false),
                    CourseFullName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Head = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    StudentFullName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentFeeLedgers", x => x.FeeLedgerId);
                    table.ForeignKey(
                        name: "FK_StudentFeeLedgers_EnrollmentSessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "EnrollmentSessions",
                        principalColumn: "SessionId",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "FeeTransactions",
                columns: table => new
                {
                    TransactionId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LedgerId = table.Column<int>(type: "int", nullable: false),
                    AmountPaid = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    PaymentDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PaymentMethod = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FeeTransactions", x => x.TransactionId);
                    table.ForeignKey(
                        name: "FK_FeeTransactions_StudentFeeLedgers_LedgerId",
                        column: x => x.LedgerId,
                        principalTable: "StudentFeeLedgers",
                        principalColumn: "FeeLedgerId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EnrollmentSessions_KeyYear_KeyMon_KeyNo_CourseId",
                table: "EnrollmentSessions",
                columns: new[] { "KeyYear", "KeyMon", "KeyNo", "CourseId" });

            migrationBuilder.CreateIndex(
                name: "IX_FeeTransactions_LedgerId",
                table: "FeeTransactions",
                column: "LedgerId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentFeeLedgers_SessionId_FeeMonth_FeeYear",
                table: "StudentFeeLedgers",
                columns: new[] { "SessionId", "FeeMonth", "FeeYear" },
                unique: true,
                filter: "[SessionId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_Enrollments_Courses_CourseId",
                table: "Enrollments",
                column: "CourseId",
                principalTable: "Courses",
                principalColumn: "CourseId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Enrollments_Students_KeyYear_KeyMon_KeyNo",
                table: "Enrollments",
                columns: new[] { "KeyYear", "KeyMon", "KeyNo" },
                principalTable: "Students",
                principalColumns: new[] { "KeyYear", "KeyMon", "KeyNo" },
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Enrollments_Courses_CourseId",
                table: "Enrollments");

            migrationBuilder.DropForeignKey(
                name: "FK_Enrollments_Students_KeyYear_KeyMon_KeyNo",
                table: "Enrollments");

            migrationBuilder.DropTable(
                name: "FeeTransactions");

            migrationBuilder.DropTable(
                name: "StudentFeeLedgers");

            migrationBuilder.DropTable(
                name: "EnrollmentSessions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Enrollments",
                table: "Enrollments");

            migrationBuilder.RenameTable(
                name: "Enrollments",
                newName: "Enrollment");

            migrationBuilder.RenameIndex(
                name: "IX_Enrollments_CourseId",
                table: "Enrollment",
                newName: "IX_Enrollment_CourseId");

            migrationBuilder.AddColumn<DateOnly>(
                name: "LeavingDate",
                table: "Enrollment",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LeavingReason",
                table: "Enrollment",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "Enrollment",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "StartDate",
                table: "Enrollment",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "Enrollment",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "Active");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Enrollment",
                table: "Enrollment",
                columns: new[] { "KeyYear", "KeyMon", "KeyNo", "CourseId" });

            migrationBuilder.AddForeignKey(
                name: "FK_Enrollment_Courses_CourseId",
                table: "Enrollment",
                column: "CourseId",
                principalTable: "Courses",
                principalColumn: "CourseId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Enrollment_Students_KeyYear_KeyMon_KeyNo",
                table: "Enrollment",
                columns: new[] { "KeyYear", "KeyMon", "KeyNo" },
                principalTable: "Students",
                principalColumns: new[] { "KeyYear", "KeyMon", "KeyNo" },
                onDelete: ReferentialAction.Cascade);
        }
    }
}
