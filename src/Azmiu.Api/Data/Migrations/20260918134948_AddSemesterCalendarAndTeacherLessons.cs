using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Azmiu.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSemesterCalendarAndTeacherLessons : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "TeacherId",
                table: "Lessons",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Holidays",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Holidays", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Lessons_TeacherId",
                table: "Lessons",
                column: "TeacherId");

            migrationBuilder.CreateIndex(
                name: "IX_Holidays_StartDate",
                table: "Holidays",
                column: "StartDate");

            migrationBuilder.AddForeignKey(
                name: "FK_Lessons_AspNetUsers_TeacherId",
                table: "Lessons",
                column: "TeacherId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            // Müəllimlərin bu vaxta qədər yazdığı elanlar «Tələbə elanı» (Source=1) kimi saxlanılırdı — onlar indi
            // «Müəllim elanı»dır (Source=2). Universitet lentində tələbə kateqoriyası olmur: «Kitab və material»
            // «Tədris»ə, qalanları «Ümumi»yə keçir («Tədbir» hər iki siyahıda var, qalır).
            migrationBuilder.Sql("""
                UPDATE "Announcements" AS a
                SET "Source" = 2,
                    "ContactInfo" = NULL,
                    "Category" = CASE a."Category" WHEN 12 THEN 1 WHEN 10 THEN 0 WHEN 11 THEN 0 WHEN 13 THEN 0 WHEN 14 THEN 0 ELSE a."Category" END
                WHERE a."Source" = 1
                  AND EXISTS (
                      SELECT 1 FROM "AspNetUserRoles" ur
                      JOIN "AspNetRoles" r ON r."Id" = ur."RoleId"
                      WHERE ur."UserId" = a."AuthorId" AND r."Name" = 'Teacher');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Köhnə kod Source=2-ni tanımır; müəllim elanları yenə tələbə elanı kimi görünür (kateqoriya geri qaytarılmır).
            migrationBuilder.Sql("""UPDATE "Announcements" SET "Source" = 1 WHERE "Source" = 2;""");

            migrationBuilder.DropForeignKey(
                name: "FK_Lessons_AspNetUsers_TeacherId",
                table: "Lessons");

            migrationBuilder.DropTable(
                name: "Holidays");

            migrationBuilder.DropIndex(
                name: "IX_Lessons_TeacherId",
                table: "Lessons");

            migrationBuilder.DropColumn(
                name: "TeacherId",
                table: "Lessons");
        }
    }
}
