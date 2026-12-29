using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DutyFlow;

public sealed partial class DutyPage
{
    readonly ComboBox indexPicker=new() { PlaceholderText="按姓名选择",Width=154,MaxDropDownHeight=260 };
    readonly TextBlock indexState=Txt("",13,true), indexCaption=Note(""), oldGroup=Note("");
    readonly Button saveIndex=new(), undoIndex=new(), automatic=new();
    readonly Button minus=new(), plus=new();
    WrapPanel indexActions=null!;
    string[] indexChoices=[];
    int previewPosition;

    Control IndexCard()
    {
        indexPicker.SelectionChanged+=(_,_)=>{
            int i=indexPicker.SelectedIndex;
            if(i<0 || i>=roster.Length) return;
            indexPicker.SelectedIndex=-1;
            index.Text=(i+1).ToString();
        };
        void Step(Button b,string label,int delta)
        {
            b.Content=label;
            b.Width=b.Height=40;
            b.Padding=default;
            b.FontSize=20;
            b.HorizontalContentAlignment=HorizontalAlignment.Center;
            b.CornerRadius=new CornerRadius(7);
            b.Click+=(_,_)=>{
                if(roster.Length==0) return;
                int n=int.TryParse(index.Text,out var value) && value>=1 && value<=roster.Length
                    ? value : Math.Max(1,previewPosition);
                index.Text=((n-1+delta+roster.Length)%roster.Length+1).ToString();
            };
        }
        Step(minus,"−",-1); Step(plus,"+",1);
        index.GotFocus+=(_,_)=>index.SelectAll();
        ToolTip.SetTip(index,"输入当天第一位值日生的名单序号");
        ToolTip.SetTip(minus,"上一位"); ToolTip.SetTip(plus,"下一位");
        var steps=new StackPanel { Orientation=Orientation.Horizontal,Spacing=5 };
        steps.Children.Add(minus);steps.Children.Add(index);steps.Children.Add(plus);
        var badge=new Border { Child=indexState,CornerRadius=new CornerRadius(6), Padding=new Thickness(9,4),
            Background=Accent };
        indexState.Foreground=Ink;
        automatic.Content="恢复自动"; automatic.Click+=(_,_)=>ClearIndex();
        undoIndex.Content="撤销修改"; undoIndex.Click+=(_,_)=>{
            var saved=Plugin.Current.Anchor;
            anchorDay=saved?.Date;
            anchorText=saved?.Position.ToString()??"";
            loadingIndex=true;
            index.Text=anchorDay==SelectedDay ? anchorText : "";
            loadingIndex=false;
            Update();
        };
        saveIndex.Background=Accent; saveIndex.Foreground=Ink;
        saveIndex.FontWeight=FontWeight.SemiBold;
        saveIndex.Click+=(_,_)=>Save();
        var header=new Grid { ColumnDefinitions=new("*,Auto") };
        header.Children.Add(Row(Txt("值日索引",18,true),badge));
        Grid.SetColumn(automatic,1);header.Children.Add(automatic);
        var result=Col(4,indexCaption,oldGroup,indexHint);
        var previewBox=new Border { BorderBrush=Accent,BorderThickness=new Thickness(3,0,0,0),
            Padding=new Thickness(12,2,0,2),Child=result,Margin=new Thickness(0,4) };
        indexActions=Row(undoIndex,saveIndex);
        indexActions.HorizontalAlignment=HorizontalAlignment.Right;
        var card=Card(header,
            Row(Txt("生效日期"),indexDate,Btn("今天",()=>indexDate.SelectedDate=DateTime.Today),jumpToAnchor),
            Row(Txt("起始序号"),steps,indexPicker),previewBox,anchorNote,indexActions);
        card.BorderThickness=new Thickness(1);
        card.BorderBrush=Brush.Parse("#55E6A70A");
        return card;
    }

    void UpdateIndexState()
    {
        var saved=Plugin.Current.Anchor;
        bool pending=anchorDay!=saved?.Date || anchorText!=(saved?.Position.ToString()??"");
        indexState.Text=pending ? "待保存" : saved==null ? "自动轮换" : "已指定";
        indexActions.IsVisible=saveIndex.IsVisible=pending;

        saveIndex.IsEnabled=false;
        automatic.IsEnabled=anchorDay!=null;
        jumpToAnchor.IsVisible=anchorDay!=null && anchorDay!=SelectedDay;
        if(!ReferenceEquals(indexChoices,roster))
        {
            indexChoices=roster;
            indexPicker.ItemsSource=roster.Select((n,i)=>$"{i+1} · {n}").ToArray();
        }
        indexPicker.PlaceholderText=anchorDay==SelectedDay && int.TryParse(anchorText,out var n) && n>=1 && n<=roster.Length
            ? roster[n-1] : "按姓名选择";
        indexPicker.IsEnabled=plus.IsEnabled=minus.IsEnabled=index.IsEnabled=roster.Length>0;
        previewPosition=0;
        index.Watermark="自动";
        indexCaption.Text="轮换预览";
        oldGroup.IsVisible=false;
        anchorNote.Text=anchorDay is DateOnly a
            ? $"唯一索引  {a:yyyy-MM-dd} · 第 {anchorText} 位"
            : pending ? "保存后清除索引，按起始日自动轮换。" : "输入序号或按姓名选择第一位值日生。灰色数字为自动推算。";

        if(pending && saved is { } prev && anchorDay!=null)
            anchorNote.Text=$"将替换 {prev.Date:yyyy-MM-dd} 第 {prev.Position} 位的索引。"+
                (anchorDay!=SelectedDay ? $"新索引为 {anchorDay:yyyy-MM-dd} 第 {anchorText} 位。" : "")+
                (prev.Date<anchorDay ? "此前的排班也可能变化。" : "");
        if (anchorDay is DateOnly day && start.SelectedDate is DateTime begin && day<DateOnly.FromDateTime(begin))
            anchorNote.Text+="  ·  早于起始日，该索引不生效。";
    }

    void PreviewIndex(Plan p)
    {
        var first=SelectedDay;
        var next=p.NextRotation(first);
        if (next==null) { indexHint.Text="此后没有正常轮班日"; return; }
        var day=next.Value;
        previewPosition=p.FirstIndex(day);
        index.Watermark=previewPosition.ToString();
        var reason=first<p.Start ? "尚未开始" : p.Rest(first) ? "当天休息" : p.IsTemporary(first) ? "临时值日" : "";
        indexCaption.Text=(reason.Length>0 ? reason+"，顺延至 " : "")+$"{day:M月d日}  ·  从第 {previewPosition} 位开始";
        indexHint.Text=p.Label(day);
        saveIndex.IsEnabled=true;
        if(!saveIndex.IsVisible) return;
        var original=p with { Anchor=Plugin.Current.Anchor };
        if(original.Anchor is { } a && a.Position>p.Names.Length) return;
        var previous=original.FirstIndex(day);
        if(previewPosition==previous) return;
        oldGroup.IsVisible=true;
        oldGroup.Text=$"原安排  ·  第 {previous} 位起   {original.Label(day)}";
        indexHint.Text="新安排   "+p.Label(day);
    }
}
