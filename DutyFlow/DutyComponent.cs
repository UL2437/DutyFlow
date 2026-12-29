using Avalonia.Controls.Documents;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;

namespace DutyFlow;

internal static class DutyView
{
    internal static Control Render(DisplayOptions options, DisplayLine[] lines)
    {
        var panel=new StackPanel
        {
            Orientation=options.TwoLines ? Orientation.Vertical : Orientation.Horizontal,
            Spacing=options.TwoLines ? 2 : 16, VerticalAlignment=VerticalAlignment.Center
        };
        foreach (var line in lines)
        {
            bool fill=line.Rest || options.Highlight==HighlightMode.All;
            var row=new StackPanel { Orientation=Orientation.Horizontal, Spacing=7, HorizontalAlignment=HorizontalAlignment.Left };
            if (line.Header.Count>0)
                row.Children.Add(Part(line.Header,true));
            row.Children.Add(Part(line.Body,false));
            panel.Children.Add(fill ? Badge(row) : row);

            Control Part(List<DisplayPart> parts,bool header)
            {
                bool accent=header && !fill && options.Highlight==HighlightMode.Label;
                var block=new TextBlock { VerticalAlignment=VerticalAlignment.Center };
                if (!header && options.Bold) block.FontWeight=FontWeight.Bold;
                foreach (var part in parts)
                {
                    var text=header && block.Inlines!.Count>0 ? " "+part.Text : part.Text;
                    var run=new Run(text);
                    var size=options.ResolveSize(part.Kind,line.Next);
                    if (size>0) run.FontSize=size;
                    block.Inlines!.Add(run);
                }
                if (fill || accent) block.Foreground=DutyPage.Ink;
                return accent ? Badge(block) : block;
            }
        }
        return panel;
    }

    static Border Badge(Control content) => new()
    {
        Child=content, Background=DutyPage.Accent, Padding=new Thickness(6,1),
        CornerRadius=new CornerRadius(5), HorizontalAlignment=HorizontalAlignment.Left, VerticalAlignment=VerticalAlignment.Center
    };
}

[ComponentInfo("1d3aefcf-5bca-478c-b8c1-4fc13bb99ae6","今日值日生","lucide(\ue0ff)","显示今日或下次值日名单，可自定义文字和样式")]
public sealed class DutyComponent : ComponentBase<DutyComponentSettings>
{
    public DutyComponent()
    {
        // ClassIsland 在构造完成后注入每个组件的独立配置。
        AttachedToVisualTree += (_,_) =>
        {
            Plugin.Changed+=Refresh;
            if (Settings!=null) Settings.Changed+=Refresh;
            Refresh();
        };
        DetachedFromVisualTree += (_,_) =>
        {
            Plugin.Changed-=Refresh;
            if (Settings!=null) Settings.Changed-=Refresh;
        };
    }

    void Refresh()
    {
        var style=Settings?.Options ?? new();
        var lines=style.Format(Plugin.Current,DateOnly.FromDateTime(DateTime.Today));
        Content=lines.Length==0 ? null : DutyView.Render(style,lines);
    }
}

public sealed class DutyComponentEditor : ComponentBase<DutyComponentSettings>
{
    readonly ContentControl preview=new();
    readonly TextBlock caption=new() { FontSize=13, Opacity=.8 };
    readonly StackPanel fields=new() { Spacing=9 };
    readonly CheckBox simulate=new() { Content="模拟休息日" };
    readonly DutyComponentSettings fallback=new();
    DutyComponentSettings Model => Settings ?? fallback;
    DisplayOptions Current => Model.Options;

