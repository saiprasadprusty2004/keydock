using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

internal static class Hardware
{
    internal const string Service=@"SYSTEM\CurrentControlSet\Services\keyboard";
    internal const string TargetName="LaptopSwitchTarget";
    internal const string Devices=@"SYSTEM\CurrentControlSet\Enum\";
    const string Settings=@"Software\LaptopKeyboardSwitch";
    const string KeyboardClass="{4d36e96b-e325-11ce-bfc1-08002be10318}";
    const string SystemContainer="{00000000-0000-0000-ffff-ffffffffffff}";
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    internal static extern uint CM_Locate_DevNodeW(out uint node,string id,uint flags);
    [DllImport("cfgmgr32.dll")]
    static extern uint CM_Get_DevNode_Status(out uint status,out uint problem,uint node,uint flags);

    internal static bool Equal(string a,string b){
        return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);
    }
    internal static bool ValidId(string id){
        if(String.IsNullOrEmpty(id) || id.Length>=200)return false;
        var parts=id.Split('\\');
        if(parts.Length!=3 || (!Equal(parts[0],"ACPI") && !Equal(parts[0],"HID")))return false;
        foreach(var part in parts){
            if(part=="" || part=="." || part=="..")return false;
            foreach(char ch in part)if(ch<33 || ch>126 || ch=='/' || ch=='#')return false;
        }
        return true;
    }
    internal static bool Supported(string id,string service,string category){
        if(!ValidId(id) || !Equal(category,KeyboardClass))return false;
        return id.StartsWith(@"ACPI\",StringComparison.OrdinalIgnoreCase)
            ? Equal(service,"i8042prt") : Equal(service,"kbdhid");
    }
    internal static string Target{
        get{
            using(var key=Registry.LocalMachine.OpenSubKey(Service)){
                string id=key==null?null:key.GetValue(TargetName) as string;
                return ValidId(id)?id:null;
            }
        }
    }
    internal static string[] Externals{
        get{
            using(var key=Registry.CurrentUser.OpenSubKey(Settings)){
                return (key==null?null:key.GetValue("Keyboards") as string[]) ?? new string[0];
            }
        }
        set{
            using(var key=Registry.CurrentUser.CreateSubKey(Settings)){
                if(value.Length==0)key.DeleteValue("Keyboards",false);
                else key.SetValue("Keyboards",value,RegistryValueKind.MultiString);
            }
        }
    }
    internal static void AddExternal(string id){
        var list=new List<string>(Externals);
        if(!list.Exists(x=>Equal(x,id)))list.Add(id);
        Externals=list.ToArray();
    }
    internal static bool Keyboard(string id,bool requireStarted){
        if(!ValidId(id))return false;
        using(var key=Registry.LocalMachine.OpenSubKey(Devices+id)){
            if(key==null || !Supported(id,key.GetValue("Service") as string,key.GetValue("ClassGUID") as string))return false;
            if(!requireStarted)return true;
            if((Convert.ToInt32(key.GetValue("ConfigFlags",0))&1)!=0)return false;
        }
        uint node,status,problem;
        return CM_Locate_DevNodeW(out node,id,0)==0 &&
            CM_Get_DevNode_Status(out status,out problem,node,0)==0 && (status&8)!=0 && problem==0;
    }
    internal static string PrimaryId(string id){
        if(!ValidId(id))return null;
        using(var key=Registry.LocalMachine.OpenSubKey(Devices+id)){
            var ids=key==null?null:key.GetValue("HardwareID") as string[];
            return ids==null || ids.Length==0?null:ids[0];
        }
    }
    static string Container(string id){
        using(var key=Registry.LocalMachine.OpenSubKey(Devices+id))
            return key==null?null:key.GetValue("ContainerID") as string;
    }
    // Windows groups many unrelated built-in devices in the computer container.
    internal static bool Distinct(string a,string b,string first,string second){
        return ValidId(a) && ValidId(b) && !Equal(a,b) &&
            (String.IsNullOrEmpty(first) || Equal(first,SystemContainer) || !Equal(first,second));
    }
    internal static bool Backup(string laptop,string other){
        return ValidId(laptop) && Keyboard(other,true) &&
            Distinct(laptop,other,Container(laptop),Container(other));
    }
    internal static bool AnyReady(string laptop,string[] saved,Func<string,string,bool> connected){
        if(!ValidId(laptop))return false;
        foreach(var id in saved)
            if(ValidId(id) && !Equal(laptop,id) && connected(laptop,id))return true;
        return false;
    }
    internal static bool Ready(){
        return AnyReady(Target,Externals,Backup);
    }
}
