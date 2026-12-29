using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace DutyFlow;

public sealed partial class DutyPage
{
    readonly CheckBox lunar=new() { Content="显示农历" };
    readonly CheckBox holidayLunar=new() { Content="显示农历" };
    readonly TextBlock dayTitle=Txt("",14,true), dayNames=Txt("",17,true), following=Note("");
    readonly TextBox tempInput=new() { Watermark="输入临时姓名，多个用顿号分隔", MaxLength=1000 };
    readonly ComboBox picker=new() { PlaceholderText="从名单选", Width=108, MaxDropDownHeight=230 };
    string[] choices=[];
    readonly Dictionary<DateOnly,string> temporary;
    readonly Button toggleDuty=new(), resetDay=new();
    readonly TextBlock tempNote=Note("");
    readonly WrapPanel changedDates=new();
    DateOnly selected=Today;
    bool loadingDay;
    readonly Dictionary<DateOnly,TextBlock> monthNames=new();

    void RefreshMonthNames(Plan? p)
    {
        foreach (var (day,label) in monthNames)
        {
            label.Text=IsRest(day) ? "休息" : p==null || day<p.Start ? "" : string.Join("\n",p.People(day));
            label.IsVisible=label.Text.Length>0;
        }
    }

    Dictionary<DateOnly,string[]> TemporaryNames()
    {
        var result=new Dictionary<DateOnly,string[]>();
        foreach (var (d,value) in temporary)
        {
            var names=Roster.Parse(value);
            if (names.Length==0) throw new FormatException($"{d:yyyy-MM-dd} 请填写临时姓名或清空输入框。");
            result[d]=names;
        }
        return result;
    }

