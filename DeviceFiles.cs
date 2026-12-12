using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
namespace ADB_Connect;

internal delegate Task<ShellResult> DeviceCommand(string command, int timeout, CancellationToken token);
internal sealed class DeviceFiles
{
    private readonly DeviceCommand _run;
    private readonly Func<string, string, CancellationToken, Task>? _pull, _push;
    internal DeviceFiles(DeviceCommand run, Func<string, string, CancellationToken, Task>? pull = null, Func<string, string, CancellationToken, Task>? push = null) { _run = run; _pull = pull; _push = push; }
    internal static string PathName(string path)
    {
        if (!path.StartsWith('/') || path.Length > 1800 || path.Any(char.IsControl)) throw new ArgumentException("Enter an absolute Android path without control characters.");
        return path.Length > 1 ? path.TrimEnd('/') : path;
    }
    private async Task<string> Required(string command, CancellationToken token, int timeout = 30000)
    {
        var r = await _run(command, timeout, token);
        if (r.Code != 0) throw new IOException(r.Output.Length > 0 ? r.Output : "Device command failed (exit " + r.Code + ").");
        return r.Output.Trim();
    }
    private async Task<string> Tool(string[] names, string probe, Func<string, bool> valid, CancellationToken token)
    {
        foreach (string name in names) { var r = await _run(probe + name, 15000, token); if (r.Code == 0 && valid(r.Output.Trim())) return name; }
        throw new IOException("Required file-transfer helper unavailable: " + string.Join(" / ", names));
    }
    private Task<string> Hasher(CancellationToken token) => Tool(new[] { "sha256sum", "toybox sha256sum", "busybox sha256sum" }, "printf '' | ", s => s.StartsWith("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", StringComparison.OrdinalIgnoreCase), token);
    private async Task<string> Hash(string helper, string path, CancellationToken token)
    {
        string output = await Required(helper + " " + SerialShell.Quote(PathName(path)), token, 120000);
        var m = Regex.Match(output, @"^([a-fA-F0-9]{64})\s");
        if (!m.Success) throw new IOException("Device did not return a valid SHA-256 checksum.");
        return m.Groups[1].Value.ToLowerInvariant();
    }
    internal async Task<string[]> ApkPaths(string package, CancellationToken token)
    {
        if (!CommandRules.IsPackageName(package)) throw new ArgumentException("Invalid package name.");
        foreach (string prefix in new[] { "pm path --user 0 ", "cmd package path --user 0 ", "pm path " })
        {
            var r = await _run(prefix + SerialShell.Quote(package), 15000, token);
            var paths = r.Output.Split('\n').Select(x => x.Trim()).Where(x => x.StartsWith("package:/", StringComparison.Ordinal)).Select(x => PathName(x[8..])).Where(x => x.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)).Distinct().ToArray();
            if (r.Code == 0 && paths.Length > 0) return paths;
        }
        throw new IOException("The installed APK path is unavailable. The package may be missing or access may be denied.");
    }
    internal async Task<string[]> Directories(string path, CancellationToken token)
    {
        path = PathName(path);
        string output = await Required($"test -d {SerialShell.Quote(path)} && test -r {SerialShell.Quote(path)} && {{ for d in {SerialShell.Quote(path.TrimEnd('/'))}/*/; do [ -d \"$d\" ] && printf '%s\\n' \"${{d%/}}\"; done; true; }}", token);
        return output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(x => x.TrimEnd('\r')).Where(x => x.StartsWith('/') && !x.Any(char.IsControl)).Distinct().OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
    }
    internal async Task Download(string remote, string local, Action<int> progress, CancellationToken token)
    {
        remote = PathName(remote);
        string hasher = await Hasher(token), expected = await Hash(hasher, remote, token);
        string sizeText = await Required($"wc -c < {SerialShell.Quote(remote)}", token);
        if (!long.TryParse(sizeText.Trim(), out long size) || size < 0) throw new IOException("Cannot determine remote file size.");
        string temporary = local + "." + Guid.NewGuid().ToString("N") + ".part";
        try
        {
            if (_pull != null) { await _pull(remote, temporary, token); progress(100); }
            else
            {
                string encoder = await Tool(new[] { "base64", "toybox base64", "busybox base64" }, "printf OK | ", s => s.Replace("\r", "").Replace("\n", "") == "T0s=", token);
                await using var target = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true);
                long received = 0, index = 0; int last = -1;
                while (received < size)
                {
                    // pipefail is not portable: exact length + final SHA-256 also detect dd failures.
                    string encoded = await Required($"dd if={SerialShell.Quote(remote)} bs=768 skip={index} count=1 2>/dev/null | {encoder}", token);
                    byte[] data;
                    try { data = Convert.FromBase64String(encoded); } catch (FormatException) { throw new IOException("Invalid base64 received; the destination file was not replaced."); }
                    if (data.Length != Math.Min(768L, size - received)) throw new IOException("Remote file changed or its data could not be read completely.");
                    await target.WriteAsync(data, token); received += data.Length; index++;
                    int percent = size == 0 ? 100 : (int)(received * 100 / size); if (percent != last) { last = percent; progress(percent); }
                }
            }
            await using (var file = File.OpenRead(temporary))
            {
                string actual = Convert.ToHexString(await SHA256.HashDataAsync(file, token)).ToLowerInvariant();
                if (file.Length != size || actual != expected) throw new IOException("Downloaded file failed size/SHA-256 verification; the destination file was not replaced.");
            }
            if (await Hash(hasher, remote, token) != expected) throw new IOException("The APK changed on the device during download. Retry after the app update completes.");
            token.ThrowIfCancellationRequested(); File.Move(temporary, local, true); progress(100);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
    internal async Task<TimeSpan> Estimate(long size, SerialSettings settings, CancellationToken token)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        string sample = Convert.ToBase64String(new byte[768]);
        await Required($"printf '%s' '{sample}' >/dev/null", token);
        return TimeSpan.FromSeconds(Math.Min(TimeSpan.MaxValue.TotalSeconds / 2, Math.Max(SerialApkInstaller.MinimumSeconds(size, settings), watch.Elapsed.TotalSeconds * Math.Ceiling(size / 768.0)) * 1.25));
    }
    internal async Task Upload(string local, string remote, Func<long, bool, Task<bool>> confirm, Action<int> progress, Action<string> status, CancellationToken token)
    {
        remote = PathName(remote); int slash = remote.LastIndexOf('/'); string folder = slash == 0 ? "/" : remote[..slash];
        await using var source = new FileStream(local, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, true);
        await Required($"test -d {SerialShell.Quote(folder)} && test -w {SerialShell.Quote(folder)} && ! test -d {SerialShell.Quote(remote)}", token);
        var exists = await _run($"test -e {SerialShell.Quote(remote)} || test -L {SerialShell.Quote(remote)}", 15000, token);
        string hasher = await Hasher(token);
        string? decoder = _push != null ? null : await Tool(new[] { "base64 -d", "toybox base64 -d", "busybox base64 -d" }, "printf 'T0s=' | ", s => s == "OK", token);
        if (!await confirm(source.Length, exists.Code == 0)) return;
        string expected = Convert.ToHexString(await SHA256.HashDataAsync(source, token)).ToLowerInvariant(); source.Position = 0;
        string temp = folder.TrimEnd('/') + "/.adbconnect-" + Guid.NewGuid().ToString("N") + ".part", encoded = temp + ".b64";
        try
        {
            if (_push != null) await _push(local, temp, token);
            else
            {
                await Required($"(set -C; : > {SerialShell.Quote(encoded)})", token);
                byte[] block = new byte[768]; long sent = 0; int count, last = -1;
                while ((count = await source.ReadAtLeastAsync(block, block.Length, false, token)) > 0)
                {
                    await Required($"printf '%s' '{Convert.ToBase64String(block, 0, count)}' >> {SerialShell.Quote(encoded)}", token);
                    sent += count; int percent = (int)(sent * 100 / source.Length); if (percent != last) { last = percent; progress(percent); }
                }
                await Required($"(set -C; {decoder} {SerialShell.Quote(encoded)} > {SerialShell.Quote(temp)})", token, 120000);
            }
            if (await Hash(hasher, temp, token) != expected) throw new IOException("Uploaded file failed SHA-256 verification. The destination was not replaced.");
            // Recheck target type immediately before replacing only the confirmed file path.
            await Required($"! test -d {SerialShell.Quote(remote)} && mv {(exists.Code == 0 ? "-f" : "-n")} {SerialShell.Quote(temp)} {SerialShell.Quote(remote)}", token);
            if (await Hash(hasher, remote, token) != expected) throw new IOException("Destination verification failed.");
            progress(100); status("File sent and SHA-256 verified: " + remote);
        }
        finally
        {
            try { foreach (string owned in new[] { temp, encoded }) await Required($"rm -f {SerialShell.Quote(owned)}", CancellationToken.None, 5000); }
            catch (Exception ex) { status("Temporary-file cleanup unconfirmed: " + temp + " / " + encoded + "\n" + ex.Message); }
        }
    }
}
