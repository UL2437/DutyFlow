namespace DutyFlow;

public enum DisplayMode { Today, Both, Next }
public enum RestMode { Message, Next, Hide }
public enum HighlightMode { None, Label, All }

public enum PartKind { Title, Temporary, Date, Index, Name, Separator, Rest, Message }

public sealed record LineSizes(int Title=0, int Date=0, int Name=0, int Index=0, int Separator=0, int Temporary=0)
{
    public int For(PartKind kind) => kind switch {
        PartKind.Title=>Title, PartKind.Date=>Date, PartKind.Name=>Name, PartKind.Index=>Index,
        PartKind.Separator=>Separator, PartKind.Temporary=>Temporary, _=>0
    };
}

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
    // 旧版 Size 继续作为基础字号。各项 0 表示继承。
    public int Size { get; init; }
    public LineSizes TodaySizes { get; init; } = new();
    public LineSizes NextSizes { get; init; } = new();
    public int RestSize { get; init; }
    public int MessageSize { get; init; }

    public int ResolveSize(PartKind kind,bool next)
    {
        int n=kind switch {
            PartKind.Rest=>RestSize, PartKind.Message=>MessageSize,
            _=>(next ? NextSizes : TodaySizes).For(kind)
        };
        if (n<=0) n=Size;
        return n<=0 ? 0 : Math.Clamp(n,10,48);
    }

    public DisplayLine[] Format(Plan plan, DateOnly today)
    {
        if (plan.Names.Length==0) return [DisplayLine.Message("请在「值日轮班」中导入名单")];
        var before=today<plan.Start;
        var rest=!before && plan.Rest(today);
        if (rest && Rest==RestMode.Hide) return [];
        var lines=new List<DisplayLine>(2);
        if (Mode!=DisplayMode.Next)
        {
            if (before) lines.Add(DisplayLine.Message($"值日从 {plan.Start:M月d日} 开始"));
            else if (!rest) lines.Add(Names(plan,today,false));
            else if (Rest==RestMode.Message)
                lines.Add(DisplayLine.Message(string.IsNullOrWhiteSpace(RestText) ? "今日免值日" : RestText,true));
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
        var header=new List<DisplayPart>();
        var body=new List<DisplayPart>();
        string title=(next ? NextTitle : Title)?.Trim() ?? "";
        if (title.Length>0) header.Add(new(PartKind.Title,title));
        if (p.IsTemporary(day)) header.Add(new(PartKind.Temporary,"临时"));
        if (ShowDate || next) header.Add(new(PartKind.Date,day.ToString("M月d日")));
        var people=p.People(day);
        for (int i=0;i<people.Length;i++)
        {
            if (i>0 && !string.IsNullOrEmpty(Separator)) body.Add(new(PartKind.Separator,Separator));
            if (ShowIndex && first>0) body.Add(new(PartKind.Index,$"{(first-1+i)%p.Names.Length+1}·"));
            body.Add(new(PartKind.Name,people[i]));
        }
        return new(header,body,next);
    }
}

public readonly record struct DisplayPart(PartKind Kind,string Text);
public sealed record DisplayLine(List<DisplayPart> Header,List<DisplayPart> Body,bool Next=false,bool Rest=false)
{
    public static DisplayLine Message(string text,bool rest=false) =>
        new([], [new(rest ? PartKind.Rest : PartKind.Message,text)],Rest:rest);
    public string Title => string.Join(" ",Header.Select(x=>x.Text));
    public string Text => string.Concat(Body.Select(x=>x.Text));
}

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
