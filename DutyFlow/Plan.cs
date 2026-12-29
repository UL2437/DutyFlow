using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DutyFlow;

public sealed record DutyIndex(DateOnly Date, int Position);

public sealed record Plan
{
    public string[] Names { get; init; } = [];
    public int Count { get; init; } = 2;
    public DateOnly Start { get; init; } = DateOnly.FromDateTime(DateTime.Today);
    public HashSet<DayOfWeek> Weekly { get; init; } = [DayOfWeek.Sunday];
    public HashSet<DateOnly> Off { get; init; } = [];
    public HashSet<DateOnly> On { get; init; } = [];
    public DutyIndex? Anchor { get; init; }
    // 临时名单按姓名保存，不随普通名单的插入、重排而改变。
    public Dictionary<DateOnly,string[]> Temporary { get; init; } = [];
    public bool ShowLunar { get; init; } = true;
    public bool Enabled { get; init; }
    public TimeOnly[] Times { get; init; } = [new(7, 20), new(17, 30)];

    public bool Rest(DateOnly d) => Off.Contains(d) || (Weekly.Contains(d.DayOfWeek) && !On.Contains(d));
    public bool IsTemporary(DateOnly d) => d>=Start && !Rest(d) && Temporary.ContainsKey(d);

    public static Plan Read(string json, DateOnly today, out bool multiple)
    {
        using var doc=JsonDocument.Parse(json);
        var plan=doc.RootElement.Deserialize<Plan>() ?? throw new FormatException("无法读取排班配置。");
        multiple=false;
        if (doc.RootElement.TryGetProperty("Indices",out var legacy))
        {
            var entries=legacy.Deserialize<Dictionary<DateOnly,int>>() ?? [];
            multiple=entries.Count>1;
            if (plan.Anchor==null)
            {
                var choices=entries.Where(x=>x.Key>=plan.Start && x.Value>=1 && x.Value<=plan.Names.Length)
                    .Select(x=>new DutyIndex(x.Key,x.Value)).OrderBy(x=>x.Date).ToArray();
                plan=plan with { Anchor=choices.LastOrDefault(x=>x.Date<=today) ?? choices.FirstOrDefault() };
            }
        }
        plan.Validate();
        return plan;
    }

    // 只计算 [起始日, 当天) 内有效天数。整周、零散天、例外日期分别计数。
    public int Elapsed(DateOnly d)
    {
        if (d <= Start) return 0;
        int days = d.DayNumber - Start.DayNumber;
        int result = days / 7 * (7 - Weekly.Count);
        for (int i = 0; i < days % 7; i++)
            if (!Weekly.Contains(Start.AddDays(i).DayOfWeek)) result++;
        result -= Off.Count(x => Start <= x && x < d && !Weekly.Contains(x.DayOfWeek));
        result += On.Count(x => Start <= x && x < d && Weekly.Contains(x.DayOfWeek));
        result -= Temporary.Keys.Count(x => Start <= x && x < d && !Rest(x));
        return result;
    }

    public DateOnly? NextRotation(DateOnly from)
    {
        var day=from<Start ? Start : from;
        while (Rest(day) || IsTemporary(day))
        {
            if(day==DateOnly.MaxValue) return null;
            day=day.AddDays(1);
        }
        return day;
    }

    public int FirstIndex(DateOnly d)
    {
        if (Names.Length == 0 || d < Start || Rest(d) || IsTemporary(d)) return 0;
        var anchor = Start;
        int first = 1;
        if (Anchor is { } entry && entry.Date>=Start && entry.Date<=d)
        {
            anchor=entry.Date;
            first=entry.Position;
        }
        // 休息日没有消耗名额，因此在休息日指定的序号会顺延。
        long passed = Elapsed(d) - Elapsed(anchor);
        return (int)((first - 1 + passed * Count) % Names.Length) + 1;
    }

    public string[] People(DateOnly d)
    {
        if (IsTemporary(d)) return [..Temporary[d]];
        int offset = FirstIndex(d) - 1;
        if (offset < 0) return [];
        return Enumerable.Range(0, Count).Select(i => Names[(offset + i) % Names.Length]).ToArray();
    }

    public string Label(DateOnly d) => d < Start ? "尚未开始" : Rest(d) ? "休息" :
        Names.Length == 0 ? "请先导入名单" : (IsTemporary(d) ? "临时 · " : "")+string.Join("、", People(d));

    public void Validate()
    {
        if (Names.Length == 0 || Names.Any(string.IsNullOrWhiteSpace)) throw new FormatException("请先填入名单。");
        if (Count < 1 || Count > Names.Length) throw new FormatException("每天人数应在 1 到名单人数之间。");
        foreach (var (date,people) in Temporary)
            if (people is not { Length: > 0 } || people.Any(string.IsNullOrWhiteSpace))
                throw new FormatException($"{date:yyyy-MM-dd} 的临时名单为空。");
        if (Anchor is { } entry && (entry.Position < 1 || entry.Position > Names.Length))
            throw new FormatException($"{entry.Date:yyyy-MM-dd} 的索引应为 1 至 {Names.Length}，请修改或恢复自动。");
        if (Weekly.Count >= 7 || Weekly.Any(x => !Enum.IsDefined(x))) throw new FormatException("每周至少保留一个值日时间。");
        if (Off.Overlaps(On)) throw new FormatException("同一天不能同时放假和补课。");
        if (Enabled && Times.Length == 0) throw new FormatException("请设置至少一个提醒时间。");
    }

    public static TimeOnly[] ParseTimes(string text) =>
        Regex.Split(text.Trim().Replace('：', ':'), @"[\s,，、;；]+").Where(x => x.Length > 0)
        .Select(x => TimeOnly.TryParseExact(x, "H:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)
            ? t : throw new FormatException($"时间「{x}」无效，请使用 07:20 这样的格式。"))
        .Distinct().Order().ToArray();

    public string? Due(DateTime now)
    {
        var day = DateOnly.FromDateTime(now);
        if (!Enabled || !Times.Contains(new TimeOnly(now.Hour, now.Minute)) || People(day).Length == 0) return null;
        return now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture);
    }
}

internal static class Holidays
{
    // 国务院办公厅公布的放假调休区间，仅供勾选。调休上班日不强制学校补课。
    public static readonly (int Year, string Name, int Month, int From, int To)[] Ranges = [
        (2026,"元旦",1,1,3), (2026,"春节",2,15,23), (2026,"清明",4,4,6),
        (2026,"劳动节",5,1,5), (2026,"端午",6,19,21), (2026,"中秋",9,25,27), (2026,"国庆",10,1,7),
        (2027,"元旦",1,1,3), (2027,"春节",2,5,13), (2027,"清明",4,3,5),
        (2027,"劳动节",5,1,5), (2027,"端午",6,9,9), (2027,"中秋",9,15,15), (2027,"国庆",10,1,7)
    ];
}
