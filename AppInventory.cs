using System.Text.RegularExpressions;
namespace ADB_Connect;
internal static class AppInventory
{
    internal static Dictionary<string, string> Versions(string text)
    {
        var versions = new Dictionary<string, string>(StringComparer.Ordinal); var seen = new HashSet<string>(StringComparer.Ordinal); string? current = null; string? code = null;
        foreach (string line in text.Split('\n'))
        {
            var package = Regex.Match(line, @"^\s*Package \[([^\]]+)\]");
            if (package.Success) { string packageName = package.Groups[1].Value; current = seen.Add(packageName) ? packageName : null; code = null; continue; }
            if (current == null || !CommandRules.IsPackageName(current)) continue;
            var name = Regex.Match(line, @"^\s*versionName=(.*)");
            var number = Regex.Match(line, @"^\s*versionCode=(\S+)");
            if (number.Success) { code = number.Groups[1].Value; versions.TryAdd(current, "code " + code); }
            if (name.Success && name.Groups[1].Value.Trim() is { Length: > 0 } value && value != "null")
            { if (!versions.TryGetValue(current, out string? old) || old.StartsWith("code ")) versions[current] = value.Trim(); }
        }
        return versions;
    }
    internal static string? SingleVersion(string text)
    {
        if (Regex.IsMatch(text, @"(?m)^\s*Package \[")) return Versions(text).Values.FirstOrDefault();
        var name = Regex.Match(text, @"(?m)^\s*versionName=(.+)\r?$");
        if (name.Success && name.Groups[1].Value.Trim() != "null") return name.Groups[1].Value.Trim();
        var code = Regex.Match(text, @"(?m)^\s*versionCode=(\S+)");
        return code.Success ? "code " + code.Groups[1].Value : null;
    }
}
