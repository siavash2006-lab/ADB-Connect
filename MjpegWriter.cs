using System.Text;
namespace ADB_Connect;

// Classic AVI/MJPEG: each frame is a complete JPEG, no external encoder needed.
internal sealed class MjpegWriter : IDisposable
{
    private readonly BinaryWriter _writer;
    private readonly List<(uint Offset,uint Size)> _index=new();
    private readonly long _riffSize,_headerFrames,_streamFrames,_moviSize,_moviStart;
    private bool _closed;
    public const int FramesPerSecond=10;
    public MjpegWriter(string path,int width,int height)
    {
        if(width<1||height<1||width>32767||height>32767)throw new ArgumentOutOfRangeException(nameof(width));
        _writer=new BinaryWriter(new FileStream(path,FileMode.Create,FileAccess.ReadWrite,FileShare.Read),Encoding.ASCII);
        Four("RIFF");_riffSize=Position;_writer.Write(0);Four("AVI ");
        long hdrl=BeginList("hdrl");
        Four("avih");_writer.Write(56);_writer.Write(1000000/FramesPerSecond);_writer.Write(0);_writer.Write(0);_writer.Write(0x10);
        _headerFrames=Position;_writer.Write(0);_writer.Write(0);_writer.Write(1);_writer.Write(0);
        _writer.Write(width);_writer.Write(height);for(int i=0;i<4;i++)_writer.Write(0);
        long strl=BeginList("strl");
        Four("strh");_writer.Write(56);Four("vids");Four("MJPG");_writer.Write(0);_writer.Write((short)0);_writer.Write((short)0);
        _writer.Write(0);_writer.Write(1);_writer.Write(FramesPerSecond);_writer.Write(0);
        _streamFrames=Position;_writer.Write(0);_writer.Write(0);_writer.Write(-1);_writer.Write(0);
        _writer.Write((short)0);_writer.Write((short)0);_writer.Write((short)width);_writer.Write((short)height);
        Four("strf");_writer.Write(40);_writer.Write(40);_writer.Write(width);_writer.Write(height);_writer.Write((short)1);_writer.Write((short)24);
        Four("MJPG");_writer.Write(width*height*3);for(int i=0;i<4;i++)_writer.Write(0);
        EndList(strl);EndList(hdrl);
        _moviSize=BeginList("movi");_moviStart=_moviSize+4;
    }
    private long Position=>_writer.BaseStream.Position;
    private void Four(string text)=>_writer.Write(Encoding.ASCII.GetBytes(text));
    private long BeginList(string type){Four("LIST");long size=Position;_writer.Write(0);Four(type);return size;}
    private void Patch(long position,uint value){long end=Position;_writer.BaseStream.Position=position;_writer.Write(value);_writer.BaseStream.Position=end;}
    private void EndList(long size)=>Patch(size,checked((uint)(Position-size-4)));
    public int FrameCount=>_index.Count;
    public void AddFrame(byte[] jpeg)
    {
        if(_closed)throw new ObjectDisposedException(nameof(MjpegWriter));
        if(Position+jpeg.Length+_index.Count*16L>1800L*1024*1024)throw new IOException("Recording reached the 1.8 GB AVI limit. Start a new recording.");
        long start=Position;Four("00dc");_writer.Write(jpeg.Length);_writer.Write(jpeg);
        if((jpeg.Length&1)!=0)_writer.Write((byte)0);
        _index.Add((checked((uint)(start-_moviStart)),(uint)jpeg.Length));
    }
    public void Dispose()
    {
        if(_closed)return;_closed=true;
        try
        {
            EndList(_moviSize);Four("idx1");_writer.Write(_index.Count*16);
            foreach(var item in _index){Four("00dc");_writer.Write(0x10);_writer.Write(item.Offset);_writer.Write(item.Size);}
            Patch(_headerFrames,(uint)_index.Count);Patch(_streamFrames,(uint)_index.Count);Patch(_riffSize,checked((uint)(Position-8)));
        }
        finally{_writer.Dispose();}
    }
}
internal static class VideoGeometry
{
    internal static Rectangle Fit(Size area,Size content)
    {
        if(area.Width<=0||area.Height<=0||content.Width<=0||content.Height<=0)return Rectangle.Empty;
        double scale=Math.Min((double)area.Width/content.Width,(double)area.Height/content.Height);
        int width=Math.Max(1,(int)Math.Round(content.Width*scale)),height=Math.Max(1,(int)Math.Round(content.Height*scale));
        return new((area.Width-width)/2,(area.Height-height)/2,width,height);
    }
}
