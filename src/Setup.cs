using System;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Acer Keyboard Filter Setup")]
[assembly: AssemblyDescription("Acer Keyboard Filter Setup")]
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
class Setup
{
    static readonly string Target=KeyboardSwitch.Target;
    static readonly string Key=@"SYSTEM\CurrentControlSet\Enum\"+Target;
    const string Service=@"SYSTEM\CurrentControlSet\Services\keyboard";
    const string ClassKey=@"SYSTEM\CurrentControlSet\Control\Class\{4d36e96b-e325-11ce-bfc1-08002be10318}";
    const string Owner="Interception - Acer PS/2 keyboard only";
    const string Hash="2CB5EC142CFAC879BCE4A2F9549258DB972AEBBD24F4551B6B748B464EB7DBA9";
    static string Dest=Path.Combine(Environment.SystemDirectory,@"drivers\keyboard.sys");
    static string Source=Path.Combine(Application.StartupPath,"keyboard.sys");
    static uint node;
    internal static int stage;
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    static extern uint CM_Locate_DevNodeW(out uint d,string id,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    static extern uint CM_Set_DevNode_Registry_PropertyW(uint d,uint prop,byte[] value,uint bytes,uint flags);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool MoveFileExW(string source,string target,uint flags);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern uint QueryDosDeviceW(string name,StringBuilder buffer,uint length);
    internal static bool Valid(string path)
    {
        using(var file=File.OpenRead(path))
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","")==Hash;
    }
    static object Get(string key,string name)
    {
        using(var k=Registry.LocalMachine.OpenSubKey(key))return k==null?null:k.GetValue(name);
    }
    static int Sc(string args)
    {
        var info=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"sc.exe"),args);
        info.WorkingDirectory=Environment.SystemDirectory;
        info.UseShellExecute=false;info.CreateNoWindow=true;
        using(var p=Process.Start(info)){p.WaitForExit();return p.ExitCode;}
    }
    internal static bool Scope()
    {
        if(String.IsNullOrEmpty(Target) || CM_Locate_DevNodeW(out node,Target,0)!=0)return false;
        if(!string.Equals((string)Get(Key,"Service"),"i8042prt",StringComparison.OrdinalIgnoreCase))return false;
        if(!string.Equals((string)Get(Key,"ClassGUID"),"{4d36e96b-e325-11ce-bfc1-08002be10318}",StringComparison.OrdinalIgnoreCase))return false;
        var global=Get(ClassKey,"UpperFilters") as string[];
        return global!=null && !Array.Exists(global,n=>string.Equals(n,"keyboard",StringComparison.OrdinalIgnoreCase));
    }
    static bool Linked(){
        var names=Get(Key,"UpperFilters") as string[];
        return names!=null && names.Length==1 && names[0]=="keyboard";
    }
    static uint Set(bool add)
    {
        byte[] data=add?Encoding.Unicode.GetBytes("keyboard\0\0"):null;
        return CM_Set_DevNode_Registry_PropertyW(node,0x12,data,add?(uint)data.Length:0,0);
    }
    static bool Endpoint(){return QueryDosDeviceW("interception00",new StringBuilder(512),512)>0;}
    static bool RemoveFile(){
        if(!File.Exists(Dest))return true;
        if(!Valid(Dest))return false;
        try{File.Delete(Dest);return true;}
        catch{return MoveFileExW(Dest,null,4);}
    }
    internal static int Remove()
    {
        if(!Scope() || (string)Get(Service,"DisplayName")!=Owner || !Linked())return 81;
        if(File.Exists(Dest) && !Valid(Dest))return 82;
        if(Get(Key,"UpperFilters")!=null){
            if(!Linked())return 83;
            uint result=Set(false);
            if(result!=0 || Get(Key,"UpperFilters")!=null)return 900+(int)result;
        }
        if(Sc("delete keyboard")!=0)return 84;
        return RemoveFile()?0:85;
    }
    internal static int Install(){
        stage=1;
        if(!Scope() || Get(Key,"UpperFilters")!=null || Convert.ToInt32(Get(Key,"ConfigFlags"))!=0)return 11;
        if(Endpoint() || File.Exists(Dest) || Registry.LocalMachine.OpenSubKey(Service)!=null)return 12;
        if(!Valid(Source) || !KeyboardSwitch.AsusReady())return 13;
        bool copied=false,created=false,committed=false;
        try{
            stage=2;
            using(var origin=new FileStream(Source,FileMode.Open,FileAccess.Read,FileShare.Read))
            using(var target=new FileStream(Dest,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                copied=true;
                origin.CopyTo(target);
            }
            if(!Valid(Dest))return 14;
            stage=3;
            int rc=Sc("create keyboard type= kernel start= demand error= normal binPath= \"System32\\drivers\\keyboard.sys\" DisplayName= \""+Owner+"\"");
            if(rc!=0)return 10000+rc;
            created=true;
            stage=4;
            rc=Sc("start keyboard");
            if(rc!=0)return 20000+rc;
            Thread.Sleep(800);
            if(!Endpoint())return 15;
            stage=5;
            if(!Scope() || Get(Key,"UpperFilters")!=null || !KeyboardSwitch.AsusReady() || !KeyboardSwitch.BuiltIn().CanSwitchOff)return 16;
            uint cr=Set(true);
            if(cr!=0)return 30000+(int)cr;
            committed=Linked();
            return committed?0:17;
        }finally{
            if(!committed && Get(Key,"UpperFilters")==null){
                if(created){Sc("stop keyboard");Sc("delete keyboard");}
                if(copied)RemoveFile();
            }
        }
    }
}
