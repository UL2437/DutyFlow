using System.Globalization;

namespace DutyFlow;

internal static class Lunar
{
    static readonly ChineseLunisolarCalendar Calendar=new();
    static readonly string[] Months=["正","二","三","四","五","六","七","八","九","十","冬","腊"];
    static readonly string[] Days=[
        "初一","初二","初三","初四","初五","初六","初七","初八","初九","初十",
        "十一","十二","十三","十四","十五","十六","十七","十八","十九","二十",
        "廿一","廿二","廿三","廿四","廿五","廿六","廿七","廿八","廿九","三十"];

    public static string Label(DateOnly day,bool full=false)
    {
        var dt=day.ToDateTime(TimeOnly.MinValue);
        if (dt<Calendar.MinSupportedDateTime || dt>Calendar.MaxSupportedDateTime) return "";
        int date=Calendar.GetDayOfMonth(dt);
        if (!full && date!=1) return Days[date-1];
        int month=Calendar.GetMonth(dt);
        int leap=Calendar.GetLeapMonth(Calendar.GetYear(dt));
        string prefix=month==leap ? "闰" : "";
        if (leap>0 && month>=leap) month--;
        return prefix+Months[month-1]+"月"+(full ? Days[date-1] : "");
    }
}
