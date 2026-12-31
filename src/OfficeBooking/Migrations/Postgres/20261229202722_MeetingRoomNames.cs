using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OfficeBooking.Migrations.Postgres
{
    /// <inheritdoc />
    public partial class MeetingRoomNames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"Name\" = 'Meeting Room A', \"NameZh\" = '会议室 A' WHERE \"Name\" IN ('Meeting room Spruce', '云杉会议室') AND NOT EXISTS (SELECT 1 FROM \"Resources\" WHERE \"Name\" = 'Meeting Room A');");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"Name\" = 'Meeting Room B', \"NameZh\" = '会议室 B' WHERE \"Name\" IN ('Meeting room Birch', '白桦会议室') AND NOT EXISTS (SELECT 1 FROM \"Resources\" WHERE \"Name\" = 'Meeting Room B');");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"IsActive\" = FALSE WHERE \"Name\" IN ('Meeting room Pine', 'Quiet room', '松树会议室', '静音室');");


        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
