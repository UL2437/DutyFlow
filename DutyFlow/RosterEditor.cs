using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace DutyFlow;

internal sealed class RosterEditor : Window
{
    readonly TextBox input=new() {
        AcceptsReturn=true, TextWrapping=TextWrapping.Wrap, FontSize=17, Padding=new Thickness(12),
        VerticalContentAlignment=VerticalAlignment.Top,
        Watermark="在这里输入姓名，或直接粘贴 Excel 的姓名列。"
    };
    readonly ListBox list=new();
    readonly TextBlock note=new() { TextWrapping=TextWrapping.Wrap, VerticalAlignment=VerticalAlignment.Center };
    readonly TextBlock total=new() { FontWeight=FontWeight.SemiBold, FontSize=16, VerticalAlignment=VerticalAlignment.Center };
    readonly Button up,down,remove,confirm,normalize;
    string[] names=[];
    public RosterEditor(string[] original)
    {
        Title="编辑班级名单 · 值日轮班";
        Width=860; Height=640; MinWidth=600; MinHeight=430;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        CanResize=true;
        ShowInTaskbar=false;
        var root=new Grid { Margin=new Thickness(20), RowDefinitions=new("Auto,*,Auto") };
        var header=new Grid { ColumnDefinitions=new("*,Auto") };
        header.Children.Add(new TextBlock { Text="编辑班级名单",FontWeight=FontWeight.SemiBold,FontSize=22,
            VerticalAlignment=VerticalAlignment.Center });
        normalize=ButtonFor("每行一人",()=>Replace(names,-1));
        var actions=Bar(ButtonFor("导入文件",Import),normalize,
            ButtonFor("还原原名单",()=>Replace(original,-1)));
        Grid.SetColumn(actions,1); header.Children.Add(actions);
        root.Children.Add(header);
        var panels=new Grid { ColumnDefinitions=new("5*,4*"), Margin=new Thickness(0,16) };
        Grid.SetRow(panels,1); root.Children.Add(panels);
        var left=new Grid { RowDefinitions=new("Auto,*,Auto"), Margin=new Thickness(0,0,14,0) };
        panels.Children.Add(left);
        left.Children.Add(new TextBlock { Text="批量输入", FontSize=16, FontWeight=FontWeight.SemiBold,Margin=new Thickness(0,0,0,10) });
        input.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty,ScrollBarVisibility.Auto);
        Grid.SetRow(input,1); left.Children.Add(input);
        var helper=new TextBlock { Text="用换行、空格、逗号或顿号分隔姓名。可直接修改左侧文字，右侧会同步更新。",FontSize=13,
            TextWrapping=TextWrapping.Wrap,Opacity=.78,Margin=new Thickness(0,10,0,0) };
        Grid.SetRow(helper,2); left.Children.Add(helper);
        var right=new Grid { RowDefinitions=new("Auto,*,Auto") };
        Grid.SetColumn(right,1); panels.Children.Add(right);
        total.Margin=new Thickness(0,0,0,10); right.Children.Add(total);
        Grid.SetRow(list,1); right.Children.Add(list);
        up=ButtonFor("上移",()=>Move(-1)); down=ButtonFor("下移",()=>Move(1));
        remove=ButtonFor("删除选中",Remove);
        var tools=Bar(up,down,remove);
        tools.Margin=new Thickness(0,10,0,0);
        Grid.SetRow(tools,2); right.Children.Add(tools);
        confirm=ButtonFor("应用到草稿",()=>Close(names));
        confirm.Background=DutyPage.Accent; confirm.Foreground=DutyPage.Ink;
        var footer=new Grid { ColumnDefinitions=new("*,Auto") };
        var buttons=Bar(ButtonFor("取消",()=>Close()),confirm);
        Grid.SetColumn(buttons,1); footer.Children.Add(buttons);
        note.Margin=new Thickness(0,0,12,0); footer.Children.Add(note);
        Grid.SetRow(footer,2); root.Children.Add(footer);
        Content=root;
        input.TextChanging+=(_,_)=>Parse();
        list.SelectionChanged+=(_,_)=>Buttons();
        KeyDown+=(_,e)=>{ if(e.Key==Key.Escape) Close(); };
        Opened+=(_,_)=>input.Focus();
        Replace(original,-1);
    }

    static StackPanel Bar(params Button[] buttons)
    {
        var row=new StackPanel { Orientation=Orientation.Horizontal, Spacing=6 };
        foreach (var b in buttons) row.Children.Add(b);
        return row;
    }
    static Button ButtonFor(string title,Action click)
    {
        var b=new Button { Content=title, Padding=new Thickness(10,6), CornerRadius=new CornerRadius(6) };
        b.Click+=(_,_)=>click();
        return b;
    }
    void Buttons()
    {
        int i=list.SelectedIndex;
        remove.IsEnabled=i>=0;
        up.IsEnabled=i>0;
        down.IsEnabled=i>=0 && i<names.Length-1;
    }
    void Parse()
    {
        try
        {
            names=Roster.Parse(input.Text??"");
            var duplicates=names.GroupBy(x=>x).Where(g=>g.Count()>1).Take(4).Select(g=>g.Key).ToArray();
            note.Text=names.Length==0 ? "请粘贴姓名或导入名单。" : duplicates.Length>0 ? "重名已保留，请核对 "+string.Join("、",duplicates)
                : "应用后，请在设置页点「保存并应用」。";
        }
        catch (Exception e) { names=[]; note.Text=e.Message; }
        total.Text=$"轮换顺序  ·  {names.Length} 人";
        list.ItemsSource=names.Select((n,i)=>$"{i+1,3}    {n}").ToArray();
        normalize.IsEnabled=confirm.IsEnabled=names.Length>0;
        Buttons();
    }
    void Replace(string[] people,int selection)
    {
        var text=string.Join("\n",people);
        if (input.Text==text) Parse(); else input.Text=text;
        list.SelectedIndex=Math.Min(selection,names.Length-1);
        if (list.SelectedIndex>=0) list.ScrollIntoView(list.SelectedIndex);
    }
    void Move(int delta)
    {
        int i=list.SelectedIndex,j=i+delta;
        if (i<0 || j<0 || j>=names.Length) return;
        var copy=names.ToArray();
        (copy[i],copy[j])=(copy[j],copy[i]);
        Replace(copy,j);
    }
    void Remove()
    {
        int i=list.SelectedIndex;
        if (i>=0) Replace(names.Where((_,n)=>n!=i).ToArray(),i);
    }
    async void Import()
    {
        try
        {
            if (await ImportFile(this) is { } loaded) Replace(loaded,-1);
        }
        catch (Exception e) { note.Text="导入失败。"+e.Message; }
    }
    internal static async Task<string[]?> ImportFile(Window owner)
    {
        var files=await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions {
            Title="导入姓名列 · 替换当前草稿", AllowMultiple=false,
            FileTypeFilter=[new FilePickerFileType("名单") { Patterns=["*.xlsx","*.txt","*.csv","*.tsv"] }]
        });
        if (files.Count==0) return null;
        await using var stream=await files[0].OpenReadAsync();
        try
        {
            var file=files[0].Name;
            var result=await Task.Run(()=>Roster.Parse(Roster.Read(stream,file)));
            if (result.Length==0) throw new FormatException("没有找到姓名，原名单已保留。");
            return result;
        }
        catch (System.Text.DecoderFallbackException) { throw new FormatException("请另存为 UTF-8，或直接粘贴姓名列。"); }
    }
}