    public DutyComponentEditor()
    {
        var reset=new Button { Content="恢复默认" };
        reset.Click+=(_,_)=>{ Model.Options=new(); simulate.IsChecked=false; Build(); };
        simulate.IsCheckedChanged+=(_,_)=>Preview();
        var header=new Grid { ColumnDefinitions=new("*,Auto") };
        header.Children.Add(simulate);
        Grid.SetColumn(reset,1); header.Children.Add(reset);
        var sample=new StackPanel { Spacing=6 };
        sample.Children.Add(caption);
        sample.Children.Add(new ScrollViewer { Content=preview, HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility=ScrollBarVisibility.Disabled, MinHeight=38 });
        sample.Children.Add(header);
        var card=new Border { Background=Brush.Parse("#17E6A70A"), CornerRadius=new CornerRadius(9),
            Padding=new Thickness(12,9), Child=sample };
        var grid=new Grid { RowDefinitions=new("Auto,*"), Margin=new Thickness(8) };
        grid.Children.Add(card);
        var scroll=new ScrollViewer { Content=fields, Padding=new Thickness(2,12,10,10),
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled };
        Grid.SetRow(scroll,1); grid.Children.Add(scroll);
        Content=grid;
        AttachedToVisualTree+=(_,_)=>{ Plugin.Changed+=Preview; Model.Changed+=Preview; Build(); };
        DetachedFromVisualTree+=(_,_)=>{ Plugin.Changed-=Preview; Model.Changed-=Preview; };
    }

    void Preview()
    {
        var day=DateOnly.FromDateTime(DateTime.Today);
        var p=Plugin.Current;
        bool sample=p.Names.Length==0;
        if (sample) p=new Plan { Names=["林小雨","陈星","沈清","周远"], Start=day, Weekly=[] };
        if (simulate.IsChecked==true)
            p=p with { Start=p.Start>day ? day : p.Start, Off=[..p.Off,day], On=[..p.On.Where(d=>d!=day)] };
        var lines=Current.Format(p,day);
        caption.Text=sample ? "示例名单 · 实时预览" : "实时预览";
        preview.Content=lines.Length>0 ? DutyView.Render(Current,lines) : new TextBlock { Text="休息日不显示内容", Opacity=.65 };
    }

    void Build()
    {
        fields.Children.Clear();
        var s=Current;
        Choice("显示内容",["仅今天","今天和下次","仅下次"],(int)s.Mode,i=>Current with { Mode=(DisplayMode)i });
        Choice("休息日",["显示休息提示","只显示下次值日","隐藏内容"],(int)s.Rest,i=>Current with { Rest=(RestMode)i });
        Entry("今日标题",s.Title,t=>Current with { Title=t },"留空只显示姓名");
        Entry("下次标题",s.NextTitle,t=>Current with { NextTitle=t },"下次值日始终标注日期");
        Entry("休息提示",s.RestText,t=>Current with { RestText=t },"今日免值日");
        Entry("姓名分隔符",s.Separator,t=>Current with { Separator=t },"留空不分隔");
        Choice("金色高亮",["仅休息提示","标题和休息提示","整行高亮"],(int)s.Highlight,i=>Current with { Highlight=(HighlightMode)i });
        var toggles=new WrapPanel();
        void Toggle(string title,bool value,Func<bool,DisplayOptions> edit)
        {
            var check=new CheckBox { Content=title, IsChecked=value, Margin=new Thickness(0,2,14,2) };
            check.IsCheckedChanged+=(_,_)=>Model.Options=edit(check.IsChecked==true);
            toggles.Children.Add(check);
        }
        Toggle("姓名加粗",s.Bold,x=>Current with { Bold=x });
        Toggle("显示名单序号",s.ShowIndex,x=>Current with { ShowIndex=x });
        Toggle("显示今天日期",s.ShowDate,x=>Current with { ShowDate=x });
        Toggle("今天和下次分两行",s.TwoLines,x=>Current with { TwoLines=x });
        fields.Children.Add(toggles);
        BuildSizes(s);
        fields.Children.Add(new TextBlock { Text="仅调整此组件。下次值日会跳过休息日，自动采用已指定的索引。仅显示下次时，休息提示不单独显示。",
            FontSize=13, TextWrapping=TextWrapping.Wrap, Opacity=.75 });
        Preview();
    }

