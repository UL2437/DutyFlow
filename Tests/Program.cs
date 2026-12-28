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
    Indices=new(){[start.AddDays(2)]=15}};
indexed.Validate();
Day(indexed,0,"12"); Day(indexed,1,""); Day(indexed,2,"1516"); Day(indexed,3,"12");
Check(indexed.FirstIndex(start.AddDays(4))==3,"continue after wrapping");
Day(indexed with {Count=1},2,"15");
Day(indexed with {Count=1},3,"16");
Day(indexed with {Off=[start.AddDays(2)]},3,"1516");
Day(indexed with {Indices=new(){[start.AddDays(1)]=15}},2,"1516");
var multi=indexed with {Indices=new(){[start.AddDays(4)]=8,[start.AddDays(2)]=15}};
Day(multi,2,"1516"); Day(multi,4,"89"); Day(multi,5,"1011");
Day(JsonSerializer.Deserialize<Plan>(JsonSerializer.Serialize(multi))!,5,"1011");
multi.Indices.Remove(start.AddDays(4));
Day(multi,4,"34");
multi.Indices.Clear();
Day(multi,2,"34");
Reject(()=>(plan with {Indices=new(){[start]=0}}).Validate(),"zero index");
Reject(()=>(plan with {Indices=new(){[start]=6}}).Validate(),"past end");
Check(JsonSerializer.Deserialize<Plan>("{}")!.Indices.Count==0,"legacy settings");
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
Console.WriteLine($"Passed {passed} assertions");

