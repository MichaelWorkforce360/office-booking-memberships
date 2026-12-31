using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OfficeBooking.Migrations.Postgres
{
    /// <inheritdoc />
    public partial class HotDeskNames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"Name\" = 'Hot Desk A1' WHERE \"Name\" = 'Desk A1' AND NOT EXISTS (SELECT 1 FROM \"Resources\" WHERE \"Name\" = 'Hot Desk A1');");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"NameZh\" = '流动工位 A1' WHERE \"Name\" = 'Hot Desk A1' AND \"NameZh\" = '工位 A1';");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"Name\" = 'Hot Desk A2' WHERE \"Name\" = 'Desk A2' AND NOT EXISTS (SELECT 1 FROM \"Resources\" WHERE \"Name\" = 'Hot Desk A2');");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"NameZh\" = '流动工位 A2' WHERE \"Name\" = 'Hot Desk A2' AND \"NameZh\" = '工位 A2';");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"Name\" = 'Hot Desk A3' WHERE \"Name\" = 'Desk A3' AND NOT EXISTS (SELECT 1 FROM \"Resources\" WHERE \"Name\" = 'Hot Desk A3');");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"NameZh\" = '流动工位 A3' WHERE \"Name\" = 'Hot Desk A3' AND \"NameZh\" = '工位 A3';");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"Name\" = 'Hot Desk A4' WHERE \"Name\" = 'Desk A4' AND NOT EXISTS (SELECT 1 FROM \"Resources\" WHERE \"Name\" = 'Hot Desk A4');");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"NameZh\" = '流动工位 A4' WHERE \"Name\" = 'Hot Desk A4' AND \"NameZh\" = '工位 A4';");


        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
