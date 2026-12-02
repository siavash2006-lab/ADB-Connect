using ADB_Connect;
internal static class TemperatureChecks
{
    internal static async Task Run()
    {
        void Require(bool condition,string name){if(!condition)throw new Exception(name);Console.WriteLine("PASS: "+name);}
        Require(CpuTemperatureReader.Parse("realtek","Thermal\r\n=======\r\n57250\r\n")?.Celsius==57.25,"Realtek sample uses supplied millidegree conversion");
        Require(CpuTemperatureReader.Parse("sysfs","/sys/a|battery|42000\n/sys/b|cpu-thermal|61000\n/sys/c|gpu|90000")?.Celsius==61,"CPU selection excludes battery and GPU");
        Require(CpuTemperatureReader.Parse("sysfs","/sys/a|cpu|999000")==null,"out-of-range sensor rejected");
        Require(CpuTemperatureReader.Parse("sysfs","/sys/a|thermal_zone0|55000")==null,"unlabelled zone not guessed as CPU");
        Require(CpuTemperatureReader.Parse("hwmon","/sys/a|coretemp Package id 0|48000")?.Celsius==48,"hwmon CPU labelled sensor");
        Require(CpuTemperatureReader.Parse("realtek","Permission denied")==null,"unsupported sensor hidden");
        Require(CpuTemperatureReader.Parse("thermalservice","Cached temperatures:\nTemperature{mValue=88.0, mType=0}\nCurrent temperatures from HAL:\nTemperature{mValue=52.0, mType=0, mName=cpu}\nTemperature{mValue=66.0, mType=2}")?.Celsius==52,"only current HAL CPU temperature accepted");
        Require(CpuTemperatureReader.Parse("thermalservice","Cached temperatures:\nTemperature{mValue=88.0, mType=0}")==null,"cached-only thermal data is hidden");
        var calls=new List<string>();
        bool fail=false;
        var reader=new CpuTemperatureReader((serial,command,token)=>{
            calls.Add(serial+":"+command);
            return Task.FromResult(command=="/vendor/bin/rtk_system_info"&&!fail
                ? (0,"Thermal\n=====\n60000\n","") : (1,"","unavailable"));
        });
        Require((await reader.ReadAsync("A",CancellationToken.None))?.Celsius==60&&calls.Count==4,"discovery tries supported methods");
        calls.Clear();
        Require((await reader.ReadAsync("A",CancellationToken.None))?.Celsius==60&&calls.Count==1,"working method reused for same device");
        fail=true;calls.Clear();
        Require(await reader.ReadAsync("A",CancellationToken.None)==null&&calls.Count==1,"failed cached sample immediately hides temperature");
        calls.Clear();
        Require(await reader.ReadAsync("B",CancellationToken.None)==null&&calls.Count==4,"different device has separate discovery");
        calls.Clear();await reader.ReadAsync("B",CancellationToken.None);
        Require(calls.Count==0,"unsupported devices use quiet discovery backoff");    }
}
