using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OfficeBooking.Migrations.Postgres
{
    /// <inheritdoc />
    public partial class RemoveUnofferedEquipment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM \"Equipment\" WHERE \"Name\" IN ('Two monitors', 'Whiteboard', 'Projector', '双显示器', '白板', '投影仪');");
            migrationBuilder.Sql("UPDATE \"UnavailablePeriods\" SET \"Reason\" = 'Equipment maintenance' WHERE \"Reason\" = 'Projector maintenance';");


        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
