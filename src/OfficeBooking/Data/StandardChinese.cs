using OfficeBooking.Domain;

namespace OfficeBooking.Data;

/// <summary>Chinese texts of the sample data and of the standard Work Commons plans, for rows that are added new.</summary>
public static class StandardChinese
{
    private static readonly Dictionary<string, string> Names = new(StringComparer.Ordinal)
    {
        ["Meeting Room A"] = "会议室 A",
        ["Meeting room Pine"] = "松树会议室",
        ["Meeting Room B"] = "会议室 B",
        ["Quiet room"] = "静音室",
        ["Company van"] = "公司货车",
        ["Hot Desk A1"] = "流动工位 A1",
        ["Hot Desk A2"] = "流动工位 A2",
        ["Hot Desk A3"] = "流动工位 A3",
        ["Hot Desk A4"] = "流动工位 A4",
        ["Private Office 1"] = "独立办公室 1",
        ["Private Office 2"] = "独立办公室 2",
        ["Basic Virtual Office – $50/month"] = "基础虚拟办公室 – $50/月",
        ["Virtual Office Plus – $75/month"] = "进阶虚拟办公室 – $75/月",
        ["Hotdesk Day Pass – $25/day"] = "流动工位单日通行证 – $25/天",
        ["5 Day Hotdesk Pass – $90/week"] = "5 天流动工位通行证 – $90/周",
        ["10 Day Hotdesk Pass – $150/month"] = "10 天流动工位通行证 – $150/月",
        ["Monthly Hotdesk – $250/month"] = "流动工位月卡 – $250/月",
        ["24/7 Dedicated Desk – $350/month"] = "24/7 固定工位 – $350/月",
    };

    private static readonly Dictionary<string, string> Locations = new(StringComparer.Ordinal)
    {
        ["2nd floor"] = "2 楼",
        ["1st floor"] = "1 楼",
        ["3rd floor, open office"] = "3 楼开放办公区",
        ["Yard, space 4"] = "院内 4 号车位",
    };

    private static readonly Dictionary<string, string> Descriptions = new(StringComparer.Ordinal)
    {
        ["Bright meeting room facing the courtyard."] = "朝向庭院的明亮会议室。",
        ["The largest room: training and customer events."] = "最大的房间：适合培训和客户活动。",
        ["Phone calls and focused work."] = "适合打电话和专注工作。",
        ["Keys from the reception. Refuel before returning."] = "钥匙在前台领取，归还时请加满油。",
        ["Professional business address · Mail receiving and notification · 2 packages received per month · 3 hours free visitor parking"] = "专业商务地址 · 邮件代收与通知 · 每月代收 2 个包裹 · 访客免费停车 3 小时",
        ["Everything in Basic · 1 hot desk day pass per month · 3 additional packages received per month · Basic admin tasks (for example copying)"] = "包含基础版全部服务 · 每月 1 张流动工位单日通行证 · 每月额外代收 3 个包裹 · 基础行政服务（如复印）",
        ["1 access day · No meeting room hours · No mail or package receiving · No private storage · No 24/7 access"] = "可使用 1 天 · 不含会议室时长 · 不含邮件及包裹代收 · 不含私人储物 · 不含 24/7 出入",
        ["5 access days · No meeting room hours · No mail or package receiving · No private storage · No 24/7 access"] = "可使用 5 天 · 不含会议室时长 · 不含邮件及包裹代收 · 不含私人储物 · 不含 24/7 出入",
        ["10 access days · No meeting room hours · No mail or package receiving · No private storage · No 24/7 access"] = "可使用 10 天 · 不含会议室时长 · 不含邮件及包裹代收 · 不含私人储物 · 不含 24/7 出入",
        ["Unlimited access (30 days) · 2 meeting room hours a month · Mail and package receiving · No 24/7 access"] = "不限次使用（30 天） · 每月 2 小时会议室 · 邮件及包裹代收 · 不含 24/7 出入",
        ["Your own reserved desk · 24/7 access · 4 meeting room hours a month · Mail and package receiving · Private storage"] = "专属固定工位 · 24/7 出入 · 每月 4 小时会议室 · 邮件及包裹代收 · 私人储物",
    };

    private static readonly Dictionary<string, string> Equipment = new(StringComparer.Ordinal)
    {
        ["Display screen"] = "显示屏",
        ["Video conferencing"] = "视频会议设备",
        ["Height-adjustable desk"] = "升降桌",
    };

    public static void Fill(Resource resource)
    {
        ArgumentNullException.ThrowIfNull(resource);
        resource.NameZh ??= Names.GetValueOrDefault(resource.Name);
        resource.LocationZh ??= resource.Location is { } location ? Locations.GetValueOrDefault(location) : null;
        resource.DescriptionZh ??= resource.Description is { } description ? Descriptions.GetValueOrDefault(description) : null;
    }

    public static void Fill(EquipmentItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        item.NameZh ??= Equipment.GetValueOrDefault(item.Name);
    }
}
