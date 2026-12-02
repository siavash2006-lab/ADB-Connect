using System.Reflection;
using System.Drawing.Imaging;
using System.Text;
using ADB_Connect;
internal static class FeatureChecks
{
    internal static void Run()
    {
        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static|BindingFlags.Instance;
        var assembly=typeof(Form1).Assembly;
        void Require(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS: "+name);}
        var geometry=assembly.GetType("ADB_Connect.VideoGeometry")!.GetMethod("Fit",flags)!;
        Rectangle Fit(Size area,Size content)=>(Rectangle)geometry.Invoke(null,new object[]{area,content})!;
        Require(Fit(new Size(1000,600),new Size(1920,1080))==new Rectangle(0,19,1000,562),"landscape capture excludes top/bottom margins");
        Require(Fit(new Size(1000,600),new Size(1080,1920))==new Rectangle(331,0,338,600),"portrait capture excludes left/right margins");
        var parser=assembly.GetType("ADB_Connect.TerminalCommand")!.GetMethod("Parse",flags)!;
        var parsed=(string[])parser.Invoke(null,new object[]{"adb install \"C:\\My Files\\app.apk\""})!;
        Require(parsed.SequenceEqual(new[]{"install",@"C:\My Files\app.apk"}),"ADB terminal preserves quoted paths");
        bool reject=false;
        try{parser.Invoke(null,new object[]{"adb -s other-device shell id"});}catch(TargetInvocationException){reject=true;}
        Require(reject,"terminal cannot override selected device");

        string path=Path.Combine(Path.GetTempPath(),"adb-video-"+Guid.NewGuid().ToString("N")+".avi");
        var writerType=assembly.GetType("ADB_Connect.MjpegWriter")!;
        try
        {
            using(var writer=(IDisposable)Activator.CreateInstance(writerType,flags,null,new object[]{path,160,90},null)!)
            {
                using var bitmap=new Bitmap(160,90);using(var graphics=Graphics.FromImage(bitmap))graphics.Clear(Color.OrangeRed);
                using var jpeg=new MemoryStream();bitmap.Save(jpeg,ImageFormat.Jpeg);
                for(int i=0;i<20;i++)writerType.GetMethod("AddFrame")!.Invoke(writer,new object[]{jpeg.ToArray()});
            }
            byte[] data=File.ReadAllBytes(path);
            Require(Encoding.ASCII.GetString(data,0,4)=="RIFF"&&BitConverter.ToUInt32(data,4)==data.Length-8,"AVI RIFF size finalized");
            int movi=Find(data,"movi"),idx=Find(data,"idx1");
            Require(movi>0&&idx>movi&&BitConverter.ToInt32(data,idx+4)==20*16,"AVI index contains all frames");
            for(int i=0;i<20;i++)
            {
                int entry=idx+8+i*16;
                int offset=(int)BitConverter.ToUInt32(data,entry+8),length=(int)BitConverter.ToUInt32(data,entry+12);
                Require(Encoding.ASCII.GetString(data,movi+offset,4)=="00dc","AVI frame offset "+i);
                using var stream=new MemoryStream(data,movi+offset+8,length);
                using var frame=Image.FromStream(stream);
                if(frame.Width!=160||frame.Height!=90)throw new Exception("Invalid JPEG frame");
            }
            // Keep a small synthetic sample for independent decoder verification.
            Directory.CreateDirectory("publish/qa-1.7.0");
            File.Copy(path,"publish/qa-1.7.0/recording-sample.avi",true);
        }
        finally{File.Delete(path);}
        CheckHostClosing();
        CheckConsoleInput();
    }
    private static void CheckConsoleInput()
    {
        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance;
        var type=typeof(Form1).Assembly.GetType("ADB_Connect.TerminalConsole")!;
        using var console=(RichTextBox)Activator.CreateInstance(type,true)!;
        void Call(string method,params object[] args)=>type.GetMethod(method,flags)!.Invoke(console,args);
        void Type(string text){foreach(char c in text)Call("OnKeyPress",new KeyPressEventArgs(c));}
        void Key(Keys key)=>Call("OnKeyDown",new KeyEventArgs(key));
        Call("BeginInput");Type("getprop");
        if(console.Text!="shell> getprop")throw new Exception("Console inline typing failed");
        Key(Keys.Enter);Call("BeginInput");Key(Keys.Up);
        if(!console.Text.EndsWith("shell> getprop"))throw new Exception("Command history failed");
        Call("AppendOutput","result\n");
        if(!console.Text.EndsWith("shell> getprop"))throw new Exception("Output erased pending input");
        string before=console.Text;console.Select(0,5);Key(Keys.Delete);
        if(console.Text!=before)throw new Exception("History was editable");
        console.Select(0,0);Type("x");
        if(!console.Text.EndsWith("getpropx")||!console.ReadOnly||console.CanUndo)throw new Exception("Prompt editing state unsafe");
        Console.WriteLine("PASS: inline console typing, Enter, history, async output preservation and protected transcript.");
    }
    private static void CheckHostClosing()
    {
        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance;
        string path=Path.Combine(Path.GetTempPath(),"adb-close-"+Guid.NewGuid().ToString("N")+".avi");
        using var runner=new ScrcpyRunner();
        using var host=new ScrcpyHostForm(runner,"FAKE",null,false,null,false);
        var type=typeof(Form1).Assembly.GetType("ADB_Connect.MjpegWriter")!;
        var writer=Activator.CreateInstance(type,flags,null,new object[]{path,160,90},null)!;
        using var bitmap=new Bitmap(160,90);using var stream=new MemoryStream();bitmap.Save(stream,ImageFormat.Jpeg);
        byte[] jpeg=stream.ToArray();
        typeof(ScrcpyHostForm).GetField("_recording",flags)!.SetValue(host,writer);
        typeof(ScrcpyHostForm).GetField("_recordFile",flags)!.SetValue(host,path);
        var frame=Task.Run(async()=>{await Task.Delay(150);type.GetMethod("AddFrame")!.Invoke(writer,new object[]{jpeg});});
        typeof(ScrcpyHostForm).GetField("_frameTask",flags)!.SetValue(host,frame);
        var finish=(Task)typeof(ScrcpyHostForm).GetMethod("FinishForOwnerAsync",flags)!.Invoke(host,null)!;
        var timer=System.Diagnostics.Stopwatch.StartNew();
        while(!finish.IsCompleted&&timer.ElapsedMilliseconds<5000){Application.DoEvents();Thread.Sleep(10);}
        try
        {
            if(!finish.IsCompleted)throw new Exception("Recording close timed out");
            finish.GetAwaiter().GetResult();
            byte[] data=File.ReadAllBytes(path);
            if(!frame.IsCompleted||Find(data,"idx1")<0||BitConverter.ToUInt32(data,4)!=data.Length-8)throw new Exception("Recording not finalized on close");
            Console.WriteLine("PASS: TV host shutdown waits for active frame and finalizes AVI index.");
        }
        finally{File.Delete(path);}
    }
    private static int Find(byte[] bytes,string text)
    {
        byte[] target=Encoding.ASCII.GetBytes(text);
        for(int i=0;i<=bytes.Length-target.Length;i++)if(bytes.AsSpan(i,target.Length).SequenceEqual(target))return i;
        return -1;
    }
}
