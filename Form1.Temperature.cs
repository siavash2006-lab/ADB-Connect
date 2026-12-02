namespace ADB_Connect;
public partial class Form1
{
    private readonly CpuTemperatureReader _temperatureReader=new();
    private CancellationTokenSource? _temperatureCancellation;
    private string? _temperatureSerial;
    private CpuReading? _cpuReading;
    private bool _temperatureBusy;
    private ToolTip? _temperatureTip;
    private void InitializeTemperature()
    {
        _temperatureTip=new ToolTip(components!);
        var timer=new System.Windows.Forms.Timer(components!) {Interval=5000};
        timer.Tick+=async (_,_)=>await SampleTemperatureAsync();
        Shown+=async (_,_)=>{timer.Start();await SampleTemperatureAsync();};
        Disposed+=(_,_)=>{_temperatureCancellation?.Cancel();_temperatureCancellation?.Dispose();};
    }
    private void SyncTemperatureDevice()
    {
        string? selected=_isConnected&&!_closing ? _connectedSerial : null;
        if(selected==_temperatureSerial)return;
        _temperatureCancellation?.Cancel();_temperatureCancellation?.Dispose();
        _temperatureCancellation=new CancellationTokenSource();
        _temperatureSerial=selected;_cpuReading=null;
    }
    private async Task SampleTemperatureAsync()
    {
        SyncTemperatureDevice();
        if(_temperatureBusy||_temperatureSerial==null||_closing)return;
        _temperatureCancellation??=new CancellationTokenSource();
        string serial=_temperatureSerial;var token=_temperatureCancellation.Token;_temperatureBusy=true;
        try
        {
            var reading=await _temperatureReader.ReadAsync(serial,token);
            if(!token.IsCancellationRequested&&serial==_temperatureSerial&&!IsDisposed&&!_closing)
            {
                _cpuReading=reading;_temperatureTip?.SetToolTip(_connectionBadge!,reading?.Source??"");
                UpdateConnectionBadge(_operationCts!=null);
            }
        }
        catch(OperationCanceledException){}
        catch {if(serial==_temperatureSerial&&!IsDisposed){_cpuReading=null;UpdateConnectionBadge(_operationCts!=null);}}
        finally{_temperatureBusy=false;}
    }
}
