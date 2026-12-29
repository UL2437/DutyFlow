using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;
using static Avalonia.Layout.HorizontalAlignment;

namespace DutyFlow;

[SettingsPageInfo("local.dutyflow.settings","值日轮班","\uECD1","\uECD1")]
public sealed partial class DutyPage : SettingsPageBase
{
    static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);
    internal static readonly IBrush Accent = Brush.Parse("#E6A70A");
    internal static readonly IBrush Ink = Brush.Parse("#251A03");
    static readonly IBrush Tint = Brush.Parse("#15E6A70A");
    static readonly string[] Week = ["一","二","三","四","五","六","日"];
    string[] roster;
    readonly TextBox count = new() { Width = 60, MaxLength = 4 };
    readonly CalendarDatePicker indexDate = new() { SelectedDateFormat = CalendarDatePickerFormat.Custom,
        CustomDateFormatString = "yyyy-MM-dd", Width = 148 };
    readonly TextBox index = new() { Width=64, MaxLength=4, Watermark="自动" };
    readonly TextBlock indexHint = Txt("",14,true);
    readonly TextBlock anchorNote = Note("");
    readonly Button jumpToAnchor;
    DateOnly? anchorDay;
    string anchorText="";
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
        temporary=p.Temporary.ToDictionary(x=>x.Key,x=>string.Join("、",x.Value));
        lunar.IsChecked=holidayLunar.IsChecked=p.ShowLunar;
        weekly = [..p.Weekly]; off = [..p.Off]; on = [..p.On];
        roster = [..p.Names];
        count.Text = p.Count.ToString();
        start.SelectedDate = p.Start.ToDateTime(TimeOnly.MinValue);
        anchorDay=p.Anchor?.Date;
        anchorText=p.Anchor?.Position.ToString()??"";
        indexDate.SelectedDate=(p.Start>Today ? p.Start : Today).ToDateTime(TimeOnly.MinValue);
        index.Text=anchorDay==SelectedDay ? anchorText : "";
        enabled.IsChecked = p.Enabled;
        times.Text = string.Join("，",p.Times.Select(t=>t.ToString("HH':'mm")));
        jumpToAnchor=Btn("查看索引日",()=>indexDate.SelectedDate=anchorDay?.ToDateTime(TimeOnly.MinValue));
        var save = Btn("保存并应用", Save);
        save.Background = Accent; save.Foreground = Ink;
        var footer = new Grid { ColumnDefinitions = new("*,Auto"), Margin = new Thickness(0,10,0,4) };
        footer.Children.Add(status);
        Grid.SetColumn(save,1); footer.Children.Add(save);
        var tabs = new TabControl { ItemsSource = new[] {
            Tab("每日轮换", MainTab()), Tab("日期", CalendarTab()),
            Tab("节假日", HolidayTab()), Tab("提醒", NoticeTab())
        }};
        var root = new Grid { RowDefinitions = new("*,Auto"), Margin = new Thickness(14,4,16,10) };
        Grid.SetRow(footer,1);
        root.Children.Add(tabs); root.Children.Add(footer);
        Content = root;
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
            index.Text=anchorDay==SelectedDay ? anchorText : "";
            loadingIndex=false;
            Update();
        };
        index.TextChanging += (_,_) =>
        {
            if (loadingIndex) return;
            anchorText=index.Text?.Trim()??"";
            anchorDay=anchorText.Length>0 ? SelectedDay : null;
            Update();
        };
        enabled.IsCheckedChanged += (_,_) => Dirty();
        times.TextChanging += (_,_) => Dirty();
        Remember(Plugin.Warning.Length>0 ? Plugin.Warning : Plugin.MigrationMessage.Length>0 ? Plugin.MigrationMessage : "保存后每天自动轮换");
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
    void ClearIndex()
    {
        anchorDay=null;
        anchorText="";
        loadingIndex=true;
        index.Text="";
        loadingIndex=false;
        Update();
    }
    Control MainTab() => Col(12,
        Card(Row(Txt("值日索引",16,true),indexDate,Btn("今天",()=>indexDate.SelectedDate=DateTime.Today)),
            Row(Txt("从名单第"),index,Txt("位开始"),Btn("恢复自动",ClearIndex),jumpToAnchor),
            indexHint,anchorNote),
        Row(Txt("班级名单",16,true),Btn("编辑名单",EditRoster),Btn("导入文件",Import)),
        summary,
        Row(Txt("每天"),count,Txt("人"),Txt("起始日"),start),
        rule,
        Card(Txt("所选日期起 7 天",16,true),preview));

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

    async void EditRoster()
    {
        try
        {
            if (TopLevel.GetTopLevel(this) is not Window owner) return;
            var result=await new RosterEditor(roster).ShowDialog<string[]?>(owner);
            if(result==null) return;
            roster=result;
            Update();
        }
        catch (Exception e) { status.Text="编辑失败。"+e.Message; }
    }

    async void Import()
    {
        try
        {
            if (TopLevel.GetTopLevel(this) is not Window owner) return;
            var result=await RosterEditor.ImportFile(owner);
            if(result==null) return;
            roster=result;
            Update();
        }
        catch(Exception e) { status.Text="导入失败。"+e.Message; }
    }

    Plan Draft(bool withTimes)
    {
        if (!int.TryParse(count.Text,out int n)) throw new FormatException("请填写每天人数。");
        if (start.SelectedDate is not DateTime date) throw new FormatException("请选择起始日。");
        if (indexDate.SelectedDate == null) throw new FormatException("请选择索引生效日期。");
        DutyIndex? anchor=null;
        if (anchorDay is DateOnly d)
        {
            if (!int.TryParse(anchorText,out int position)) throw new FormatException("索引请填写正整数。");
            anchor=new DutyIndex(d,position);
        }
        var plan = new Plan {
            Anchor=anchor,
            ShowLunar=lunar.IsChecked==true, Temporary=TemporaryNames(),
            Names=[..roster], Count=n, Start=DateOnly.FromDateTime(date),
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
            Update();
            Remember($"已保存 · {p.Names.Length} 人 · 每天 {p.Count} 人"+(p.Enabled ? $" · {p.Times.Length} 次提醒" : ""));
        }
        catch(Exception e) { status.Text=e.Message; }
    }
    string Fields() => System.Text.Json.JsonSerializer.Serialize(new {
        names=roster, number=count.Text, date=start.SelectedDate?.Date, reminders=enabled.IsChecked,
        time=times.Text, days=weekly.Order(), rest=off.Order(), work=on.Order(), anchorDay,anchorText,
        lunar=lunar.IsChecked, temporary=temporary.OrderBy(x=>x.Key)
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
        jumpToAnchor.IsVisible=anchorDay!=null && anchorDay!=SelectedDay;
        string old=Plugin.Current.Anchor is { } prev && prev.Date!=anchorDay
            ? $"保存后替换 {prev.Date:yyyy-MM-dd} 的索引，之前的排班也可能变化。" : "";
        anchorNote.Text=anchorDay is DateOnly a
            ? $"唯一索引  {a:yyyy-MM-dd} · 第 {anchorText} 位。"+old
            : Plugin.Current.Anchor==null ? "只保留一个日期索引。选择新日期并填入序号可替换。" : "保存后清除原索引，按起始日自动轮换。";
        if (anchorDay is DateOnly day && start.SelectedDate is DateTime begin && day<DateOnly.FromDateTime(begin))
            anchorNote.Text+=" 该索引早于起始日，不生效。";
        var rest = string.Join("、", Enumerable.Range(0,7).Where(i=>weekly.Contains((DayOfWeek)((i+1)%7))).Select(i=>"周"+Week[i]));
        rule.Text = (rest.Length==0 ? "每周七天都排班" : "每周"+rest+"休息")+
            (off.Count+on.Count>0 ? $"，另有 {off.Count+on.Count} 个指定日期" : "")+
            "。索引从 1 开始，末尾不足从头补齐。";
        summary.Text = "";
        try
        {
            var names=roster;
            var dup=names.GroupBy(x=>x).Where(g=>g.Count()>1).Select(g=>g.Key).Take(4).ToArray();
            summary.Text=names.Length==0 ? "点「编辑名单」粘贴姓名，或导入 Excel、CSV、TXT 文件。" :
                $"共 {names.Length} 人"+(dup.Length>0 ? "  ·  重名已保留，请核对 "+string.Join("、",dup) : "  ·  "+string.Join("、",names.Take(6))+(names.Length>6 ? "…" : ""));
            var p=Draft(false);
            RefreshMonthNames(p);
            UpdateDay(p);
            var first=SelectedDay;
            var next=first<p.Start ? p.Start : first;
            while (p.Rest(next)) next=next.AddDays(1);
            var position=p.FirstIndex(next);
            index.Watermark=position>0 ? position.ToString() : "顺延";
            var reason=first<p.Start ? "尚未开始" : first<next ? "休息" : first==Today ? "今天" : $"{first:M月d日}";
            var when=first<next ? $"{reason}，{next:M月d日}" : reason;
            indexHint.Text=position>0 ? $"{when} · 第 {position} 位起  {p.Label(next)}"
                : $"{when} · {p.Label(next)}，索引顺延至正常轮班";
            if (first<next && anchorDay is DateOnly active && first<active && active<=next)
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
        catch(Exception e) { RefreshMonthNames(null); indexHint.Text=e.Message; dayNames.Text=e.Message; following.Text=""; preview.Children.Add(Note(e.Message)); }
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
}