    bool IsRest(DateOnly d) => off.Contains(d) || weekly.Contains(d.DayOfWeek) && !on.Contains(d);
    bool UseLunar => lunar.IsChecked==true;
    void ChangeLunar(CheckBox source)
    {
        if (syncing) return;
        syncing=true;
        lunar.IsChecked=holidayLunar.IsChecked=source.IsChecked;
        syncing=false;
        Redraw();
    }
    void SelectDay(DateOnly date)
    {
        selected=date;
        viewed=new DateOnly(date.Year,date.Month,1);
        loadingDay=true;
        tempInput.Text=temporary.GetValueOrDefault(selected,"");
        loadingDay=false;
        DrawMonth();
        Update();
    }
    void UpdateDay(Plan p)
    {
        var date=selected;
        if (!choices.SequenceEqual(p.Names))
        {
            choices=p.Names;
            picker.ItemsSource=choices.Select((n,i)=>$"{i+1} · {n}").ToArray();
        }
        tempNote.Text=date<p.Start ? "尚未到起始日，这一天不排班。"
            : p.Rest(date) ? "当天休息，临时名单保留但不生效。要安排值日，请先点「设为值日」。"
            : "只替换当天，原班顺延。可连续选人，清空姓名可恢复原安排。";
        dayNames.Text=p.Label(date);
        if (p.FirstIndex(date)>0) dayNames.Text=$"第 {p.FirstIndex(date)} 位起  ·  "+dayNames.Text;
        if (date==DateOnly.MaxValue) { following.Text=""; return; }
        var next=date<p.Start ? p.Start : date.AddDays(1);
        while (p.Rest(next) && next<DateOnly.MaxValue) next=next.AddDays(1);
        following.Text=$"下次值日  {next:M月d日}  ·  {p.Label(next)}";
    }
    Control CalendarTab()
    {
        lunar.IsCheckedChanged+=(_,_)=>ChangeLunar(lunar);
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
        toggleDuty.Click+=(_,_)=>{ SetDay(selected,!IsRest(selected)); Redraw(); };
        resetDay.Content="按每周规则";
        resetDay.Click+=(_,_)=>{ off.Remove(selected); on.Remove(selected); Redraw(); };
        tempInput.Text=temporary.GetValueOrDefault(selected,"");
        tempInput.TextChanging+=(_,_)=>
        {
            if (loadingDay) return;
            if (string.IsNullOrWhiteSpace(tempInput.Text)) temporary.Remove(selected);
            else temporary[selected]=tempInput.Text.Trim();
            DrawMonth(); Update();
        };
        picker.SelectionChanged+=(_,_) =>
        {
            var index=picker.SelectedIndex;
            if (index<0 || index>=choices.Length) return;
            picker.SelectedIndex=-1;
            var value=string.IsNullOrWhiteSpace(tempInput.Text) ? choices[index] : tempInput.Text.Trim()+"、"+choices[index];
            if (value.Length<=tempInput.MaxLength) tempInput.Text=value;
        };
        var edit=new Grid { ColumnDefinitions=new("*,Auto,Auto") };
        edit.Children.Add(tempInput);
        picker.Margin=new Thickness(6,0,0,0);
        Grid.SetColumn(picker,1); edit.Children.Add(picker);
        var clear=Btn("撤销临时",()=>tempInput.Text="");
        clear.Margin=new Thickness(6,0,0,0);
        Grid.SetColumn(clear,2); edit.Children.Add(clear);
        return Col(10,Row(Btn("上月",()=>ShiftMonth(-1)),monthTitle,Btn("下月",()=>ShiftMonth(1)),Btn("今天",()=>SelectDay(Today)),lunar),month,
            Card(dayTitle,dayNames,following,Row(toggleDuty,resetDay),Txt("临时值日",14,true),edit,tempNote),
            Txt("每周固定休息",15,true),days,exceptions,changedDates);
    }
    Control HolidayTab()
    {
        holidayLunar.IsCheckedChanged+=(_,_)=>ChangeLunar(holidayLunar);
        return Col(9,Row(Btn("2026 年",()=>{year=2026;DrawHolidays();}),
            Btn("2027 年",()=>{year=2027;DrawHolidays();}),holidayLunar),holidays);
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
    void ShiftMonth(int delta)
    {
        if ((viewed==DateOnly.MinValue && delta<0) || (viewed.Year==9999 && viewed.Month==12 && delta>0)) return;
        SelectDay(selected.AddMonths(delta));
    }
    void DrawMonth()
    {
        month.Children.Clear();
        monthNames.Clear();
        var grid=new Grid { ColumnDefinitions=new("*,*,*,*,*,*,*") };
        var offset=((int)viewed.DayOfWeek+6)%7;
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        for (int j=0;j<7;j++)
        {
            var header=new TextBlock { Text=Week[j], HorizontalAlignment=HorizontalAlignment.Center, Margin=new Thickness(3) };
            Grid.SetColumn(header,j);
            grid.Children.Add(header);
        }
        for(int i=0;i<DateTime.DaysInMonth(viewed.Year,viewed.Month);i++)
        {
            var d=viewed.AddDays(i);
            bool rest=IsRest(d);
            string suffix=rest ? "" : temporary.ContainsKey(d) ? " 临" : on.Contains(d) ? " 补" : "";
            var b=Btn("",()=>SelectDay(d));
            var number=Txt($"{d.Day}"+suffix,14,d==selected || d==Today);
            number.HorizontalAlignment=HorizontalAlignment.Center;
            if (rest) number.Foreground=Ink;
            var cell=Col(1,number);
            if (UseLunar)
            {
                var sub=Txt(Lunar.Label(d),11);
                sub.HorizontalAlignment=HorizontalAlignment.Center; sub.Opacity=.83;
                if (rest) sub.Foreground=Ink;
                cell.Children.Add(sub);
            }
            var names=Txt("",12,true);
            names.TextAlignment=TextAlignment.Center;
            names.Margin=new Thickness(1,2,1,0);
            if(rest) names.Foreground=Ink;
            cell.Children.Add(names);
            monthNames.Add(d,names);
            b.HorizontalAlignment=HorizontalAlignment.Stretch;
            b.VerticalAlignment=VerticalAlignment.Stretch;
            b.VerticalContentAlignment=VerticalAlignment.Stretch;
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            b.Padding=default; b.Margin=new Thickness(2); b.MinWidth=0;
            b.BorderThickness=default;
            // 保持休息日底色，避免宿主悬停样式让深色文字与背景重合。
            b.Content=new Border { Child=cell, Padding=new Thickness(0,4), CornerRadius=new CornerRadius(6),
                Background=rest ? Accent : temporary.ContainsKey(d) ? Brush.Parse("#4457B8AC") : null,
                BorderThickness=new Thickness(2), BorderBrush=d==selected ? (rest ? Ink : Accent) : null };
            ToolTip.SetTip(b,$"{d:yyyy-MM-dd}"+(UseLunar ? "  "+Lunar.Label(d,true) : ""));
            var row=1+(offset+i)/7;
            if(row==grid.RowDefinitions.Count) grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Grid.SetRow(b,row);
            Grid.SetColumn(b,(offset+i)%7);
            grid.Children.Add(b);
        }
        month.Children.Add(grid);
        var lunarText=UseLunar ? Lunar.Label(selected,true) : "";
        dayTitle.Text=$"{selected:yyyy年M月d日}  周{Week[((int)selected.DayOfWeek+6)%7]}"+
            (selected==Today ? "  ·  今天" : "")+(lunarText!="" ? "  ·  "+lunarText : "");
        monthTitle.Text=viewed.ToString("yyyy 年 M 月");
        toggleDuty.Content=IsRest(selected) ? "设为值日" : "设为休息";
        resetDay.IsEnabled=off.Contains(selected) || on.Contains(selected);
        exceptions.Text=$"金色为休息，「补」为补课，「临」为临时值日。已指定休息 {off.Count} 天、补课 {on.Count} 天。";
        changedDates.Children.Clear();
        foreach (var d in temporary.Keys.Order())
        {
            var jump=Btn($"{d:yyyy-MM-dd} 临",()=>SelectDay(d));
            jump.Margin=new Thickness(0,0,6,4);
            changedDates.Children.Add(jump);
        }
    }
    readonly TextBlock monthTitle=Txt("",16,true);
    void DrawHolidays()
    {
        syncing=true;
        holidays.Children.Clear();
        holidays.Children.Add(Txt($"{year} 年 · 勾选学校实际放假的日期",16,true));
        holidays.Children.Add(Note("已包含每周固定休息日。取消勾选可安排补课，点击「日期」可查看当天名单。"));
        foreach(var h in Holidays.Ranges.Where(x=>x.Year==year))
        {
            var dates=new WrapPanel();
            for(int i=h.From;i<=h.To;i++)
            {
                var d=new DateOnly(year,h.Month,i);
                var check=new CheckBox { Content=$"{d.Month}/{d.Day} 周{Week[((int)d.DayOfWeek+6)%7]}"+
                    (UseLunar ? " · "+Lunar.Label(d,true) : ""), IsChecked=IsRest(d) };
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

