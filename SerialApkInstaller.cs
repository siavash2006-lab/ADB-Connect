using System.Diagnostics;
using System.Security.Cryptography;
namespace ADB_Connect;

internal sealed class SerialApkInstaller
{
    private readonly SerialDevice _device;
    internal SerialApkInstaller(SerialDevice device) => _device = device;
    internal static double MinimumSeconds(long size, SerialSettings settings)
    {
        double bits = 1 + settings.DataBits + (settings.Parity == System.IO.Ports.Parity.None ? 0 : 1) + (settings.StopBits == System.IO.Ports.StopBits.Two ? 2 : settings.StopBits == System.IO.Ports.StopBits.OnePointFive ? 1.5 : 1);
        // Base64 plus a conservative command/framing allowance per 768-byte block.
        return (4 * Math.Ceiling(size / 3.0) + Math.Ceiling(size / 768.0) * 300) * bits / settings.Baud;
    }
    internal async Task<bool> Install(string localPath, SerialSettings settings, Func<long, TimeSpan, Task<bool>> confirm, Action<int> progress, Action<string> status, CancellationToken token)
    {
        await using var file = new FileStream(localPath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, true);
        if (file.Length == 0) throw new InvalidOperationException("The APK is empty.");
        var writable = await _device.Run("test -w /data/local/tmp", token);
        if (!writable.Ok) throw new InvalidOperationException("The serial Shell cannot write /data/local/tmp. No APK was transferred.");
        var decoder = await FindTool(new[] { "base64 -d", "toybox base64 -d", "busybox base64 -d" }, "printf 'T0s=' | ", r => r.Ok && r.Output == "OK", token);
        const string emptyHash = "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855";
        var hasher = await FindTool(new[] { "sha256sum", "toybox sha256sum", "busybox sha256sum" }, "printf '' | ", r => r.Ok && r.Output.StartsWith(emptyHash, StringComparison.OrdinalIgnoreCase), token);
        string sample = Convert.ToBase64String(new byte[768]);
        var watch = Stopwatch.StartNew();
        for (int i = 0; i < 2; i++)
        {
            var probe = await _device.Run($"printf '%s' '{sample}' >/dev/null", token);
            if (!probe.Ok) throw new IOException("The serial Shell did not acknowledge the transfer estimate probe.");
        }
        double calibrated = watch.Elapsed.TotalSeconds / 2 * Math.Ceiling(file.Length / 768.0);
        double seconds = Math.Max(MinimumSeconds(file.Length, settings), calibrated) * 1.25;
        if (!await confirm(file.Length, TimeSpan.FromSeconds(Math.Min(seconds, TimeSpan.MaxValue.TotalSeconds / 2)))) return false;
        token.ThrowIfCancellationRequested();
        string hash = Convert.ToHexString(await SHA256.HashDataAsync(file, token)).ToLowerInvariant(); file.Position = 0;
        string dir = "/data/local/tmp/adbconnect-" + Guid.NewGuid().ToString("N");
        string encoded = dir + "/payload.b64", apk = dir + "/payload.apk";
        bool created = false, installed = false;
        try
        {
            var create = await _device.Run($"mkdir {SerialShell.Quote(dir)}", token);
            if (!create.Ok) throw new IOException("Cannot create APK staging directory: " + create.Output);
            created = true;
            var empty = await _device.Run($": > {SerialShell.Quote(encoded)}", token);
            if (!empty.Ok) throw new IOException("Cannot create APK transfer file: " + empty.Output);
            byte[] block = new byte[768]; long transferred = 0; int last = -1, count;
            while ((count = await file.ReadAtLeastAsync(block, block.Length, false, token)) > 0)
            {
                string data = Convert.ToBase64String(block, 0, count);
                var ack = await _device.Run($"printf '%s' '{data}' >> {SerialShell.Quote(encoded)}", token, 30000);
                if (!ack.Ok) throw new IOException("APK transfer failed: " + ack.Output);
                transferred += count; int percent = (int)(transferred * 100 / file.Length);
                if (percent != last) { last = percent; progress(percent); }
            }
            var decode = await _device.Run($"{decoder} {SerialShell.Quote(encoded)} > {SerialShell.Quote(apk)}", token, 120000);
            if (!decode.Ok) throw new IOException("The transferred APK could not be decoded: " + decode.Output);
            var readable = await _device.Run($"chmod 755 {SerialShell.Quote(dir)} && chmod 644 {SerialShell.Quote(apk)}", token);
            if (!readable.Ok) throw new IOException("Cannot make the owned temporary APK readable by the package installer: " + readable.Output);
            status("Transfer complete. Verifying APK SHA-256…");
            var remoteHash = await _device.Run($"{hasher} {SerialShell.Quote(apk)}", token, 120000);
            string actual = remoteHash.Output.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
            if (!remoteHash.Ok || !actual.Equals(hash, StringComparison.OrdinalIgnoreCase)) throw new IOException("APK checksum mismatch. Installation was not attempted.");
            status("APK verified. Waiting for the Android package installer…");
            var result = await _device.TryMethods(new[] { $"pm install -r --user 0 {SerialShell.Quote(apk)}", $"cmd package install -r --user 0 {SerialShell.Quote(apk)}", $"/system/bin/pm install -r --user 0 {SerialShell.Quote(apk)}" }, token,
                r => CommandRules.Succeeded("install", r.Code, r.Output, ""), timeout: 120000);
            installed = true; status("APK installed successfully (transferred SHA-256 verified).");
        }
        finally
        {
            if (created)
            {
                try
                {
                    // Only the two files and directory created by this operation are removed.
                    var cleanup = await _device.Run($"rm -f {SerialShell.Quote(encoded)} {SerialShell.Quote(apk)} && rmdir {SerialShell.Quote(dir)}", CancellationToken.None, 5000);
                    if (!cleanup.Ok) throw new IOException(cleanup.Output);
                    status(installed ? "Installed APK staging files removed from the device." : "Partial APK transfer removed from the device.");
                }
                catch (Exception ex) { status($"Temporary-file cleanup could not be confirmed: {dir}\n{ex.Message}"); }
            }
        }
        return installed;
    }
    private async Task<string> FindTool(string[] tools, string prefix, Func<ShellResult, bool> accept, CancellationToken token)
    {
        foreach (string tool in tools) { var r = await _device.Run(prefix + tool, token); if (accept(r)) return tool; }
        throw new InvalidOperationException("The required serial transfer helper is unavailable: " + string.Join(" / ", tools));
    }
}
