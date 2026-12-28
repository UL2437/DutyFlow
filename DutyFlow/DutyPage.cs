using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;
using static Avalonia.Layout.HorizontalAlignment;

namespace DutyFlow;

[SettingsPageInfo("local.dutyflow.settings","值日轮班","\uECD1","\uECD1")]
public sealed class DutyPage : SettingsPageBase
{
    static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);
    internal static readonly IBrush Accent = Brush.Parse("#E6A70A");
    internal static readonly IBrush Ink = Brush.Parse("#251A03");
    static readonly IBrush Tint = Brush.Parse("#15E6A70A");
    static readonly string[] Week = ["一","二","三","四","五","六","日"];
    readonly TextBox roster = new() { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 104,
        Watermark = "从 Excel 粘贴姓名列，或输入姓名，用换行、空格、逗号或顿号分隔" };
    readonly TextBox count = new() { Width = 60, MaxLength = 4 };
    readonly CalendarDatePicker indexDate = new() { SelectedDateFormat = CalendarDatePickerFormat.Custom,
        CustomDateFormatString = "yyyy-MM-dd", Width = 148 };
    readonly TextBox index = new() { Width=64, MaxLength=4, Watermark="自动" };
    readonly TextBlock indexHint = Txt("",14,true);
    readonly WrapPanel adjustments = new();
    readonly Dictionary<DateOnly,string> indices;
    bool loadingIndex;
    DateOnly SelectedDay => indexDate.SelectedDate is DateTime dt ? DateOnly.FromDateTime(dt) : Today;
    readonly CalendarDatePicker start = new() { SelectedDateFormat = CalendarDatePickerFormat.Custom,
        CustomDateFormatString = "yyyy-MM-dd", Width = 150 };
    readonly CheckBox enabled = new() { Content = "启用值日提醒" };
    readonly TextBox times = new() { Watermark = "07:20，12:00，17:30" };
    readonly StackPanel preview = Col(6);
    readonly StackPanel month = Col(6);
    readonly StackPanel holidays = Col(10);
    readonly TextBlock summary = Note("");
    readonly TextBlock rule = Note("");
    readonly TextBlock status = Note("");
    readonly TextBlock exceptions = Note("");
    readonly HashSet<DayOfWeek> weekly;
    readonly HashSet<DateOnly> off, on;
    DateOnly viewed = new(Today.Year,Today.Month,1);
    int year = Math.Clamp(Today.AddDays(15).Year,2026,2027);
    bool syncing;
    string savedFields = "";
    string savedMessage = "";

    public DutyPage()
    {
        var p = Plugin.Current;
        weekly = [..p.Weekly]; off = [..p.Off]; on = [..p.On];
        roster.Text = string.Join("\n",p.Names);
        count.Text = p.Count.ToString();
        start.SelectedDate = p.Start.ToDateTime(TimeOnly.MinValue);
        indices=p.Indices.ToDictionary(x=>x.Key,x=>x.Value.ToString());
        indexDate.SelectedDate=(p.Start>Today ? p.Start : Today).ToDateTime(TimeOnly.MinValue);
        index.Text=indices.GetValueOrDefault(SelectedDay,"");
        enabled.IsChecked = p.Enabled;
        times.Text = string.Join("，",p.Times.Select(t=>t.ToString("HH':'mm")));
        var save = Btn("保存并应用", Save);
        save.Background = Accent; save.Foreground = Ink;
        var footer = new Grid { ColumnDefinitions = new("*,Auto"), Margin = new Thickness(0,10,0,4) };
        footer.Children.Add(status);
        Grid.SetColumn(save,1); footer.Children.Add(save);
        var tabs = new TabControl { ItemsSource = new[] {
            Tab("每日轮换", MainTab()), Tab("休息日", CalendarTab()),
            Tab("节假日", holidays), Tab("提醒", NoticeTab())
        }};
        var root = new Grid { RowDefinitions = new("*,Auto"), Margin = new Thickness(14,4,16,10) };
        Grid.SetRow(footer,1);
        root.Children.Add(tabs); root.Children.Add(footer);
        Content = root;
        roster.TextChanging += (_,_) => Update();
        count.TextChanging += (_,_) => Update();
        start.SelectedDateChanged += (_,_) =>
        {
            if (start.SelectedDate is DateTime dt && SelectedDay < DateOnly.FromDateTime(dt))
                indexDate.SelectedDate=dt;
            Update();
        };
        indexDate.SelectedDateChanged += (_,_) =>
        {
            loadingIndex=true;
            index.Text=indices.GetValueOrDefault(SelectedDay,"");
            loadingIndex=false;
            Update();
        };
        index.TextChanging += (_,_) =>
        {
            if (loadingIndex) return;
            if (string.IsNullOrWhiteSpace(index.Text)) indices.Remove(SelectedDay);
            else indices[SelectedDay]=index.Text.Trim();
            Update();
        };
        enabled.IsCheckedChanged += (_,_) => Dirty();
        times.TextChanging += (_,_) => Dirty();
        Remember(Plugin.Warning.Length > 0 ? Plugin.Warning : "保存后每天自动轮换");
        Redraw();
    }

    static TabItem Tab(string title, Control child) => new()
    {
        Header = title, Padding = new Thickness(7,7),
        Content = new ScrollViewer { Content = child, Padding = new Thickness(1,10,10,14),
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled }
    };
    static StackPanel Col(double spacing, params Control[] children)
    {
        var panel = new StackPanel { Spacing = spacing };
        foreach (var c in children) panel.Children.Add(c);
        return panel;
    }
    static WrapPanel Row(params Control[] children)
    {
        var row = new WrapPanel();
        foreach(var c in children)
        {
            c.Margin = new Thickness(0,2,8,2);
            c.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(c);
        }
        return row;
    }
    static TextBlock Txt(string text, double size=14, bool bold=false) => new()
    {
        Text=text, FontSize=size, TextWrapping=TextWrapping.Wrap, VerticalAlignment=VerticalAlignment.Center,
        FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal
    };
    static TextBlock Note(string text)
    {
        var t=Txt(text,13); t.Opacity=.78; return t;
    }
    static Border Card(params Control[] children) => new()
    {
        Background=Tint, Padding=new Thickness(14,12), CornerRadius=new CornerRadius(10), Child=Col(8,children)
    };
    static Button Btn(string text, Action action)
    {
        var b = new Button { Content=text, Padding=new Thickness(11,6), CornerRadius=new CornerRadius(6) };
        b.Click += (_,_) => action();
        return b;
    }
    Control MainTab() => Col(12,
        Card(Row(Txt("值日索引",16,true),indexDate,Btn("今天",()=>indexDate.SelectedDate=DateTime.Today)),
            Row(Txt("从名单第"),index,Txt("位开始"),Btn("恢复自动",()=>index.Text="")),
            indexHint),
        Row(Txt("班级名单",16,true),Btn("导入文件",Import),Btn("整理为每行一人",Normalize)),
        roster,summary,
        Row(Txt("每天"),count,Txt("人"),Txt("起始日"),start),
        rule,
        Card(Txt("所选日期起 7 天",16,true),preview),adjustments);

    Control NoticeTab() => Col(12,enabled,Card(Txt("每天提醒时间",16,true),times,
        Note("使用 24 小时制，多个时间用逗号或空格分隔。相同时间只提醒一次。"),
        Row(Btn("试发提醒", TestNotice))),
        Note("由 ClassIsland 显示当日名单。休息日和起始日前不自动提醒。请保持 ClassIsland 运行，错过整分钟后不补发。"),
        Note("试发使用今天起首个值日组，不改变排班和正式提醒记录。"));

    void TestNotice()
    {
        try
        {
            var p = Draft(false);
            var d = p.Start > Today ? p.Start : Today;
            while (p.Rest(d)) d = d.AddDays(1);
            if (Plugin.Notice == null) throw new InvalidOperationException("提醒服务还未启动。");
            Plugin.Notice.Send(p.Label(d),true);
            status.Text = $"已试发 {d:M月d日} 的名单";
        }
        catch (Exception e) { status.Text = e.Message; }
    }

    async void Import()
    {
        try
        {
            var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
            if (storage == null) return;
            var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions {
                Title="导入姓名列 · 替换当前草稿", AllowMultiple=false,
                FileTypeFilter=[new FilePickerFileType("名单") { Patterns=["*.xlsx","*.txt","*.csv","*.tsv"] }]
            });
            if (files.Count==0) return;
            await using var stream=await files[0].OpenReadAsync();
            var names=await Task.Run(()=>Roster.Parse(Roster.Read(stream,files[0].Name)));
            if (names.Length==0) throw new FormatException("没有找到姓名，原名单已保留。");
            roster.Text=string.Join("\n",names);
        }
        catch (System.Text.DecoderFallbackException) { status.Text="请另存为 UTF-8，或直接粘贴姓名列。"; }
        catch (Exception e) { status.Text="导入失败。"+e.Message; }
    }

    void Normalize()
    {
        try { roster.Text=string.Join("\n",Roster.Parse(roster.Text??"")); }
        catch(Exception e) { status.Text=e.Message; }
    }

    Plan Draft(bool withTimes)
    {
        if (!int.TryParse(count.Text,out int n)) throw new FormatException("请填写每天人数。");
        if (start.SelectedDate is not DateTime date) throw new FormatException("请选择起始日。");
        if (indexDate.SelectedDate == null) throw new FormatException("请选择索引生效日期。");
        var anchors = new Dictionary<DateOnly,int>();
        foreach (var (day,value) in indices)
        {
            if (!int.TryParse(value,out int position))
                throw new FormatException($"{day:yyyy-MM-dd} 的索引请填写正整数。");
            anchors[day]=position;
        }
        var plan = new Plan {
            Indices=anchors,
            Names=Roster.Parse(roster.Text??""), Count=n, Start=DateOnly.FromDateTime(date),
            Weekly=[..weekly], Off=[..off], On=[..on], Enabled=withTimes && enabled.IsChecked==true,
            Times=withTimes ? Plan.ParseTimes(times.Text??"") : []
        };
        plan.Validate();
        return plan;
    }

    void Save()
    {
        try
        {
            var p=Draft(true);
            Plugin.Save(p);
            Remember($"已保存 · {p.Names.Length} 人 · 每天 {p.Count} 人"+(p.Enabled ? $" · {p.Times.Length} 次提醒" : ""));
        }
        catch(Exception e) { status.Text=e.Message; }
    }
    string Fields() => System.Text.Json.JsonSerializer.Serialize(new {
        names=roster.Text, number=count.Text, date=start.SelectedDate?.Date, reminders=enabled.IsChecked,
        time=times.Text, days=weekly.Order(), rest=off.Order(), work=on.Order(), positions=indices.OrderBy(x=>x.Key)
    });
    void Remember(string message)
    {
        savedFields=Fields();
        status.Text=savedMessage=message;
    }
    void Dirty() => status.Text=Fields()==savedFields ? savedMessage : "有修改，请保存后生效";
    void Update()
    {
        Dirty();
        preview.Children.Clear();
        index.Watermark="自动";
        adjustments.Children.Clear();
        if (indices.Count>0)
        {
            adjustments.Children.Add(Note("已指定的索引（点击日期可修改）"));
            foreach (var (date,value) in indices.OrderByDescending(x=>x.Key))
            {
                var button=Btn($"{date:yyyy-MM-dd} · 第 {value} 位",()=>indexDate.SelectedDate=date.ToDateTime(TimeOnly.MinValue));
                button.Margin=new Thickness(3);
                adjustments.Children.Add(button);
            }
        }
        var rest = string.Join("、", Enumerable.Range(0,7).Where(i=>weekly.Contains((DayOfWeek)((i+1)%7))).Select(i=>"周"+Week[i]));
        rule.Text = (rest.Length==0 ? "每周七天都排班" : "每周"+rest+"休息")+
            (off.Count+on.Count>0 ? $"，另有 {off.Count+on.Count} 个指定日期" : "")+
            "。索引从 1 开始，末尾不足从头补齐。";
        summary.Text = "";
        try
        {
            var names=Roster.Parse(roster.Text??"");
            var dup=names.GroupBy(x=>x).Where(g=>g.Count()>1).Select(g=>g.Key).Take(4).ToArray();
            summary.Text=names.Length==0 ? "支持 .xlsx 首张表、UTF-8 文本和 CSV。多列时请保留「姓名」表头。" :
                $"共 {names.Length} 人"+(dup.Length>0 ? "  ·  重名已保留，请核对 "+string.Join("、",dup) : "  ·  已按输入顺序排列");
            var p=Draft(false);
            var first=SelectedDay;
            var next=first<p.Start ? p.Start : first;
            while (p.Rest(next)) next=next.AddDays(1);
            var position=p.FirstIndex(next);
            index.Watermark=position.ToString();
            var reason=first<p.Start ? "尚未开始" : first<next ? "休息" : first==Today ? "今天" : $"{first:M月d日}";
            var when=first<next ? $"{reason}，{next:M月d日}" : reason;
            indexHint.Text=$"{when} · 第 {position} 位起  {p.Label(next)}";
            if (first<p.Start && indices.ContainsKey(first))
                indexHint.Text="该日期早于起始日，索引不生效。"+indexHint.Text;
            else if (first<next && indices.Keys.Any(x=>first<x && x<=next))
                indexHint.Text+="（已按后续指定索引排班）";
            for(int i=0;i<7;i++)
            {
                var d=first.AddDays(i);
                var row=new Grid { ColumnDefinitions=new("106,*") };
                var label=Txt(d==Today ? $"今天  {d:MM/dd}" : $"{d:MM/dd}  周{Week[((int)d.DayOfWeek+6)%7]}",14,i==0);
                var number=p.FirstIndex(d);
                var people=Txt((number>0 ? $"第 {number} 位起  " : "")+p.Label(d),i==0 ? 16 : 14,i==0);
                Grid.SetColumn(people,1);
                row.Children.Add(label); row.Children.Add(people);
                bool restDay=d>=p.Start && p.Rest(d);
                if (restDay) label.Foreground=people.Foreground=Ink;
                preview.Children.Add(new Border { Child=row, Padding=new Thickness(7,3),
                    CornerRadius=new CornerRadius(5), Background=restDay ? Accent : null });
            }
        }
        catch(Exception e) { indexHint.Text=e.Message; preview.Children.Add(Note(e.Message)); }
    }

    static Border RestChoice(CheckBox check)
    {
        var label=Txt(check.Content?.ToString()??"",13);
        check.Content=label;
        check.MinWidth=0;
        var box=new Border { Child=check, CornerRadius=new CornerRadius(6),
            Padding=new Thickness(4,0), Margin=new Thickness(0,2,4,2) };
        void Paint()
        {
            box.Background=check.IsChecked==true ? Accent : null;
            if (check.IsChecked==true) label.Foreground=Ink;
            else label.ClearValue(TextBlock.ForegroundProperty);
        }
        Paint();
        check.IsCheckedChanged+=(_,_)=>Paint();
        return box;
    }

    Control CalendarTab()
    {
        var days=new WrapPanel();
        for(int i=0;i<7;i++)
        {
            var day=(DayOfWeek)((i+1)%7);
            var check=new CheckBox { Content="周"+Week[i], IsChecked=weekly.Contains(day) };
            check.IsCheckedChanged += (_,_) =>
            {
                if(check.IsChecked==true) weekly.Add(day); else weekly.Remove(day);
                Redraw();
            };
            days.Children.Add(RestChoice(check));
        }
        return Col(10,Txt("每周固定休息",16,true),days,
            Note("点日期切换休息或值日，再点一次恢复每周规则。「休」不排班，「补」照常排班。"),
            month,exceptions);
    }
    void Redraw()
    {
        DrawMonth(); DrawHolidays(); Update();
    }
    void SetDay(DateOnly d, bool rest)
    {
        off.Remove(d); on.Remove(d);
        if (rest) off.Add(d);
        else if (weekly.Contains(d.DayOfWeek)) on.Add(d);
    }
    void DrawMonth()
    {
        month.Children.Clear();
        void Shift(int n) { viewed=viewed.AddMonths(n); DrawMonth(); }
        month.Children.Add(Row(Btn("上月",()=>Shift(-1)),Txt(viewed.ToString("yyyy 年 M 月"),16,true),
            Btn("下月",()=>Shift(1)),Btn("本月",()=>{ viewed=new(Today.Year,Today.Month,1); DrawMonth(); })));
        var grid=new UniformGrid { Columns=7 };
        foreach(var w in Week) grid.Children.Add(new TextBlock { Text=w, HorizontalAlignment=Center, Margin=new Thickness(4) });
        for(int j=0;j<((int)viewed.DayOfWeek+6)%7;j++) grid.Children.Add(new Border());
        for(int i=0;i<DateTime.DaysInMonth(viewed.Year,viewed.Month);i++)
        {
            var d=viewed.AddDays(i);
            var rest=off.Contains(d) || (weekly.Contains(d.DayOfWeek) && !on.Contains(d));
            var custom=off.Contains(d) || on.Contains(d);
            var b=Btn($"{d.Day}"+(rest ? " 休" : on.Contains(d) ? " 补" : ""),()=>
            {
                if(custom) { off.Remove(d); on.Remove(d); }
                else SetDay(d,!rest);
                Redraw();
            });
            b.HorizontalAlignment=HorizontalAlignment.Stretch; b.HorizontalContentAlignment=Center;
            b.Padding=new Thickness(0,7); b.Margin=new Thickness(2); b.FontSize=13; b.MinWidth=0;
            if(rest) { b.Background=Accent; b.Foreground=Ink; }
            if(custom) b.FontWeight=FontWeight.Bold;
            if(d==Today) { b.BorderBrush=rest ? Ink : Accent; b.BorderThickness=new Thickness(2); }
            grid.Children.Add(b);
        }
        month.Children.Add(grid);
        exceptions.Text=$"金色底为休息日。单独指定休息 {off.Count} 天，补课 {on.Count} 天。单日设置优先。";
    }
    void DrawHolidays()
    {
        syncing=true;
        holidays.Children.Clear();
        holidays.Children.Add(Row(Txt("选择实际放假的日期",16,true),
            Btn("2026 年",()=>{ year=2026; DrawHolidays(); }),Btn("2027 年",()=>{ year=2027; DrawHolidays(); })));
        holidays.Children.Add(Note($"{year} 年 · 按国务院办公厅公布的放假调休日期列出。勾选为休息，取消勾选为上课。每周固定休息日已勾选，可取消以安排补课。"));
        foreach(var h in Holidays.Ranges.Where(x=>x.Year==year))
        {
            var dates=new WrapPanel();
            for(int i=h.From;i<=h.To;i++)
            {
                var d=new DateOnly(year,h.Month,i);
                var check=new CheckBox { Content=$"{d.Month}/{d.Day} 周{Week[((int)d.DayOfWeek+6)%7]}",
                    IsChecked=off.Contains(d) || weekly.Contains(d.DayOfWeek) && !on.Contains(d) };
                check.IsCheckedChanged += (_,_) =>
                {
                    if (syncing) return;
                    SetDay(d,check.IsChecked==true);
                    DrawMonth(); Update();
                };
                dates.Children.Add(RestChoice(check));
            }
            holidays.Children.Add(Card(Txt(h.Name,15,true),dates));
        }
        syncing=false;
    }
}


