using System.Globalization;
using System.Text.RegularExpressions;
namespace ADB_Connect;
internal sealed record CpuReading(double Celsius, string Source);
internal sealed class CpuTemperatureReader
{
    private readonly Func<string,string,CancellationToken,Task<(int exitCode,string stdout,string stderr)>> _run;
    internal CpuTemperatureReader(Func<string,string,CancellationToken,Task<(int exitCode,string stdout,string stderr)>>? run=null)
    {
        _run=run??((serial,command,token)=>AdbRunner.RunArgumentsAsync(new[]{"-s",serial,"shell",command},2500,token));
    }
    private readonly Dictionary<string,string> _methods = new();
    private readonly Dictionary<string,DateTime> _retry = new();
    internal void Reset(string? identity) { if (identity != null) { _methods.Remove(identity); _retry.Remove(identity); } }
    internal static readonly string[] Methods = { "sysfs","hwmon","thermalservice","realtek" };
    private static readonly Dictionary<string,string> Commands = new()
    {
        ["sysfs"] = "for z in /sys/class/thermal/thermal_zone*; do [ -r \"$z/temp\" ] && printf '%s|%s|%s\\n' \"$z/temp\" \"$(cat \"$z/type\" 2>/dev/null)\" \"$(cat \"$z/temp\" 2>/dev/null)\"; done; true",
        ["hwmon"] = "for h in /sys/class/hwmon/hwmon*; do for t in \"$h\"/temp*_input; do [ -r \"$t\" ] && printf '%s|%s %s|%s\\n' \"$t\" \"$(cat \"$h/name\" 2>/dev/null)\" \"$(cat \"$(echo \"$t\" | sed 's/_input$/_label/')\" 2>/dev/null)\" \"$(cat \"$t\" 2>/dev/null)\"; done; done; true",
        ["thermalservice"] = "dumpsys thermalservice",
        ["realtek"] = "/vendor/bin/rtk_system_info"
    };
    public async Task<CpuReading?> ReadAsync(string serial,CancellationToken token)
    {
        if(_retry.TryGetValue(serial,out var retry) && retry>DateTime.UtcNow) return null;
        var methods = _methods.TryGetValue(serial,out var preferred) ? new[]{preferred}.Concat(Methods.Where(m=>m!=preferred)) : Methods;
        foreach(var method in methods)
        {
            token.ThrowIfCancellationRequested();
            var r=await _run(serial,Commands[method],token);
            token.ThrowIfCancellationRequested();
            var reading=r.exitCode==0 ? Parse(method,r.stdout) : null;
            if(reading!=null) { _methods[serial]=method; _retry.Remove(serial); return reading; }
            if (method == preferred) { _methods.Remove(serial); return null; }
        }
        _methods.Remove(serial); _retry[serial]=DateTime.UtcNow.AddSeconds(60); return null;
    }
    internal static CpuReading? Parse(string method,string text)
    {
        var values=new List<double>();
        if(method=="realtek")
        {
            var m=Regex.Match(text,@"(?m)^Thermal[ \t]*\r?\n=+[ \t]*\r?\n[ \t]*(-?\d+)[ \t]*\r?$");
            if(m.Success && double.TryParse(m.Groups[1].Value,CultureInfo.InvariantCulture,out var raw)) values.Add(raw/1000);
        }
        else if(method is "sysfs" or "hwmon")
        {
            foreach(var line in text.Split('\n'))
            {
                var parts=line.Trim().Split('|');
                if(parts.Length==3 && IsCpuName(parts[1]) && double.TryParse(parts[2],CultureInfo.InvariantCulture,out var raw)) values.Add(raw/1000);
            }
        }
        else if(method=="thermalservice")
        {
            int start=text.IndexOf("Current temperatures from HAL:",StringComparison.OrdinalIgnoreCase);
            if(start<0) return null;
            string section=text[(start+"Current temperatures from HAL:".Length)..];
            int next=section.IndexOf("\nCurrent ",StringComparison.OrdinalIgnoreCase);
            if(next>=0) section=section[..next];
            foreach(Match record in Regex.Matches(section,@"Temperature\{([^}]+)\}"))
            {
                if(!Regex.IsMatch(record.Value,@"mType=0(?:,|\s|})")) continue;
                var m=Regex.Match(record.Value,@"mValue=(-?\d+(?:\.\d+)?)");
                if(m.Success && double.TryParse(m.Groups[1].Value,CultureInfo.InvariantCulture,out var value)) values.Add(value);
            }
        }
        var valid=values.Where(v=>double.IsFinite(v)&&v>=1&&v<=150).ToArray();
        return valid.Length==0 ? null : new(valid.Max(),method=="realtek" ? "Realtek Thermal (assumed millidegrees, as supplied script)" : method+" CPU sensor (hottest)");
    }
    internal static bool IsCpuName(string name) =>
        !Regex.IsMatch(name,"battery|gpu|skin|charger|ddr",RegexOptions.IgnoreCase) &&
        Regex.IsMatch(name,@"cpu|soc[_ -]?thermal|soc[_ -]?temp|coretemp|k10temp",RegexOptions.IgnoreCase);
}
