using System.Diagnostics;
using System.Drawing.Imaging;
namespace ADB_Connect;
public sealed partial class ScrcpyHostForm
{
    private readonly ToolStripButton _btnRecord=new("Record");
    private readonly System.Windows.Forms.Timer _recordTimer=new(){Interval=100};
    private MjpegWriter? _recording;
    private readonly Stopwatch _recordClock=new();
    private Task? _frameTask;
    private bool _finishingRecording;
    private Size _recordSize;
    private byte[]? _previousFrame;
    private string? _recordFile;
    private bool _recordingNeedsSave;

    private void InitializeRecording()
    {
        _toolbar.Items.Insert(1,_btnRecord);
        _btnRecord.AutoToolTip=false; _btnRecord.ToolTipText="";
        _btnRecord.Enabled=false;
        _toolbar.ShowItemToolTips=false;
        _btnRecord.Click+=async (_,_)=>{
            if(_recording!=null){await StopRecordingAsync();await SavePendingRecordingAsync();return;}
            if(_recordingNeedsSave){await SavePendingRecordingAsync();return;}
            try
            {
                if(_scrcpyWindow==IntPtr.Zero||_videoSize==null)throw new InvalidOperationException("Wait for the video dimensions before recording.");
                Rectangle rect=CaptureRectangle();
                string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ADB Connect","Recordings");
                Directory.CreateDirectory(folder);
                _recordSize=rect.Size;_recordFile=Path.Combine(folder,"Recording-"+Guid.NewGuid().ToString("N")+".avi");
                _recording=new MjpegWriter(_recordFile,rect.Width,rect.Height);
                _recordingNeedsSave=true;
                _previousFrame=null;_recordClock.Restart();
                _btnRecord.Text="Save";_btnScreenshot.Enabled=false;_recordTimer.Start();CaptureRecordingFrame();
            }
            catch(Exception ex){await StopRecordingAsync();AppDialog.Show(this,ex.Message,"Recording");}
        };
        _recordTimer.Tick+=(_,_)=>CaptureRecordingFrame();
        Disposed+=(_,_)=>_recordTimer.Dispose();
    }
    private void UpdateCaptureControls()
    {
        if (IsDisposed) return;
        bool ready = !_stopInProgress && _scrcpyWindow != IntPtr.Zero && IsWindow(_scrcpyWindow) && _videoSize is { Width: > 0, Height: > 0 };
        _btnScreenshot.Enabled = ready && _recording == null && !_finishingRecording;
        _btnRecord.Enabled = !_stopInProgress && !_finishingRecording && _saveRecordingTask is not { IsCompleted: false } && (_recordingNeedsSave || ready);
    }
    private Rectangle CaptureRectangle()
    {
        if(WindowState==FormWindowState.Minimized||!Visible)throw new InvalidOperationException("Restore the TV Control window before capture.");
        if(_videoSize==null)throw new InvalidOperationException("Video dimensions are not available yet.");
        var rect=VideoGeometry.Fit(_videoPanel.ClientSize,_videoSize.Value);
        if(rect.IsEmpty)throw new InvalidOperationException("The visible video area is empty.");
        return _videoPanel.RectangleToScreen(rect);
    }
    private Bitmap CaptureVisibleFrame(Size? outputSize=null)
    {
        Rectangle area=CaptureRectangle();
        using var source=new Bitmap(area.Width,area.Height,PixelFormat.Format24bppRgb);
        using(var graphics=Graphics.FromImage(source))graphics.CopyFromScreen(area.Location,Point.Empty,area.Size);
        return new Bitmap(source,outputSize??area.Size);
    }
    private void CaptureRecordingFrame()
    {
        if(_recording==null||_finishingRecording||_frameTask is {IsCompleted:false})return;
        _frameTask=WriteRecordingFrameAsync();
    }
    private async Task WriteRecordingFrameAsync()
    {
        try
        {
            using var frame=CaptureVisibleFrame(_recordSize);
            var writer=_recording!;
            int number=(int)(_recordClock.Elapsed.TotalSeconds*MjpegWriter.FramesPerSecond);
            await Task.Run(()=>{
                if(writer.FrameCount>number)return;
                if(number-writer.FrameCount>100)throw new IOException("Recording interrupted for more than 10 seconds. Start a new recording.");
                using var stream=new MemoryStream();frame.Save(stream,ImageFormat.Jpeg);
                byte[] jpeg=stream.ToArray();
                // Repeat the last frame for missed slots rather than speeding up playback.
                while(writer.FrameCount<number)writer.AddFrame(_previousFrame??jpeg);
                writer.AddFrame(jpeg);_previousFrame=jpeg;
            });
            if(!IsDisposed)_statusLabel.Text=$"REC {_recordClock.Elapsed:mm\\:ss} · video only";
        }
        catch(Exception ex)
        {
            _recordTimer.Stop();
            // The current task owns the writer until its finally/continuation completes.
            if(!IsDisposed)BeginInvoke(new Action(async ()=>{
                await StopRecordingAsync();
                AppDialog.Show(this,ex.Message,"Recording stopped");
            }));
        }
    }
    private Task? _stopRecordingTask;
    private Task StopRecordingAsync() => _stopRecordingTask is { IsCompleted: false } ? _stopRecordingTask : (_stopRecordingTask = FinishRecordingAsync());
    private async Task FinishRecordingAsync()
    {
        if(_finishingRecording)return;
        _finishingRecording=true;_recordTimer.Stop();_btnRecord.Enabled=false;
        try
        {
            if(_frameTask!=null)await _frameTask;
            if(_recording!=null)
            {
                var recording=_recording;_recording=null;
                await Task.Run(()=>recording.Dispose());
                if(!IsDisposed)_statusLabel.Text="Recording ready to save";
            }
        }
        catch(Exception ex){if(!IsDisposed)AppDialog.Show(this,ex.Message,"Finalize recording");}
        finally{_recordClock.Stop();_previousFrame=null;_btnRecord.Text=_recordingNeedsSave?"Save":"Record";_finishingRecording=false;UpdateCaptureControls();}
    }
    private Task? _saveRecordingTask;
    private Task SavePendingRecordingAsync() => _saveRecordingTask is { IsCompleted: false } ? _saveRecordingTask : (_saveRecordingTask = SavePendingRecordingCoreAsync());
    private async Task SavePendingRecordingCoreAsync()
    {
        if(!_recordingNeedsSave||_recordFile==null||IsDisposed)return;
        using var dialog=new SaveFileDialog{
            Title="Save recording",Filter="AVI video (*.avi)|*.avi",AddExtension=true,OverwritePrompt=true,
            FileName=$"ADB_Recording_{DateTime.Now:yyyyMMdd_HHmmss}.avi",
            InitialDirectory=CapturePreferences.LastFolder("recording")
        };
        if(dialog.ShowDialog(this)!=DialogResult.OK)
        {
            _statusLabel.Text="Recording retained — click Save to choose a location";
            return;
        }
        _btnRecord.Enabled=false;
        try
        {
            string pending=_recordFile;
            await Task.Run(()=>File.Copy(pending,dialog.FileName,true));
            CapturePreferences.Remember("recording",dialog.FileName);
            _recordingNeedsSave=false;_recordFile=null;
            // Delete only the app-owned temporary recording after a successful copy.
            try{File.Delete(pending);}catch(IOException){}catch(UnauthorizedAccessException){}
            _btnRecord.Text="Record";_statusLabel.Text="Saved: "+Path.GetFileName(dialog.FileName);
        }
        catch(Exception ex){AppDialog.Show(this,ex.Message+"\nThe recording is retained at:\n"+_recordFile,"Save recording");}
        finally{_btnRecord.Enabled=!_stopInProgress;}
    }}

