using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using ADB_Connect;
internal static class MetadataFilesChecks
{
    private static void Check(bool ok, string name) { if (!ok) throw new Exception(name); Console.WriteLine("PASS: " + name); }
    internal static void Run()
    {
        var before = ResourceUsage.Cpu("cpu 100 0 0 100 10 0 0 0 30 0");
        var after = ResourceUsage.Cpu("cpu 120 0 0 120 10 0 0 0 35 0");
        Check(ResourceUsage.CpuPercent(before, after) == 50, "CPU percentage uses deltas and excludes double-counted guest counters");
        Check(ResourceUsage.CpuPercent(null, after) == null && ResourceUsage.CpuPercent(after, before) == null, "first CPU sample and counter reset never invent a zero reading");
        Check(ResourceUsage.RamPercent("MemTotal: 1000 kB\nMemAvailable: 250 kB\n") == 75, "RAM usage uses available memory");
        Check(ResourceUsage.RamPercent("MemTotal: 1000 kB\nMemFree: 100 kB\nBuffers: 50 kB\nCached: 100 kB\nSReclaimable: 20 kB\nShmem: 20 kB\n") == 75, "RAM fallback accounts for reclaimable caches");
        Check(ResourceUsage.RamPercent("MemTotal: 0 kB") == null && ResourceUsage.RamPercent("MemTotal: 100 kB\nMemAvailable: 200 kB") == null, "invalid or denied resource readings stay unavailable");
        var versions = AppInventory.Versions("  Package [com.example.app] (123):\n versionCode=123 minSdk=21\n versionName=2.3.4\n Package [com.example.other] (456):\n versionCode=70 targetSdk=30\n");
        Check(versions["com.example.app"] == "2.3.4" && versions["com.example.other"] == "code 70", "application inventory prefers versionName and falls back to versionCode");
        Check(AppInventory.SingleVersion(" Package [com.example.app] (1):\n versionCode=200\nHidden system packages:\n Package [com.example.app] (2):\n versionCode=100\n versionName=old\n") == "code 200", "hidden factory packages cannot replace the installed app version");
        Task.Run(FilesAsync).GetAwaiter().GetResult();
        using var runner = new ScrcpyRunner(); using var host = new ScrcpyHostForm(runner, "FAKE", null, false, null, false);
        var toolbar = (ToolStrip)typeof(ScrcpyHostForm).GetField("_toolbar", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(host)!;
        Check(!toolbar.ShowItemToolTips, "scrcpy recording setup does not re-enable toolbar hints");
        Check(toolbar.Items.OfType<ToolStripButton>().All(button => !button.AutoToolTip), "all scrcpy capture/control buttons have automatic hints disabled");
        var primary = ScrcpyRunner.CreateStartInfo("C:/scrcpy/scrcpy.exe", "FAKE", 1056, false, true);
        var compatibility = ScrcpyRunner.CreateStartInfo("C:/scrcpy/compat/scrcpy.exe", "FAKE", null, false, false);
        Check(primary.ArgumentList.Contains("--hwdec=disabled") && !compatibility.ArgumentList.Any(a => a.StartsWith("--hwdec")), "primary capture uses exact software frame metadata without passing unsupported flags to legacy scrcpy");
        CheckCaptureReadiness(runner, host);
        var displayParser = (Regex)typeof(ScrcpyRunner).GetMethod("PrimaryDisplaySizeRegex", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!.Invoke(null, null)!;
        Check(displayParser.Match("--display-id=0 (1920x1080)").Groups[1].Value == "1920" && displayParser.Match("--display-id=0 (1920x1080 240dpi, internal, \"TV\")").Groups[2].Value == "1080", "display-size detection accepts legacy and scrcpy 5.1 detail formats");
    }
    private static void CheckCaptureReadiness(ScrcpyRunner runner, ScrcpyHostForm host)
    {
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        T Field<T>(string name) => (T)typeof(ScrcpyHostForm).GetField(name, flags)!.GetValue(host)!;
        var screenshot = Field<ToolStripButton>("_btnScreenshot"); var record = Field<ToolStripButton>("_btnRecord");
        Check(!screenshot.Enabled && !record.Enabled, "screenshot and recording wait for a live window and valid dimensions");
        _ = host.Handle;
        typeof(ScrcpyHostForm).GetField("_scrcpyWindow", flags)!.SetValue(host, Field<Panel>("_videoPanel").Handle);
        var processField = typeof(ScrcpyRunner).GetField("_process", flags)!;
        using var process = new System.Diagnostics.Process(); // Never start or target a real device/process.
        processField.SetValue(runner, process);
        try
        {
            var runtime = Enum.Parse(typeof(ScrcpyRunner).GetNestedType("RuntimeKind", System.Reflection.BindingFlags.NonPublic)!, "Primary");
            var output = typeof(ScrcpyRunner).GetMethod("HandleOutput", flags)!;
            output.Invoke(runner, new object[] { process, runtime, "INFO: Texture: 1920x1080" }); Application.DoEvents();
            Check(runner.CurrentVideoSize == new Size(1920, 1080) && Field<Size?>("_videoSize") == new Size(1920, 1080) && screenshot.Enabled && record.Enabled, "scrcpy frame metadata reaches the host and enables both screenshot and recording");
            output.Invoke(runner, new object[] { process, runtime, "INFO: Texture: 640x360" }); Application.DoEvents();
            Check(Field<Size?>("_videoSize") == new Size(640, 360), "capture dimensions follow stream resolution changes");
            typeof(ScrcpyHostForm).GetField("_videoSize", flags)!.SetValue(host, null);
            typeof(ScrcpyHostForm).GetMethod("UpdateCaptureControls", flags)!.Invoke(host, null);
            Check(!screenshot.Enabled && !record.Enabled, "missing dimensions never expose a capture button that will immediately fail");
        }
        finally { processField.SetValue(runner, null); }
    }
    private sealed class Device
    {
        internal readonly Dictionary<string, byte[]> Files = new();
        internal bool Corrupt;
        internal Action<string>? Observe;
        private static string[] Quoted(string s) => Regex.Matches(s, "'([^']*)'").Select(m => m.Groups[1].Value).ToArray();
        internal Task<ShellResult> Run(string command, int timeout, CancellationToken token)
        {
            token.ThrowIfCancellationRequested(); Observe?.Invoke(command);
            var q = Quoted(command); ShellResult result;
            if (command.StartsWith("printf '' |")) result = new(0, Convert.ToHexString(SHA256.HashData(Array.Empty<byte>())).ToLowerInvariant() + "  -");
            else if (command.StartsWith("printf OK |")) result = new(0, "T0s=\n");
            else if (command.StartsWith("printf 'T0s=' |")) result = new(0, "OK");
            else if (command.StartsWith("sha256sum ")) result = Files.TryGetValue(q[0], out var bytes) ? new(0, (Corrupt && q[0].Contains(".part") ? new string('0', 64) : Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()) + "  " + q[0]) : new(1, "Permission denied");
            else if (command.StartsWith("wc -c <")) result = new(0, Files[q[0]].Length.ToString());
            else if (command.StartsWith("dd if="))
            {
                long skip = long.Parse(Regex.Match(command, @"skip=(\d+)").Groups[1].Value); byte[] bytes = Files[q[0]];
                result = new(0, Convert.ToBase64String(bytes.AsSpan((int)Math.Min(skip * 768, bytes.Length), Math.Min(768, bytes.Length - (int)Math.Min(skip * 768, bytes.Length)))));
            }
            else if (command.StartsWith("pm path ")) result = new(0, "package:/data/app/base.apk\npackage:/data/app/split_config.apk");
            else if (command.StartsWith("test -e ")) result = new(Files.ContainsKey(q[0]) ? 0 : 1, "");
            else if (command.StartsWith("(set -C; : >")) { Files[q[0]] = Array.Empty<byte>(); result = new(0, ""); }
            else if (command.StartsWith("printf '%s' ") && command.Contains(" >> ")) { Files[q[2]] = Files[q[2]].Concat(Encoding.ASCII.GetBytes(q[1])).ToArray(); result = new(0, ""); }
            else if (command.StartsWith("(set -C; base64 -d ")) { Files[q[1]] = Convert.FromBase64String(Encoding.ASCII.GetString(Files[q[0]])); result = new(0, ""); }
            else if (command.Contains(" && mv "))
            {
                string from = q[1], to = q[2];
                if (!command.Contains("mv -n") || !Files.ContainsKey(to)) { Files[to] = Files[from]; Files.Remove(from); }
                result = new(0, "");
            }
            else if (command.StartsWith("rm -f ")) { foreach (string path in q) Files.Remove(path); result = new(0, ""); }
            else if (command.StartsWith("test -d ")) result = new(0, "");
            else result = new(1, "Unsupported fake command: " + command);
            return Task.FromResult(result);
        }
    }
    private static async Task FilesAsync()
    {
        string folder = Path.Combine(Path.GetTempPath(), "adb-file-qa-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
        try
        {
            var device = new Device(); var serial = new DeviceFiles(device.Run);
            Check((await serial.ApkPaths("com.example.app", default)).Length == 2, "APK export discovers the base and split APKs");
            foreach (int size in new[] { 0, 1, 767, 768, 769, 2001 })
            {
                byte[] data = Enumerable.Range(0, size).Select(i => (byte)(i % 251)).ToArray(); device.Files["/data/app/base.apk"] = data;
                string local = Path.Combine(folder, size + ".apk"); await serial.Download("/data/app/base.apk", local, _ => { }, default);
                Check(File.ReadAllBytes(local).SequenceEqual(data), "serial verified APK download handles " + size + " bytes");
            }
            string send = Path.Combine(folder, "upload.txt"); byte[] payload = Encoding.UTF8.GetBytes("example text متن فارسی\n"); await File.WriteAllBytesAsync(send, payload);
            byte[] old = Encoding.ASCII.GetBytes("existing file"); device.Files["/sdcard/Download/upload.txt"] = old;
            await serial.Upload(send, "/sdcard/Download/upload.txt", (_, exists) => { Check(exists, "upload confirmation detects an existing destination"); return Task.FromResult(false); }, _ => { }, _ => { }, default);
            Check(device.Files["/sdcard/Download/upload.txt"].SequenceEqual(old) && device.Files.Keys.All(k => !k.Contains(".adbconnect-")), "declined file upload preserves the original and creates no staging files");
            await serial.Upload(send, "/sdcard/Download/upload.txt", (_, _) => Task.FromResult(true), _ => { }, _ => { }, default);
            Check(device.Files["/sdcard/Download/upload.txt"].SequenceEqual(payload) && device.Files.Keys.All(k => !k.Contains(".adbconnect-")), "serial file upload verifies bytes before replacement and removes staging");
            device.Files["/sdcard/Download/upload.txt"] = old; device.Corrupt = true; bool rejected = false;
            try { await serial.Upload(send, "/sdcard/Download/upload.txt", (_, _) => Task.FromResult(true), _ => { }, _ => { }, default); } catch (IOException) { rejected = true; }
            Check(rejected && device.Files["/sdcard/Download/upload.txt"].SequenceEqual(old), "failed upload checksum cannot replace an existing device file"); device.Corrupt = false;
            var network = new DeviceFiles(device.Run, (remote, local, token) => File.WriteAllBytesAsync(local, device.Files[remote], token), async (local, remote, token) => device.Files[remote] = await File.ReadAllBytesAsync(local, token));
            string net = Path.Combine(folder, "network.apk"); await network.Download("/data/app/base.apk", net, _ => { }, default);
            Check(File.ReadAllBytes(net).SequenceEqual(device.Files["/data/app/base.apk"]), "network APK download follows the same final size/hash checks");
            await network.Upload(send, "/sdcard/Download/network.txt", (_, _) => Task.FromResult(true), _ => { }, _ => { }, default);
            Check(device.Files["/sdcard/Download/network.txt"].SequenceEqual(payload), "network file upload verifies the final destination");
            var badNetwork = new DeviceFiles(device.Run, (remote, local, token) => File.WriteAllBytesAsync(local, new byte[] { 1, 2 }, token));
            string protectedNetwork = Path.Combine(folder, "protected-network.apk"); await File.WriteAllBytesAsync(protectedNetwork, old);
            bool badDownload = false; try { await badNetwork.Download("/data/app/base.apk", protectedNetwork, _ => { }, default); } catch (IOException) { badDownload = true; }
            Check(badDownload && File.ReadAllBytes(protectedNetwork).SequenceEqual(old), "a bad network download cannot replace an existing PC APK");
            device.Observe = command => { if (command.Contains(" && mv ")) device.Files["/sdcard/Download/race.txt"] = old; };
            bool raceProtected = false; try { await serial.Upload(send, "/sdcard/Download/race.txt", (_, _) => Task.FromResult(true), _ => { }, _ => { }, default); } catch (IOException) { raceProtected = true; }
            Check(raceProtected && device.Files["/sdcard/Download/race.txt"].SequenceEqual(old), "a destination created after confirmation is not overwritten without approval"); device.Observe = null;
            string protectedFile = Path.Combine(folder, "protected.apk"); await File.WriteAllBytesAsync(protectedFile, old);
            using var cancel = new CancellationTokenSource(); device.Observe = command => { if (command.StartsWith("dd if=")) cancel.Cancel(); };
            bool cancelled = false; try { await serial.Download("/data/app/base.apk", protectedFile, _ => { }, cancel.Token); } catch (OperationCanceledException) { cancelled = true; }
            Check(cancelled && File.ReadAllBytes(protectedFile).SequenceEqual(old) && !Directory.GetFiles(folder).Any(p => p.EndsWith(".part")), "cancelled APK download preserves an existing PC file and cleans partial data");
        }
        finally { foreach (string file in Directory.GetFiles(folder)) File.Delete(file); Directory.Delete(folder); }
    }
}
