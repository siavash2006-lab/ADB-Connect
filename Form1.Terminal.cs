using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
namespace ADB_Connect;
internal static class TerminalCommand
{
    internal static string[] Parse(string text)
    {
        var result=new List<string>();var word=new StringBuilder();char quote='\0';bool started=false;
        foreach(char c in text.Trim())
        {
            if(quote!='\0'){if(c==quote)quote='\0';else word.Append(c);started=true;}
            else if(c is '"' or '\''){quote=c;started=true;}
            else if(char.IsWhiteSpace(c)){if(started){result.Add(word.ToString());word.Clear();started=false;}}
            else{word.Append(c);started=true;}
        }
        if(quote!='\0')throw new ArgumentException("Close the quoted argument before running.");
        if(started)result.Add(word.ToString());
        if(result.Count>0&&result[0].Equals("adb",StringComparison.OrdinalIgnoreCase))result.RemoveAt(0);
        if(result.Count==0)throw new ArgumentException("Enter an ADB command.");
        if(result[0].StartsWith('-'))throw new ArgumentException("Use Active Device instead of ADB global options.");
        if(new[]{"connect","disconnect","kill-server","start-server","pair","reconnect"}.Contains(result[0]))
            throw new ArgumentException("Use the connection controls for this host operation.");
        return result.ToArray();
    }
}
public partial class Form1
{
    private readonly SoftComboBox _terminalMode=new(){DropDownStyle=ComboBoxStyle.DropDownList};
    private readonly TerminalConsole _terminalOutput=new();
    private readonly Button _terminalStop=new(){Text="Stop",Enabled=false};
    private readonly ConcurrentQueue<string> _terminalPending=new();
    private CancellationTokenSource? _terminalCancellation;
    private Task? _terminalTask;
    private void InitializeTerminal()
    {
        BuildTerminalWorkspace();
        _terminalOutput.CommandSubmitted+=StartTerminal;
        _terminalOutput.CancelRequested+=()=>_terminalCancellation?.Cancel();
        _terminalOutput.BeginInput();
        _terminalStop.Click+=(_,_)=>_terminalCancellation?.Cancel();
        var flush=new System.Windows.Forms.Timer(components!){Interval=100};
        flush.Tick+=(_,_)=>{
            var batch=new StringBuilder();
            while(batch.Length<24000&&_terminalPending.TryDequeue(out var text))batch.Append(text);
            if(batch.Length>0)_terminalOutput.AppendOutput(batch.ToString());
            FlushSerial();
        };
        flush.Start();
        Disposed+=(_,_)=>_terminalCancellation?.Cancel();
    }
    private void StartTerminal(string input)
    {
        if (SerialMode) { SendSerialInput(input + _serialSettings.NewLine); return; }
        if(_terminalCancellation!=null||_closing||_operationCts!=null||_handlingUpdate){TerminalText("Finish the current operation first.\r\n");_terminalOutput.BeginInput();return;}
        if(!_isConnected||string.IsNullOrEmpty(_connectedSerial)){TerminalText("Select a connected device first.\r\n");_terminalOutput.BeginInput();return;}
        input=input.Trim();if(input.Length==0){_terminalOutput.BeginInput();return;}
        try
        {
            string serial=_connectedSerial;
            var command=_terminalMode.SelectedIndex==0?new[]{"shell",input}:TerminalCommand.Parse(input);
            var arguments=new[]{"-s",serial}.Concat(command).ToArray();
            _terminalCancellation=new CancellationTokenSource(TimeSpan.FromMinutes(5));
            TerminalText($"[{serial}]\r\n");
            _terminalTask=RunTerminalAsync(arguments,_terminalCancellation);
        }
        catch(Exception ex){TerminalText(ex.Message+"\r\n");_terminalOutput.BeginInput();}
    }
    private void TerminalText(string text)
    {
        _terminalPending.Enqueue(text);
        while(_terminalPending.Count>256)_terminalPending.TryDequeue(out _);
    }
    private async Task RunTerminalAsync(string[] arguments,CancellationTokenSource cancellation)
    {
        UpdateUiByConnectionState();UpdateTerminalControls();
        try
        {
            using var process=new Process{StartInfo=ProcessExecutor.Create(AdbRunner.AdbPath,arguments)};
            process.StartInfo.RedirectStandardInput=true;
            process.Start(); process.StandardInput.Close();
            async Task Drain(StreamReader reader)
            {
                var buffer=new char[2048];int read;
                while((read=await reader.ReadAsync(buffer))>0)TerminalText(new string(buffer,0,read));
            }
            var output=Drain(process.StandardOutput);var error=Drain(process.StandardError);
            try{await process.WaitForExitAsync(cancellation.Token);}
            catch(OperationCanceledException){await ProcessExecutor.KillAsync(process);TerminalText("\r\nStopped / 5-minute timeout. Completed device changes are not undone.\r\n");}
            await Task.WhenAll(output,error);TerminalText($"\r\n[exit {process.ExitCode}]\r\n");
        }
        catch(Exception ex){TerminalText(ex.Message+"\r\n");_terminalOutput.BeginInput();}
        finally
        {
            _terminalCancellation=null;cancellation.Dispose();
            if(!IsDisposed&&!_closing){UpdateUiByConnectionState();_terminalOutput.BeginInput();}
        }
    }
}


