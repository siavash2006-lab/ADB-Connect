using System.Globalization;
using System.Text.RegularExpressions;
namespace ADB_Connect;
internal readonly record struct CpuCounters(ulong Total, ulong Idle);
internal static class ResourceUsage
{
    internal const string Command = "printf '__AC_CPU__\\n'; head -n 1 /proc/stat 2>/dev/null || cat /proc/stat; printf '__AC_RAM__\\n'; cat /proc/meminfo; true";
    internal static CpuCounters? Cpu(string text)
    {
        var m = Regex.Match(text, @"(?m)^cpu\s+([^\r\n]+)"); if (!m.Success) return null;
        var words = m.Groups[1].Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length < 4) return null;
        var values = new List<ulong>();
        foreach (string word in words.Take(8)) { if (!ulong.TryParse(word, out ulong v)) return null; values.Add(v); }
        try { ulong total = 0; foreach (ulong v in values) total = checked(total + v); return new(total, checked(values[3] + (values.Count > 4 ? values[4] : 0))); }
        catch (OverflowException) { return null; }
    }
    internal static double? CpuPercent(CpuCounters? before, CpuCounters? after)
    {
        if (before == null || after == null || after.Value.Total <= before.Value.Total || after.Value.Idle < before.Value.Idle) return null;
        ulong total = after.Value.Total - before.Value.Total, idle = after.Value.Idle - before.Value.Idle;
        return idle > total ? null : 100.0 * (total - idle) / total;
    }
    internal static double? RamPercent(string text)
    {
        var fields = new Dictionary<string, double>();
        foreach (Match m in Regex.Matches(text, @"(?m)^(\w+):\s+(\d+)\s+kB\s*$"))
            if (double.TryParse(m.Groups[2].Value, CultureInfo.InvariantCulture, out double v)) fields[m.Groups[1].Value] = v;
        if (!fields.TryGetValue("MemTotal", out double total) || total <= 0) return null;
        if (!fields.TryGetValue("MemAvailable", out double available))
        {
            if (!fields.ContainsKey("MemFree") || !fields.ContainsKey("Cached")) return null;
            available = fields["MemFree"] + fields.GetValueOrDefault("Buffers") + fields["Cached"] + fields.GetValueOrDefault("SReclaimable") - fields.GetValueOrDefault("Shmem");
        }
        return available < 0 || available > total ? null : 100 * (total - available) / total;
    }
}
