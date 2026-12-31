using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OfficeBooking.Migrations.Postgres
{
    /// <inheritdoc />
    public partial class ChineseContent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DescriptionZh",
                table: "Resources",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LocationZh",
                table: "Resources",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NameZh",
                table: "Resources",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NameZh",
                table: "Equipment",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            // Chinese for the sample data and the standard plans that are there already.
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"NameZh\" = '云杉会议室' WHERE \"Name\" = 'Meeting room Spruce' AND \"NameZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"NameZh\" = '松树会议室' WHERE \"Name\" = 'Meeting room Pine' AND \"NameZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"NameZh\" = '白桦会议室' WHERE \"Name\" = 'Meeting room Birch' AND \"NameZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"NameZh\" = '静音室' WHERE \"Name\" = 'Quiet room' AND \"NameZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"NameZh\" = '公司货车' WHERE \"Name\" = 'Company van' AND \"NameZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"NameZh\" = '工位 A1' WHERE \"Name\" = 'Desk A1' AND \"NameZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"NameZh\" = '工位 A2' WHERE \"Name\" = 'Desk A2' AND \"NameZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"NameZh\" = '工位 A3' WHERE \"Name\" = 'Desk A3' AND \"NameZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"NameZh\" = '工位 A4' WHERE \"Name\" = 'Desk A4' AND \"NameZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"NameZh\" = '独立办公室 1' WHERE \"Name\" = 'Private Office 1' AND \"NameZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"NameZh\" = '独立办公室 2' WHERE \"Name\" = 'Private Office 2' AND \"NameZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"NameZh\" = '基础虚拟办公室 – $50/月' WHERE \"Name\" = 'Basic Virtual Office – $50/month' AND \"NameZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"NameZh\" = '进阶虚拟办公室 – $75/月' WHERE \"Name\" = 'Virtual Office Plus – $75/month' AND \"NameZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"NameZh\" = '流动工位单日通行证 – $25/天' WHERE \"Name\" = 'Hotdesk Day Pass – $25/day' AND \"NameZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"NameZh\" = '5 天流动工位通行证 – $90/周' WHERE \"Name\" = '5 Day Hotdesk Pass – $90/week' AND \"NameZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"NameZh\" = '10 天流动工位通行证 – $150/月' WHERE \"Name\" = '10 Day Hotdesk Pass – $150/month' AND \"NameZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"NameZh\" = '流动工位月卡 – $250/月' WHERE \"Name\" = 'Monthly Hotdesk – $250/month' AND \"NameZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"NameZh\" = '24/7 固定工位 – $350/月' WHERE \"Name\" = '24/7 Dedicated Desk – $350/month' AND \"NameZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"LocationZh\" = '2 楼' WHERE \"Location\" = '2nd floor' AND \"LocationZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"LocationZh\" = '1 楼' WHERE \"Location\" = '1st floor' AND \"LocationZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"LocationZh\" = '3 楼开放办公区' WHERE \"Location\" = '3rd floor, open office' AND \"LocationZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"LocationZh\" = '院内 4 号车位' WHERE \"Location\" = 'Yard, space 4' AND \"LocationZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"DescriptionZh\" = '朝向庭院的明亮会议室。' WHERE \"Description\" = 'Bright meeting room facing the courtyard.' AND \"DescriptionZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"DescriptionZh\" = '最大的房间：适合培训和客户活动。' WHERE \"Description\" = 'The largest room: training and customer events.' AND \"DescriptionZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"DescriptionZh\" = '适合打电话和专注工作。' WHERE \"Description\" = 'Phone calls and focused work.' AND \"DescriptionZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"DescriptionZh\" = '钥匙在前台领取，归还时请加满油。' WHERE \"Description\" = 'Keys from the reception. Refuel before returning.' AND \"DescriptionZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"DescriptionZh\" = '专业商务地址 · 邮件代收与通知 · 每月代收 2 个包裹 · 访客免费停车 3 小时' WHERE \"Description\" = 'Professional business address · Mail receiving and notification · 2 packages received per month · 3 hours free visitor parking' AND \"DescriptionZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"DescriptionZh\" = '包含基础版全部服务 · 每月 1 张流动工位单日通行证 · 每月额外代收 3 个包裹 · 基础行政服务（如复印）' WHERE \"Description\" = 'Everything in Basic · 1 hot desk day pass per month · 3 additional packages received per month · Basic admin tasks (for example copying)' AND \"DescriptionZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"DescriptionZh\" = '可使用 1 天 · 不含会议室时长 · 不含邮件及包裹代收 · 不含私人储物 · 不含 24/7 出入' WHERE \"Description\" = '1 access day · No meeting room hours · No mail or package receiving · No private storage · No 24/7 access' AND \"DescriptionZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"DescriptionZh\" = '可使用 5 天 · 不含会议室时长 · 不含邮件及包裹代收 · 不含私人储物 · 不含 24/7 出入' WHERE \"Description\" = '5 access days · No meeting room hours · No mail or package receiving · No private storage · No 24/7 access' AND \"DescriptionZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"DescriptionZh\" = '可使用 10 天 · 不含会议室时长 · 不含邮件及包裹代收 · 不含私人储物 · 不含 24/7 出入' WHERE \"Description\" = '10 access days · No meeting room hours · No mail or package receiving · No private storage · No 24/7 access' AND \"DescriptionZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"DescriptionZh\" = '不限次使用（30 天） · 每月 2 小时会议室 · 邮件及包裹代收 · 不含 24/7 出入' WHERE \"Description\" = 'Unlimited access (30 days) · 2 meeting room hours a month · Mail and package receiving · No 24/7 access' AND \"DescriptionZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Resources\" SET \"DescriptionZh\" = '专属固定工位 · 24/7 出入 · 每月 4 小时会议室 · 邮件及包裹代收 · 私人储物' WHERE \"Description\" = 'Your own reserved desk · 24/7 access · 4 meeting room hours a month · Mail and package receiving · Private storage' AND \"DescriptionZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Equipment\" SET \"NameZh\" = '显示屏' WHERE \"Name\" = 'Display screen' AND \"NameZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Equipment\" SET \"NameZh\" = '投影仪' WHERE \"Name\" = 'Projector' AND \"NameZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Equipment\" SET \"NameZh\" = '视频会议设备' WHERE \"Name\" = 'Video conferencing' AND \"NameZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Equipment\" SET \"NameZh\" = '白板' WHERE \"Name\" = 'Whiteboard' AND \"NameZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Equipment\" SET \"NameZh\" = '扩展坞' WHERE \"Name\" = 'Docking station' AND \"NameZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Equipment\" SET \"NameZh\" = '双显示器' WHERE \"Name\" = 'Two monitors' AND \"NameZh\" IS NULL;");
            migrationBuilder.Sql("UPDATE \"Equipment\" SET \"NameZh\" = '升降桌' WHERE \"Name\" = 'Height-adjustable desk' AND \"NameZh\" IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DescriptionZh",
                table: "Resources");

            migrationBuilder.DropColumn(
                name: "LocationZh",
                table: "Resources");

            migrationBuilder.DropColumn(
                name: "NameZh",
                table: "Resources");

            migrationBuilder.DropColumn(
                name: "NameZh",
                table: "Equipment");
        }
    }
}
