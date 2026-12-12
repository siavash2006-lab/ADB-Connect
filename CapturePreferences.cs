namespace ADB_Connect;
internal static class CapturePreferences
{
    private static string FilePath(string kind) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ADB Connect",kind+"-folder.txt");
    internal static string LastFolder(string kind)
    {
        try { string folder=File.ReadAllText(FilePath(kind)).Trim(); if(Directory.Exists(folder))return folder; }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
        return kind switch { "screenshot" => Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "recording" => Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), _ => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads") };
    }
    internal static void Remember(string kind,string file)
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(FilePath(kind))!);File.WriteAllText(FilePath(kind),Path.GetDirectoryName(Path.GetFullPath(file))!); }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
    }
}