    void BuildSizes(DisplayOptions s)
    {
        var reset=new Button { Content="清除单项设置", Padding=new Thickness(9,5) };
        reset.Click+=(_,_)=>{ Model.Options=Current with { TodaySizes=new(),NextSizes=new(),RestSize=0,MessageSize=0 }; Build(); };
        var title=new Grid { ColumnDefinitions=new("*,Auto"),Margin=new Thickness(0,6,0,0) };
        title.Children.Add(new TextBlock { Text="独立字号",FontSize=16,FontWeight=FontWeight.SemiBold,VerticalAlignment=VerticalAlignment.Center });
        Grid.SetColumn(reset,1); title.Children.Add(reset);
        fields.Children.Add(title);
        ComboBox Sizes(int value,Action<int> change,string hint="继承")
        {
            var sizes=new ComboBox { HorizontalAlignment=HorizontalAlignment.Stretch, MinWidth=0,
                MaxDropDownHeight=235, ItemsSource=new[] {hint}.Concat(Enumerable.Range(10,39).Select(x=>x.ToString())).ToArray(),
                SelectedIndex=value<=0 ? 0 : Math.Clamp(value,10,48)-9 };
            sizes.SelectionChanged+=(_,_)=>{
                if(sizes.SelectedIndex>=0) change(sizes.SelectedIndex==0 ? 0 : sizes.SelectedIndex+9);
            };
            return sizes;
        }
        Field("基础字号",Sizes(s.Size,n=>Model.Options=Current with { Size=n },"跟随主界面"));
        Field("休息提示",Sizes(s.RestSize,n=>Model.Options=Current with { RestSize=n }));
        Field("状态提示",Sizes(s.MessageSize,n=>Model.Options=Current with { MessageSize=n }));
        var table=new Grid { ColumnDefinitions=new("84,*,*") };
        int r=0;
        void Cells(string label,Control today,Control next)
        {
            table.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Control[] cells=[new TextBlock { Text=label,VerticalAlignment=VerticalAlignment.Center },today,next];
            for(int c=0;c<3;c++)
            {
                var cell=cells[c];
                cell.Margin=new Thickness(4,3,4,3);
                Grid.SetColumn(cell,c); Grid.SetRow(cell,r); table.Children.Add(cell);
            }
            r++;
        }
        Cells("元素",new TextBlock { Text="今天",FontWeight=FontWeight.SemiBold },new TextBlock { Text="下次",FontWeight=FontWeight.SemiBold });
        void Pair(string label,PartKind kind,Func<LineSizes,int,LineSizes> edit) =>
            Cells(label,Sizes(s.TodaySizes.For(kind),n=>Model.Options=Current with { TodaySizes=edit(Current.TodaySizes,n) }),
                Sizes(s.NextSizes.For(kind),n=>Model.Options=Current with { NextSizes=edit(Current.NextSizes,n) }));
        Pair("姓名",PartKind.Name,(x,n)=>x with { Name=n });
        Pair("标题",PartKind.Title,(x,n)=>x with { Title=n });
        Pair("日期",PartKind.Date,(x,n)=>x with { Date=n });
        Pair("名单序号",PartKind.Index,(x,n)=>x with { Index=n });
        Pair("分隔符",PartKind.Separator,(x,n)=>x with { Separator=n });
        Pair("临时标记",PartKind.Temporary,(x,n)=>x with { Temporary=n });
        fields.Children.Add(table);
        fields.Children.Add(new TextBlock { Text="「继承」沿用基础字号。「状态提示」用于未导入名单或还未开始轮换的情况。", FontSize=13,TextWrapping=TextWrapping.Wrap,Opacity=.75 });
    }

    void Choice(string label,string[] values,int selected,Func<int,DisplayOptions> edit)
    {
        var list=new ComboBox { ItemsSource=values, SelectedIndex=Math.Clamp(selected,0,values.Length-1),
            HorizontalAlignment=HorizontalAlignment.Stretch };
        list.SelectionChanged+=(_,_)=>{ if(list.SelectedIndex>=0) Model.Options=edit(list.SelectedIndex); };
        Field(label,list);
    }

    void Entry(string label,string text,Func<string,DisplayOptions> edit,string hint)
    {
        var input=new TextBox { Text=text, MaxLength=32, Watermark=hint };
        input.TextChanging+=(_,_)=>Model.Options=edit(input.Text??"");
        Field(label,input);
    }

    void Field(string label,Control editor)
    {
        var grid=new Grid { ColumnDefinitions=new("88,*") };
        grid.Children.Add(new TextBlock { Text=label, VerticalAlignment=VerticalAlignment.Center });
        Grid.SetColumn(editor,1); grid.Children.Add(editor); fields.Children.Add(grid);
    }
}
