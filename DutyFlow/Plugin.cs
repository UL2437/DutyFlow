using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using ClassIsland.Core;
using ClassIsland.Core.Abstractions;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Abstractions.Services.NotificationProviders;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Extensions.Registry;
using ClassIsland.Core.Models.Notification;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Text.Json;

namespace DutyFlow;

[PluginEntrance]
public sealed class Plugin : PluginBase
{
    internal static Plan Current { get; private set; } = new();
    internal static string Warning { get; private set; } = "";
    internal static event Action? Changed;
    internal static DutyNotice? Notice;
    static string folder = "";
    static string SettingsFile => Path.Combine(folder,"plan.json");
    static string StampFile => Path.Combine(folder,"last.txt");
    static string last = "";
    static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);
    static DateOnly day = Today;
    static DispatcherTimer? timer;

    public override void Initialize(HostBuilderContext context, IServiceCollection services)
    {
        folder = PluginConfigFolder;
        try
        {
            if (File.Exists(SettingsFile))
            {
                var plan = JsonSerializer.Deserialize<Plan>(File.ReadAllText(SettingsFile))!;
                plan.Validate();
                Current = plan;
            }
            if (File.Exists(StampFile)) last = File.ReadAllText(StampFile);
        }
        catch (Exception ex) { Warning = "读取配置失败，请检查 plan.json 和备份。"+ex.Message; }
        services.AddSettingsPage<DutyPage>();
        services.AddComponent<DutyComponent>();
        services.AddNotificationProvider<DutyNotice>();
        AppBase.Current.AppStarted += (_,_) => Dispatcher.UIThread.Post(() =>
        {
            timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            timer.Tick += (_,_) => Tick();
            timer.Start();
            Tick();
        });
        AppBase.Current.AppStopping += (_,_) => timer?.Stop();
    }

    internal static void Save(Plan p)
    {
        p.Validate();
        Directory.CreateDirectory(folder);
        var tmp = SettingsFile + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(p, new JsonSerializerOptions { WriteIndented = true }));
        if (File.Exists(SettingsFile))
            File.Replace(tmp,SettingsFile,SettingsFile+(Warning.Length>0 ? ".invalid" : ".bak"));
        else File.Move(tmp,SettingsFile);
        Current = p;
        Warning = "";
        Changed?.Invoke();
    }

    static void Tick()
    {
        if (day != Today) { day = Today; Changed?.Invoke(); }
        var now = DateTime.Now;
        var key = Current.Due(now);
        if (key == null || key == last || Notice == null) return;
        try
        {
            Notice.Send(Current.Label(DateOnly.FromDateTime(now)),false);
            last = key;
            File.WriteAllText(StampFile, key);
        }
        catch (Exception ex)
        {
            last = key;
            Warning = "提醒发送或记录失败。"+ex.Message;
        }
    }
}

[NotificationProviderInfo("c57d8d2e-c345-4f3f-abf1-e3c0a40d9149","值日轮班","\ue02b","显示今日值日生名单")]
public sealed class DutyNotice : NotificationProviderBase
{
    public DutyNotice() => Plugin.Notice = this;
    internal void Send(string names, bool test) => ShowNotification(new NotificationRequest
    {
        MaskContent = NotificationContent.CreateTwoIconsMask(test ? "值日提醒 · 测试" : "今日值日生",
            hasRightIcon:false, factory: x => { x.Duration = TimeSpan.FromSeconds(2); x.IsSpeechEnabled = false; }),
        OverlayContent = names.Length > 22 ? NotificationContent.CreateRollingTextContent(names,TimeSpan.FromSeconds(16),1,x=>x.IsSpeechEnabled=false) : NotificationContent.CreateSimpleTextContent(names,
            factory: x => { x.Duration = TimeSpan.FromSeconds(10); x.IsSpeechEnabled = false; })
    });
}

[ComponentInfo("1d3aefcf-5bca-478c-b8c1-4fc13bb99ae6","今日值日生","lucide(\ue0ff)","按有效值日天数自动更新")]
public sealed class DutyComponent : ComponentBase
{
    readonly TextBlock text = new() { VerticalAlignment = VerticalAlignment.Center };
    readonly Border badge = new() { CornerRadius=new Avalonia.CornerRadius(5), VerticalAlignment=VerticalAlignment.Center };
    public DutyComponent()
    {
        badge.Child = text;
        Content = badge;
        AttachedToVisualTree += (_,_) => { Plugin.Changed += Refresh; Refresh(); };
        DetachedFromVisualTree += (_,_) => Plugin.Changed -= Refresh;
        Refresh();
    }
    void Refresh()
    {
        var p = Plugin.Current;
        var d = DateOnly.FromDateTime(DateTime.Today);
        var rest=p.Names.Length>0 && d>=p.Start && p.Rest(d);
        badge.Background=rest ? DutyPage.Accent : null;
        badge.Padding=rest ? new Avalonia.Thickness(6,1) : default;
        if (rest) text.Foreground=DutyPage.Ink;
        else text.ClearValue(ForegroundProperty);
        text.Text = p.Names.Length == 0 ? "请在「值日轮班」中导入名单" :
            d < p.Start ? $"值日从 {p.Start:M月d日} 开始" : p.Rest(d) ? "今日免值日" : "值日  "+p.Label(d);
    }
}

