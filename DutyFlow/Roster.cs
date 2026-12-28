using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Microsoft.VisualBasic.FileIO;

namespace DutyFlow;

public static class Roster
{
    private static readonly string[] Headers = ["姓名","学生姓名","名字","学生名字","name","值日生","名单"];

    public static string[] Parse(string text)
    {
        if (text.Length > 200000) throw new FormatException("名单太长，请只复制姓名列。");
        var rows = text.Trim('\r','\n','\uFEFF').Replace("\r\n","\n").Replace('\r','\n').Split('\n')
            .Where(x => !string.IsNullOrWhiteSpace(x)).ToArray();
        if (rows.Length == 0) return [];
        var fields = rows.Select(row => Regex.Split(row, @"[\t,，]").Select(x => x.Trim().Trim('"')).ToArray()).ToArray();
        int col = Array.FindIndex(fields[0], x => Headers.Contains(x, StringComparer.OrdinalIgnoreCase));
        if (col >= 0 && fields[0].Length > 1 && rows.Length > 1)
            return Check(fields.Skip(1).Select(x => x.ElementAtOrDefault(col) ?? "").Where(x => x.Length > 0));
        if (fields.All(x => x.Length == 2 && x[0].All(char.IsDigit) && x[1].Any(char.IsLetter)))
            return Check(fields.Select(x => x[1]));
        var clean = rows.Select(row => Regex.Replace(row.Trim(), @"^\d{1,5}(?:[.．、:：)）]|\s+)\s*(?=[^\d\s])", ""));
        var names = clean.SelectMany(row => Regex.Split(row, @"[\s,，、;；]+"))
            .Select(x => x.Trim('"')).Where(x => x.Length > 0).ToList();
        if (names.Count > 0 && Headers.Contains(names[0], StringComparer.OrdinalIgnoreCase)) names.RemoveAt(0);
        return Check(names);
    }

    static string[] Check(IEnumerable<string> values)
    {
        var names=values.ToArray();
        if (names.Any(x => x.Length > 40) || names.Length > 3000) throw new FormatException("名单过长，请检查分隔符。");
        if (names.Any(x => x.All(char.IsDigit)) && names.Any(x => x.Any(char.IsLetter)))
            throw new FormatException("检测到数字列，请只复制姓名列，或保留「姓名」表头。");
        return names;
    }

    public static string Read(Stream stream, string fileName)
    {
        if (fileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)) return Excel(stream);
        using var reader = new StreamReader(stream, new UTF8Encoding(false,true), true);
        char[] buffer = new char[200001];
        int size = reader.ReadBlock(buffer,0,buffer.Length);
        if (size == buffer.Length) throw new FormatException("请导入小于 20 万字的名单。");
        var text = new string(buffer,0,size);
        if (!fileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) return text;
        using var csv = new TextFieldParser(new StringReader(text));
        csv.SetDelimiters(",");
        var lines = new List<string>();
        while (!csv.EndOfData) lines.Add(string.Join("\t", csv.ReadFields() ?? []));
        return string.Join("\n", lines);
    }

    static string Excel(Stream input)
    {
        using var archive = new ZipArchive(input,ZipArchiveMode.Read,true);
        XDocument Load(string path)
        {
            var item = archive.GetEntry(path) ?? throw new FormatException("缺少工作表，请改为复制姓名列。");
            if (item.Length > 12000000) throw new FormatException("工作表过大，请只复制姓名列。");
            using var data = item.Open();
            using var xml = XmlReader.Create(data, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = 12000000 });
            return XDocument.Load(xml);
        }
        var sheet = Load("xl/workbook.xml").Descendants().First(x => x.Name.LocalName == "sheet");
        string rel = sheet.Attributes().First(x => x.Name.LocalName=="id").Value;
        var target = Load("xl/_rels/workbook.xml.rels").Descendants().First(x => (string?)x.Attribute("Id")==rel).Attribute("Target")!.Value;
        var doc = Load(target.StartsWith('/') ? target.TrimStart('/') : "xl/"+target);
        string Text(XElement node) => string.Concat(node.Descendants().Where(x => x.Name.LocalName=="t").Select(x => x.Value));
        var strings = archive.GetEntry("xl/sharedStrings.xml") == null ? Array.Empty<string>() :
            Load("xl/sharedStrings.xml").Descendants().Where(x => x.Name.LocalName=="si").Select(Text).ToArray();
        var rows = new List<Dictionary<string,string>>();
        foreach (var row in doc.Descendants().Where(x => x.Name.LocalName=="row"))
        {
            var values = new Dictionary<string,string>();
            foreach (var cell in row.Elements().Where(x => x.Name.LocalName=="c"))
            {
                string key = Regex.Match((string?)cell.Attribute("r") ?? "", "^[A-Z]+").Value;
                var v = cell.Elements().FirstOrDefault(x => x.Name.LocalName=="v")?.Value ?? "";
                v = (string?)cell.Attribute("t") switch { "s" => strings[int.Parse(v)], "inlineStr" => Text(cell), _ => v };
                if (!string.IsNullOrWhiteSpace(v)) values[key] = v.Trim();
            }
            if (values.Count > 0) rows.Add(values);
        }
        for (int i=0; i<Math.Min(10,rows.Count); i++)
            foreach (var (key,value) in rows[i])
                if (Headers.Contains(value,StringComparer.OrdinalIgnoreCase))
                    return string.Join("\n",rows.Skip(i+1).Select(row => row.GetValueOrDefault(key)));
        if (rows.SelectMany(x=>x.Keys).Distinct().Count() != 1)
            throw new FormatException("首张表有多列，请给姓名列添加「姓名」表头，或直接复制这一列。");
        return string.Join("\n",rows.Select(x => x.Values.First()));
    }
}
