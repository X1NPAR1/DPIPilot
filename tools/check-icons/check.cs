#:package WPF-UI@4.3.0
#:property TargetFramework=net10.0-windows
#:property UseWPF=true
#:property PublishAot=false
#:property TreatWarningsAsErrors=false
// XAML'de kullanılan tüm ikon adlarını WPF-UI SymbolRegular enum'una karşı doğrular (XAML bunları ancak çalışırken yakalar).
using System.IO;
using System.Text.RegularExpressions;
var names = Enum.GetNames<Wpf.Ui.Controls.SymbolRegular>().ToHashSet();
var root = args.Length > 0 ? args[0] : "../../src/DPIPilot.App";
var used = Directory.GetFiles(root, "*.xaml", SearchOption.AllDirectories)
    .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"SymbolIcon (\w+)\}|Symbol=""(\w+)""").Select(m => (f, n: m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value)))
    .Distinct().ToList();
var bad = used.Where(u => !names.Contains(u.n)).ToList();
foreach (var b in bad)
{
    var stem = Regex.Replace(b.n, @"\d+$", "");
    var sugg = names.Where(n => n.EndsWith("24") && n.Contains(stem[..Math.Min(5, stem.Length)], StringComparison.OrdinalIgnoreCase)).Take(6);
    Console.WriteLine($"EKSIK {b.n} ({Path.GetFileName(b.f)}) -> {string.Join(", ", sugg)}");
}
Console.WriteLine($"{used.Select(u => u.n).Distinct().Count()} ikon kontrol edildi, {bad.Count} hatalı.");
return bad.Count == 0 ? 0 : 1;
