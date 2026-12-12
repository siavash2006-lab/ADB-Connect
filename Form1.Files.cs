namespace ADB_Connect;
public partial class Form1
{
    private DeviceCommand CaptureDeviceCommand()
    {
        if (SerialMode)
        {
            var device = RequireSerialDevice();
            return (command, timeout, token) => device.Run(command, token, timeout);
        }
        string serial = _operationSerial ?? _connectedSerial ?? throw new IOException("Connect a device first.");
        return async (command, timeout, token) =>
        {
            var r = await AdbRunner.RunArgumentsAsync(new[] { "-s", serial, "shell", command }, timeout, token);
            return new(r.exitCode, r.stdout + (r.stderr.Length == 0 ? "" : "\n" + r.stderr));
        };
    }
    private DeviceFiles CaptureDeviceFiles()
    {
        var command = CaptureDeviceCommand();
        if (SerialMode) return new(command);
        string serial = _operationSerial ?? _connectedSerial ?? throw new IOException("Connect a device first.");
        async Task Transfer(string verb, string first, string second, CancellationToken token)
        {
            var r = await AdbRunner.RunArgumentsAsync(new[] { "-s", serial, verb, first, second }, 0, token);
            if (r.exitCode != 0) throw new IOException("ADB file transfer failed: " + r.stdout + "\n" + r.stderr);
        }
        return new(command, (remote, local, token) => Transfer("pull", remote, local, token), (local, remote, token) => Transfer("push", local, remote, token));
    }
    private static string SafeLocalName(string value) => string.Concat(value.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim().TrimEnd('.');
    private async Task ExportApkAsync(string package)
    {
        if (!EnsureConnected()) return;
        var files = CaptureDeviceFiles(); string[] paths = await files.ApkPaths(package, OperationToken);
        string name = SafeLocalName(package + "-" + _appVersions.GetValueOrDefault(package, "APK"));
        if (name.Length > 160) name = package;
        string? local = null, stage = null;
        if (paths.Length == 1)
        {
            using var dialog = new SaveFileDialog { Title = "Save installed APK", Filter = "Android APK (*.apk)|*.apk", FileName = name + ".apk", InitialDirectory = CapturePreferences.LastFolder("files"), OverwritePrompt = true };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            local = dialog.FileName;
        }
        else
        {
            using var dialog = new FolderBrowserDialog { Description = "Choose where to save the base APK and all split APKs", InitialDirectory = CapturePreferences.LastFolder("files"), UseDescriptionForTitle = true };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            local = Path.Combine(dialog.SelectedPath, name + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N")[..6]);
            stage = local + ".part"; Directory.CreateDirectory(stage);
        }
        _canCancelOperation = true; UpdateUiByConnectionState();
        try
        {
            if (SerialMode)
            {
                var stats = await CaptureDeviceCommand()($"wc -c {string.Join(" ", paths.Select(SerialShell.Quote))}", 15000, OperationToken);
                string sizeInfo = stats.Code == 0 ? stats.Output : "Size unavailable";
                if (AppDialog.Show(this, $"Download {paths.Length} APK file(s) over {_serialSettings.Baud} baud? Serial downloads can be slow.\n\n{sizeInfo}", "Get APK", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            }
            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < paths.Length; i++)
            {
                string leaf = SafeLocalName(paths[i].Split('/').Last());
                if (leaf.Length == 0 || !usedNames.Add(leaf)) leaf = $"part-{i}.apk";
                string destination = stage == null ? local : Path.Combine(stage, leaf);
                await files.Download(paths[i], destination!, p => _appOperationStatus.Text = $"APK {i + 1}/{paths.Length}: {p}%", OperationToken);
            }
            if (stage != null)
            {
                await File.WriteAllTextAsync(Path.Combine(stage, "INSTALL.txt"), "This package uses split APKs. Install the complete set together with adb install-multiple; the base APK alone may not work.\nPackage: " + package, OperationToken);
                Directory.Move(stage, local!); stage = null;
            }
            CapturePreferences.Remember("files", local!);
            _appOperationStatus.Text = "APK saved and SHA-256 verified: " + local;
            AppDialog.Show(this, _appOperationStatus.Text, "Get APK", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        finally
        {
            if (stage != null && Directory.Exists(stage))
            {
                // This new GUID staging directory belongs only to this export.
                foreach (string file in Directory.GetFiles(stage)) File.Delete(file);
                Directory.Delete(stage);
            }
            _canCancelOperation = false; UpdateUiByConnectionState();
        }
    }
    private async Task SendFileAsync()
    {
        if (!EnsureConnected()) return;
        using var pick = new OpenFileDialog { Title = "Select file to send", CheckFileExists = true, InitialDirectory = CapturePreferences.LastFolder("files") };
        if (pick.ShowDialog(this) != DialogResult.OK) return;
        var files = CaptureDeviceFiles();
        using var folder = new DeviceFolderDialog(files, OperationToken);
        if (folder.ShowDialog(this) != DialogResult.OK) return;
        string remote = folder.SelectedPath.TrimEnd('/') + "/" + Path.GetFileName(pick.FileName);
        _canCancelOperation = true; UpdateUiByConnectionState();
        try
        {
            string lastStatus = "";
            await files.Upload(pick.FileName, remote, async (size, exists) =>
            {
                string timing = SerialMode ? "\nEstimated serial transfer: " + (await files.Estimate(size, _serialSettings, OperationToken)).TotalMinutes.ToString("0.0") + " minutes (may take longer)." : "";
                return AppDialog.Show(this, $"Send {Path.GetFileName(pick.FileName)} ({size:N0} bytes) to:\n{remote}{timing}" + (exists ? "\n\nReplace the existing file?" : "\n\nContinue?"), "Send file", MessageBoxButtons.YesNo, exists ? MessageBoxIcon.Warning : MessageBoxIcon.Question) == DialogResult.Yes;
            }, p => _appOperationStatus.Text = $"Sending file: {p}%", s => { lastStatus = s; _appOperationStatus.Text = s; AppendLog(s, Color.Orange); }, OperationToken);
            if (lastStatus.Length > 0) { CapturePreferences.Remember("files", pick.FileName); AppDialog.Show(this, lastStatus, "Send file"); }
            else _appOperationStatus.Text = "File transfer cancelled before upload.";
        }
        finally { _canCancelOperation = false; UpdateUiByConnectionState(); }
    }
}
