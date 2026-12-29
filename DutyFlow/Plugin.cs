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
                var plan = Plan.Read(File.ReadAllText(SettingsFile),Today,out var multiple);
                Current = plan;
                if (multiple)
                {
                    var backup=SettingsFile+".before-single-index-"+DateTime.Now.ToString("yyyyMMdd-HHmmssfff")+".bak";
                    File.Copy(SettingsFile,backup);
                    Save(plan);
                    MigrationMessage=plan.Anchor is { } a
                        ? $"旧版多条索引已备份，保留 {a.Date:yyyy-MM-dd} 第 {a.Position} 位。"
                        : "旧版索引已备份，没有有效索引，使用自动轮换。";
                }
            }
            if (File.Exists(StampFile)) last = File.ReadAllText(StampFile);
        }
        catch (Exception ex) { Warning = "读取配置失败，请检查 plan.json 和备份。"+ex.Message; }
        services.AddSettingsPage<DutyPage>();
        services.AddComponent<DutyComponent, DutyComponentEditor>();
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

    internal static string MigrationMessage { get; private set; } = "";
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
        MigrationMessage = "";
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
