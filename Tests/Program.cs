using DutyFlow;
using System.IO.Compression;
using System.Text;
using System.Text.Json;

int passed=0;
void Check(bool ok,string label)
{
    if(!ok) throw new Exception(label);
    passed++;
}
void Reject(Action a,string label)
{
    try { a(); } catch(FormatException) { passed++; return; }
    throw new Exception(label);
}
var start=new DateOnly(2027,1,2); // 星期六
var plan=new Plan { Start=start, Names=["甲","乙","丙","丁","戊"], Enabled=true };
void Day(Plan p,int i,string expect) => Check(string.Concat(p.People(start.AddDays(i)))==expect,$"{i} {expect}");
Day(plan,-1,""); Day(plan,0,"甲乙"); Day(plan,1,""); Day(plan,2,"丙丁"); Day(plan,3,"戊甲"); Day(plan,4,"乙丙");
Day(plan with { Start=start.AddDays(1) },2,"甲乙");
var pause=plan with { Off=[start.AddDays(1),start.AddDays(2),start.AddDays(3)] };
Day(pause,3,""); Day(pause,4,"丙丁");
Day(plan with {On=[start.AddDays(1)]},1,"丙丁");
Day(plan with {On=[start.AddDays(1)]},2,"戊甲");
Day(plan with {Count=1},2,"乙");
Day(plan with {Count=5},2,"甲乙丙丁戊");
var indexed=plan with {Names=Enumerable.Range(1,16).Select(i=>i.ToString()).ToArray(),
    Anchor=new(start.AddDays(2),15)};
indexed.Validate();
Day(indexed,0,"12"); Day(indexed,1,""); Day(indexed,2,"1516"); Day(indexed,3,"12");
Check(indexed.FirstIndex(start.AddDays(4))==3,"continue after wrapping");
Day(indexed with {Count=1},2,"15");
Day(indexed with {Count=1},3,"16");
Day(indexed with {Off=[start.AddDays(2)]},3,"1516");
Day(indexed with {Anchor=new(start.AddDays(1),15)},2,"1516");
var replaced=indexed with {Anchor=new(start.AddDays(4),8)};
Day(replaced,2,"34"); Day(replaced,4,"89"); Day(replaced,5,"1011");
Day(Plan.Read(JsonSerializer.Serialize(replaced),start,out _),5,"1011");
Day(replaced with {Anchor=null},4,"78");
var old=JsonSerializer.Serialize(new {plan.Names,plan.Start,Indices=new Dictionary<DateOnly,int>{
    [start.AddDays(8)]=4,[start.AddDays(1)]=3,[start.AddDays(4)]=2}});
var migrated=Plan.Read(old,start.AddDays(5),out bool multiple);
Check(multiple && migrated.Anchor==new DutyIndex(start.AddDays(4),2),"migrate most recent active index");
Day(migrated,8,"");
Day(migrated,9,"戊甲"); // 从第 2 位起轮换四天，跳过周日，旧版未来索引不得再次生效。
var invalidOld=JsonSerializer.Serialize(new {plan.Names,plan.Start,Indices=new Dictionary<DateOnly,int>{
    [start.AddDays(-2)]=1,[start.AddDays(1)]=0,[start.AddDays(2)]=6}});
