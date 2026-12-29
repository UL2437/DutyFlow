namespace DutyFlow;

public enum DisplayMode { Today, Both, Next }
public enum RestMode { Message, Next, Hide }
public enum HighlightMode { None, Label, All }

public sealed record DisplayOptions
{
    public DisplayMode Mode { get; init; }
    public RestMode Rest { get; init; }
    public HighlightMode Highlight { get; init; }
    public string Title { get; init; } = "值日";
    public string NextTitle { get; init; } = "下次";
    public string RestText { get; init; } = "今日免值日";
    public string Separator { get; init; } = "、";
    public bool ShowIndex { get; init; }
    public bool ShowDate { get; init; }
    public bool Bold { get; init; }
    public bool TwoLines { get; init; }
    public int Size { get; init; }

    public DisplayLine[] Format(Plan plan, DateOnly today)
    {
        if (plan.Names.Length==0) return [new("", "请在「值日轮班」中导入名单")];
        var before=today<plan.Start;
        var rest=!before && plan.Rest(today);
        if (rest && Rest==RestMode.Hide) return [];
        var lines=new List<DisplayLine>(2);
        if (Mode!=DisplayMode.Next)
        {
            if (before) lines.Add(new("",$"值日从 {plan.Start:M月d日} 开始"));
            else if (!rest) lines.Add(Names(plan,today,false));
            else if (Rest==RestMode.Message)
                lines.Add(new("",string.IsNullOrWhiteSpace(RestText) ? "今日免值日" : RestText,true));
        }
        if (Mode!=DisplayMode.Today || (rest && Rest==RestMode.Next))
        {
            var d=before ? plan.Start : today;
            if (!before && d==DateOnly.MaxValue) return lines.ToArray();
            if (!before) d=d.AddDays(1);
            while (plan.Rest(d))
            {
                if (d==DateOnly.MaxValue) return lines.ToArray();
                d=d.AddDays(1);
            }
            lines.Add(Names(plan,d,true));
        }
        return lines.ToArray();
    }

    DisplayLine Names(Plan p, DateOnly day, bool next)
    {
        var first=p.FirstIndex(day);
        var people=p.People(day).Select((name,i)=>ShowIndex && first>0
            ? $"{(first-1+i)%p.Names.Length+1}·{name}" : name);
        string title=(next ? NextTitle : Title)?.Trim() ?? "";
        if (p.IsTemporary(day)) title=(title+" 临时").Trim();
        if (ShowDate || next) title=(title+" "+day.ToString("M月d日")).Trim();
        return new(title,string.Join(Separator,people));
    }
}

public sealed record DisplayLine(string Title,string Text,bool Rest=false);

public sealed class DutyComponentSettings
{
    DisplayOptions options=new();
    public DisplayOptions Options
    {
        get=>options;
        set
        {
            options=value??new();
            Changed?.Invoke();
        }
    }
    public event Action? Changed;
}
