using System.Text.RegularExpressions;
namespace ADB_Connect;

internal sealed class SerialDevice
{
    private readonly SerialShell _shell;
    internal SerialDevice(SerialShell shell) => _shell = shell;
    internal Task<ShellResult> Run(string command, CancellationToken token, int timeout = 15000) => _shell.RunAsync(command, timeout, token);
    internal async Task<ShellResult> TryMethods(IEnumerable<string> commands, CancellationToken token, Func<ShellResult, bool>? accept = null, int timeout = 15000)
    {
        var errors = new List<string>();
        foreach (string command in commands.Distinct())
        {
            var r = await Run(command, token, timeout);
            if ((accept ?? (x => x.Ok))(r)) return r;
            errors.Add($"{command}: {(r.Output.Length == 0 ? "exit " + r.Code : r.Output)}");
        }
        throw new InvalidOperationException("The available methods failed on this device. Android Shell access or permissions may be unavailable.\n" + string.Join("\n", errors));
    }
    internal async Task<ShellResult> Property(string command, CancellationToken token)
    {
        var methods = new List<string> { command, "/system/bin/" + command, "toybox " + command };
        if (command == "uname -a") methods.Add("cat /proc/version");
        if (command.StartsWith("getprop "))
        {
            string key = command[8..];
            string[] aliases = key switch
            {
                "vendor.display-size" => new[] { "wm size" },
                "ro.system_ext.build.id" => new[] { "getprop ro.build.id" },
                "ro.system.build.version.sdk" => new[] { "getprop ro.build.version.sdk" },
                "ro.serialno" => new[] { "getprop ro.boot.serialno" },
                "ro.product.vendor.model" => new[] { "getprop ro.product.model" },
                "ro.product.vendor.name" => new[] { "getprop ro.product.name" },
                "ro.product.vendor.brand" => new[] { "getprop ro.product.brand" },
                "ro.product.system_ext.manufacturer" => new[] { "getprop ro.product.manufacturer" },
                "ro.product.system.device" => new[] { "getprop ro.product.device" },
                _ => Array.Empty<string>()
            };
            methods.AddRange(aliases);
        }
        return await TryMethods(methods, token, r => r.Ok && !string.IsNullOrWhiteSpace(r.Output));
    }
    internal Task<ShellResult> Packages(string[] args, CancellationToken token)
    {
        string tail = string.Join(" ", args.Skip(2).Select(SerialShell.Quote));
        return TryMethods(new[] { "pm " + tail, "cmd package " + tail, "/system/bin/pm " + tail }, token,
            r => r.Ok && (string.IsNullOrWhiteSpace(r.Output) || CommandRules.InstalledPackages(r.Output).Count > 0));
    }
    internal async Task<ShellResult> PackageOperation(string op, string package, CancellationToken token)
    {
        if (!CommandRules.IsPackageName(package)) throw new ArgumentException("Invalid package name.");
        string q = SerialShell.Quote(package);
        if (op == "uninstall") return await TryMethods(new[] { $"pm uninstall --user 0 {q}", $"cmd package uninstall --user 0 {q}", $"/system/bin/pm uninstall --user 0 {q}" }, token,
            r => CommandRules.Succeeded("uninstall", r.Code, r.Output, ""));
        if (op == "stop")
        {
            var stopped = await TryMethods(new[] { $"am force-stop --user 0 {q}", $"cmd activity force-stop --user 0 {q}", $"/system/bin/am force-stop --user 0 {q}" }, token);
            return stopped;
        }
        if (op != "start") throw new ArgumentException("Unknown application action.");
        var errors = new List<string>();
        foreach (string category in new[] { "LEANBACK_LAUNCHER", "LAUNCHER" })
        {
            foreach (string resolver in new[] { "cmd package", "pm" })
            {
                var resolved = await Run($"{resolver} resolve-activity --brief --user 0 -a android.intent.action.MAIN -c android.intent.category.{category} {q}", token);
                string? component = resolved.Output.Split('\n').Select(x => x.Trim()).LastOrDefault(x => Regex.IsMatch(x, @"^[A-Za-z0-9_.]+/[A-Za-z0-9_.$]+$"));
                if (!resolved.Ok || component == null) continue;
                var started = await Run($"am start -W --user 0 -n {SerialShell.Quote(component)}", token);
                if (started.Ok && (started.Output.Contains("Status: ok") || started.Output.Contains("Warning: Activity not started") || started.Output.Contains("Starting: Intent"))) return new(0, "Events injected: 1\n" + started.Output);
                errors.Add(started.Output);
            }
            var monkey = await Run($"monkey -p {q} -c android.intent.category.{category} 1", token);
            if (CommandRules.Succeeded("start", monkey.Code, monkey.Output, "")) return monkey;
            errors.Add(monkey.Output);
        }
        throw new InvalidOperationException("No launchable TV or standard activity could be started.\n" + string.Join("\n", errors));
    }
    internal async Task<ShellResult> Reboot(string target, CancellationToken token)
    {
        if (target is not ("" or "recovery" or "bootloader" or "fastboot")) throw new ArgumentException("Unknown boot target.");
        try { return await TryMethods(new[] { "reboot " + target, "/system/bin/reboot " + target, "svc power reboot " + target }, token); }
        catch (TimeoutException) { throw new TimeoutException("The reboot request was sent, but completion and the target boot mode were not confirmed. No additional reboot method was sent. Check the serial boot output and reconnect after reaching the Shell prompt."); }
    }
}