Check(Plan.Read(invalidOld,start.AddDays(4),out var backup).Anchor==null && backup,"invalid legacy anchors fall back to automatic");
var multiTemp=migrated with { Temporary=new() { [start.AddDays(4)]=["临甲"],[start.AddDays(5)]=["临乙"] }};
Day(multiTemp,4,"临甲"); Day(multiTemp,5,"临乙"); Day(multiTemp,6,"乙丙");
var singleOld=JsonSerializer.Serialize(new {plan.Names,plan.Start,Indices=new Dictionary<DateOnly,int>{[start]=4}});
Check(Plan.Read(singleOld,start,out var many).Anchor==new DutyIndex(start,4) && !many,"single legacy index preserved");
Check(Plan.Read(old,start,out _).Anchor==new DutyIndex(start.AddDays(1),3),"migrate nearest future index");
Check(Plan.Read(old,start.AddDays(10),out _).Anchor==new DutyIndex(start.AddDays(8),4),"migrate last index");
Check(!JsonSerializer.Serialize(migrated).Contains("Indices"),"only one index field saved");
Check(Plan.Read(JsonSerializer.Serialize(plan),start,out _).Anchor==null,"automatic mode");
Reject(()=>(plan with {Anchor=new(start,0)}).Validate(),"zero index");
Reject(()=>(plan with {Anchor=new(start,6)}).Validate(),"past end");
Check(plan.Due(new(2027,1,2,7,20,58))=="20270102-0720","current minute");
Check(plan.Due(new(2027,1,2,17,30,0))=="20270102-1730","second alarm");
Check(plan.Due(new(2027,1,2,7,21,0))==null,"no late alarm");
Check(plan.Due(new(2027,1,3,7,20,0))==null,"Sunday");
Check(pause.Due(new(2027,1,4,7,20,0))==null,"holiday");
Check((plan with {Enabled=false}).Due(new(2027,1,2,7,20,0))==null,"disabled");
Check(Plan.ParseTimes("7:20 17：30，07:20").SequenceEqual(plan.Times),"time normalization");
Reject(()=>Plan.ParseTimes("25:30"),"bad date");
Reject(()=>(plan with {Count=6}).Validate(),"too many");
Reject(()=>(plan with {Weekly=[..Enum.GetValues<DayOfWeek>()]}).Validate(),"no weekdays");
Check(JsonSerializer.Deserialize<Plan>(JsonSerializer.Serialize(pause))!.Label(start.AddDays(4))=="丙、丁","restart");
var rng=new Random(47);
for(int run=0;run<40;run++)
{
    var p=plan with { Start=new(2026,1,1), Weekly=[DayOfWeek.Sunday,(DayOfWeek)rng.Next(7)], On=[],Off=[],Count=rng.Next(1,6) };
    int n=0;
    for(int i=0;i<1100;i++)
    {
        var d=p.Start.AddDays(i);
        if(rng.Next(12)==0) p.Off.Add(d); else if(rng.Next(15)==0) p.On.Add(d);
        Check(p.Elapsed(d)==n,"rotation drift "+d);
        if(!p.Rest(d)) n++;
    }
}
void Parse(string input,string expect) => Check(string.Join("|",Roster.Parse(input))==expect,input);
Parse("姓名\r\n甲\r\n乙\r\n\r\n丙","甲|乙|丙");
Parse("甲、乙,丙；丁 戊\n甲","甲|乙|丙|丁|戊|甲");
Parse("1.王伟\n2、李红\n3 赵云","王伟|李红|赵云");
Parse("学号\t姓名\t班级\n101\t小明\t三班\n102\t小红\t三班","小明|小红");
Parse("1\t小明\n2\t小红","小明|小红");
Parse(Roster.Read(new MemoryStream(Encoding.UTF8.GetBytes("序号,姓名,其他\n1,\"王一\",A\n2,张二,B")), "a.csv"),"王一|张二");
using var stream=new MemoryStream();
using (var zip=new ZipArchive(stream,ZipArchiveMode.Create,true))
{
    void Entry(string file,string xml){ using var w=new StreamWriter(zip.CreateEntry(file).Open()); w.Write(xml); }
    Entry("xl/workbook.xml","<book><sheet id='a'/></book>");
    Entry("xl/_rels/workbook.xml.rels","<rels><r Id='a' Target='worksheets/sheet3.xml'/></rels>");
    Entry("xl/sharedStrings.xml","<sst><si><t>姓名</t></si><si><t>小华</t></si></sst>");
    Entry("xl/worksheets/sheet3.xml","<sheet><row><c r='B1' t='s'><v>0</v></c></row><row><c r='A2'><v>001</v></c><c r='B2' t='s'><v>1</v></c></row><row><c r='B3' t='inlineStr'><is><t>小明</t></is></c></row></sheet>");
}
stream.Position=0;
Parse(Roster.Read(stream,"a.xlsx"),"小华|小明");
Check(Holidays.Ranges.Where(x=>x.Year==2026).Sum(x=>x.To-x.From+1)==33 && Holidays.Ranges.Where(x=>x.Year==2027).Sum(x=>x.To-x.From+1)==29,"holiday source totals");
(string,string) ContentOf(DisplayLine line)=>(line.Title,line.Text);
Check(multiTemp.NextRotation(start.AddDays(4))==start.AddDays(6),"preview skips temporary days");
Check((multiTemp with {Off=[start.AddDays(6)]}).NextRotation(start.AddDays(4))==start.AddDays(7),"preview skips temporary and rest");
Check(plan.NextRotation(start.AddDays(-4))==start,"preview before start");
Check((plan with {Off=[DateOnly.MaxValue]}).NextRotation(DateOnly.MaxValue)==null,"preview upper bound");
var standard=new DisplayOptions();
Check(ContentOf(standard.Format(plan,start).Single())==("值日","甲、乙"),"original appearance");
var both=standard with {Mode=DisplayMode.Both, ShowIndex=true, Title="今日", NextTitle="下组", Separator=" / "};
var view=both.Format(pause with { Anchor=new(start.AddDays(4),5) },start);
Check(ContentOf(view[0])==("今日","1·甲 / 2·乙"),"label and order");
Check(ContentOf(view[1])==("下组 1月6日","5·戊 / 1·甲"),"next skips holidays and wraps");
Check(both.Format(plan,start.AddDays(1))[0].Rest,"rest highlight");
Check((both with {Rest=RestMode.Hide}).Format(plan,start.AddDays(1)).Length==0,"rest hidden");
Check((both with {Rest=RestMode.Next}).Format(plan,start.AddDays(1)).Single().Text=="3·丙 / 4·丁","rest preview");
Check((standard with {RestText="不用打扫"}).Format(plan,start.AddDays(1)).Single().Text=="不用打扫","custom rest");
Check(ContentOf((standard with {Title="",Separator=""}).Format(plan,start).Single())==("","甲乙"),"compact");
Check((both with {Mode=DisplayMode.Next}).Format(plan,start.AddDays(-3)).Single().Text=="1·甲 / 2·乙","future start");
Check(standard.Format(new Plan(),start).Single().Text.Contains("导入名单"),"empty plan");
var legacy=JsonSerializer.Deserialize<DisplayOptions>("""{"Size":22}""")!;
foreach(var kind in Enum.GetValues<PartKind>())
    Check(legacy.ResolveSize(kind,false)==22 && legacy.ResolveSize(kind,true)==22,"inherit old size");
