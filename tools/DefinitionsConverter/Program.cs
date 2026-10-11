using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

// Converte as definições das extensões de referência (formato .asp com doc
// comments ''' <summary>/<param>) + keywords.json/operators.json em um JSON
// único embutido no Core. Regenerar: dotnet run -- <dir de src> <saida.json>
// Fontes: zbecknell/asp-classic-support (MIT) + asp-intrinsics.asp (autorado).

var srcDir = args.Length > 0 ? args[0] : ".";
var outPath = args.Length > 1 ? args[1] : "definitions.json";

var summaryRe = new Regex(@"'''\s*<summary>(.*?)</summary>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
var paramRe = new Regex(@"'''\s*<param name=""([^""]+)"">(.*?)</param>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
var entryRe = new Regex(@"^\s*(?:(?:Public|Private)\s+)?(?:Default\s+)?(?<kind>Function|Sub|Property\s+Get|Property\s+Let|Property\s+Set)\s+(?<name>\w+)\s*(?:\((?<args>[^)]*)\))?", RegexOptions.IgnoreCase);
var classRe = new Regex(@"^\s*Class\s+(?<name>\w+)", RegexOptions.IgnoreCase);

var entries = new List<Dictionary<string, object>>();
var keywords = new Dictionary<string, string>();
var operators = new Dictionary<string, string>();
var memberCategories = new Dictionary<string, string>();

foreach (var file in Directory.GetFiles(srcDir, "*.asp").OrderBy(f => f))
{
    Console.WriteLine($"parsing {Path.GetFileName(file)}");
    var lines = File.ReadAllLines(file);
    string className = null;
    for (int i = 0; i < lines.Length; i++)
    {
        var line = lines[i];
        var cm = classRe.Match(line);
        if (cm.Success) { className = cm.Groups["name"].Value; continue; }
        if (Regex.IsMatch(line, @"^\s*End\s+Class", RegexOptions.IgnoreCase)) { className = null; continue; }

        var em = entryRe.Match(line);
        if (!em.Success) continue;
        var kind = em.Groups["kind"].Value.ToLowerInvariant();
        var name = em.Groups["name"].Value;
        var rawArgs = em.Groups["args"].Success ? em.Groups["args"].Value : "";

        // doc comments acima (linhas ''' contíguas)
        var docs = new List<string>();
        for (int j = i - 1; j >= 0 && lines[j].TrimStart().StartsWith("'''"); j--)
            docs.Insert(0, lines[j]);
        var docsText = string.Join("\n", docs);

        var sm = summaryRe.Match(docsText);
        var summary = sm.Success ? sm.Groups[1].Value.Trim() : null;
        var parameters = new List<Dictionary<string, string>>();
        foreach (Match pm in paramRe.Matches(docsText))
            parameters.Add(new Dictionary<string, string> { ["name"] = pm.Groups[1].Value, ["doc"] = pm.Groups[2].Value.Trim() });

        var paramNames = rawArgs.Split(',').Select(a =>
        {
            var parts = a.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            var last = parts.Length > 0 ? parts[^1] : "";
            return last.Trim('(', ')');
        }).Where(n => n.Length > 0).ToList();

        entries.Add(new Dictionary<string, object>
        {
            ["name"] = name,
            ["kind"] = kind,
            ["signature"] = line.Trim(),
            ["summary"] = summary,
            ["parameters"] = parameters,
            ["className"] = className,
        });
    }
}

foreach (var jsonFile in new[] { "keywords.json", "operators.json" })
{
    var path = Path.Combine(srcDir, jsonFile);
    if (!File.Exists(path)) continue;
    Console.WriteLine($"parsing {jsonFile}");
    var raw = File.ReadAllText(path);
    using var doc = JsonDocument.Parse(raw);
    var target = jsonFile == "keywords.json" ? keywords : operators;
    foreach (var prop in doc.RootElement.EnumerateObject())
    {
        var d = prop.Value.TryGetProperty("documentation", out var docProp) ? docProp.GetString() : null;
        if (!string.IsNullOrEmpty(d)) target[prop.Name] = d;
    }
}

// Categoria de cor de membro ("collection"/"action"): fato AUTORADO, não
// derivável da assinatura — Contents(key) e Cookies(key) são coleções por
// convenção do ASP, e Lock() não se distingue de Abandon() pela assinatura.
// Como o vocabulário de cor lê daqui, marcar um membro aqui já o colore; sem
// esta peça cada lista virava um literal mantido à mão no classifier.
var categoriesPath = Path.Combine(srcDir, "member-categories.json");
if (File.Exists(categoriesPath))
{
    Console.WriteLine("parsing member-categories.json");
    using var doc = JsonDocument.Parse(File.ReadAllText(categoriesPath));
    foreach (var prop in doc.RootElement.EnumerateObject())
        memberCategories[prop.Name] = prop.Value.GetString();
}

var output = new Dictionary<string, object>
{
    ["entries"] = entries,
    ["keywords"] = keywords,
    ["operators"] = operators,
    ["memberCategories"] = memberCategories,
};
var json = JsonSerializer.Serialize(output, new JsonSerializerOptions { WriteIndented = true });
File.WriteAllText(outPath, json);
Console.WriteLine($"{entries.Count} entries, {keywords.Count} keywords, {operators.Count} operators, {memberCategories.Count} member categories -> {outPath}");
