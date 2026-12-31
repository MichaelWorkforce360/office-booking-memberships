using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OfficeBooking.Migrations.Postgres
{
    /// <inheritdoc />
    public partial class BritishColumbiaTime : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The office is in British Columbia. A time zone that an administrator has chosen stays.
            migrationBuilder.Sql(
                "UPDATE \"Settings\" SET \"TimeZoneId\" = 'America/Vancouver' WHERE \"TimeZoneId\" = 'Europe/Helsinki';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