var styled=both with {Size=16, TodaySizes=new(11,12,13,14,15,16), NextSizes=new(21,22,23,24,25,26),RestSize=30, ShowDate=true};
PartKind[] roles=[PartKind.Title,PartKind.Date,PartKind.Name,PartKind.Index,PartKind.Separator,PartKind.Temporary];
for(int i=0;i<roles.Length;i++)
    Check(styled.ResolveSize(roles[i],false)==11+i && styled.ResolveSize(roles[i],true)==21+i,"individual font sizes");
Check(styled.ResolveSize(PartKind.Rest,false)==30,"rest size");
Check((styled with {MessageSize=15}).ResolveSize(PartKind.Message,false)==15,"status size");
Check((styled with {RestSize=99}).ResolveSize(PartKind.Rest,false)==48,"size bound");
Check((styled with {NextSizes=new()}).ResolveSize(PartKind.Index,true)==16,"inherit base size");
Check(standard.ResolveSize(PartKind.Name,true)==0,"inherit host font");
var parts=styled.Format(plan,start);
Check(!parts[0].Next && parts[1].Next && (styled with {Mode=DisplayMode.Next}).Format(plan,start)[0].Next,"next only uses next size");
Check(parts[0].Header.Select(x=>x.Kind).SequenceEqual([PartKind.Title,PartKind.Date]),"date and title separate");
Check(parts[0].Body.Select(x=>x.Kind).SequenceEqual([PartKind.Index,PartKind.Name,PartKind.Separator,PartKind.Index,PartKind.Name]),"separate index and separator");
Check(styled.Format(plan,start.AddDays(1))[0].Body.Single().Kind==PartKind.Rest,"rest role");
Check(JsonSerializer.Deserialize<DisplayOptions>(JsonSerializer.Serialize(styled))==styled,"font persistence");
var widget=new DutyComponentSettings {Options=both};
Check(JsonSerializer.Deserialize<DutyComponentSettings>(JsonSerializer.Serialize(widget))!.Options==both,"widget persistence");
Check(new DutyComponentSettings().Options==standard,"independent instance");
var special=plan with {Temporary=new(){[start]=["小林","小许","小方"],[start.AddDays(2)]=["小陈"]}};
Day(special,0,"小林小许小方"); Day(special,1,""); Day(special,2,"小陈"); Day(special,3,"甲乙"); Day(special,4,"丙丁");
Check(special.FirstIndex(start)==0,"temporary has no roster number");
Check(special.Due(new DateTime(2027,1,2,7,20,0))!=null,"temporary alarm");
Check(ContentOf(both.Format(special,start)[1])==("下组 临时 1月4日","小陈"),"temporary preview without fake index");
var closed=special with {Off=[start]};
Day(closed,0,""); Day(closed,3,"甲乙");
Check(closed.Due(new DateTime(2027,1,2,7,20,0))==null,"rest cancels temporary alarm");
var sub=plan with {On=[start.AddDays(1)],Temporary=new(){[start.AddDays(1)]=["小杨"]}};
Day(sub,1,"小杨"); Day(sub,2,"丙丁");
Day(sub with {On=[]},2,"丙丁");
Day(special with {Anchor=new(start,4)},3,"丁戊");
Day(special with {Anchor=new(start.AddDays(3),5)},3,"戊甲");
var saved=JsonSerializer.Deserialize<Plan>(JsonSerializer.Serialize(special with {ShowLunar=false}))!;
Check(!saved.ShowLunar,"lunar preference");
Day(saved,0,"小林小许小方"); Day(saved,3,"甲乙");
saved.Temporary.Clear(); Day(saved,2,"丙丁");
Check(Lunar.Label(new(2027,2,6),true)=="正月初一","new year");
Check(Lunar.Label(new(2027,2,5),true)=="腊月廿九","new year eve");
Check(Lunar.Label(new(2025,7,25),true)=="闰六月初一","leap month");
Check(Lunar.Label(new(2025,10,6),true)=="八月十五","after leap month");
Check(Lunar.Label(new(2027,2,20))=="十五","short lunar");
Check(Lunar.Label(DateOnly.MinValue)=="" && Lunar.Label(DateOnly.MaxValue)=="","lunar limits");
var randomPlan=plan with {Off=[],On=[],Temporary=[]};
int consumed=0;
for(int i=0;i<1400;i++)
{
    var date=start.AddDays(i);
    if (i%17==0) randomPlan.Off.Add(date);
    else if (i%13==0) randomPlan.On.Add(date);
    if (i%5==0) randomPlan.Temporary[date]=["临时"];
    Check(randomPlan.Elapsed(date)==consumed,"interleaved dates");
    if (!randomPlan.Rest(date) && !randomPlan.Temporary.ContainsKey(date)) consumed++;
}
Console.WriteLine($"Passed {passed} assertions");

