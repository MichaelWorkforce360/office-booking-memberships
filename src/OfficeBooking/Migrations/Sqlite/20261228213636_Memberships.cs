using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OfficeBooking.Migrations.Sqlite
{
    /// <inheritdoc />
    public partial class Memberships : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Memberships",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ResourceId = table.Column<int>(type: "INTEGER", nullable: false),
                    MemberId = table.Column<int>(type: "INTEGER", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Months = table.Column<int>(type: "INTEGER", nullable: false),
                    IsExclusive = table.Column<bool>(type: "INTEGER", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CancelledUtc = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Memberships", x => x.Id);
                    table.CheckConstraint("CK_Memberships_Dates", "\"EndDate\" >= \"StartDate\"");
                    table.ForeignKey(
                        name: "FK_Memberships_Resources_ResourceId",
                        column: x => x.ResourceId,
                        principalTable: "Resources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Memberships_Users_MemberId",
                        column: x => x.MemberId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Memberships_MemberId",
                table: "Memberships",
                column: "MemberId");

            migrationBuilder.CreateIndex(
                name: "IX_Memberships_ResourceId_StartDate",
                table: "Memberships",
                columns: new[] { "ResourceId", "StartDate" });

            migrationBuilder.Sql(
                """
                CREATE TRIGGER membership_overlap_insert BEFORE INSERT ON "Memberships"
                WHEN NEW."Status" = 0 AND NEW."IsExclusive"
                BEGIN
                    SELECT RAISE(ABORT, 'membership_overlap')
                    WHERE EXISTS (
                        SELECT 1 FROM "Memberships" m
                        WHERE m."ResourceId" = NEW."ResourceId" AND m."Status" = 0 AND m."IsExclusive" AND m."Id" IS NOT NEW."Id"
                            AND m."StartDate" <= NEW."EndDate" AND NEW."StartDate" <= m."EndDate");
                END;
                """);
            migrationBuilder.Sql(
                """
                CREATE TRIGGER membership_overlap_update BEFORE UPDATE OF "ResourceId", "StartDate", "EndDate", "Status", "IsExclusive" ON "Memberships"
                WHEN NEW."Status" = 0 AND NEW."IsExclusive"
                BEGIN
                    SELECT RAISE(ABORT, 'membership_overlap')
                    WHERE EXISTS (
                        SELECT 1 FROM "Memberships" m
                        WHERE m."ResourceId" = NEW."ResourceId" AND m."Status" = 0 AND m."IsExclusive" AND m."Id" IS NOT NEW."Id"
                            AND m."StartDate" <= NEW."EndDate" AND NEW."StartDate" <= m."EndDate");
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS membership_overlap_insert;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS membership_overlap_update;");

            migrationBuilder.DropTable(
                name: "Memberships");
        }
    }
}
