using Microsoft.Win32;
using System;
using System.Runtime.InteropServices;

internal static class Hardware
{
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    static extern uint CM_Locate_DevNodeW(out uint node,string id,uint flags);

    internal static bool Supported(string maker,string model)
    {
        return String.Equals(maker,"Acer",StringComparison.OrdinalIgnoreCase)
            && String.Equals(model,"Predator PH315-53",StringComparison.OrdinalIgnoreCase);
    }

    // The last part of the device path belongs to this Windows installation.
    // Resolve it locally. Never guess a device number or pick the first keyboard.
    internal static string Find()
    {
        using (var bios=Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS")){
            if(bios==null || !Supported(bios.GetValue("SystemManufacturer") as string,
                                       bios.GetValue("SystemProductName") as string))return null;
        }
        const string parent=@"ACPI\MSFT0001";
        string found=null;
        using(var k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\"+parent)){
            if(k==null)return null;
            foreach(string suffix in k.GetSubKeyNames()){
                string id=parent+@"\"+suffix;
                uint node;
                if(CM_Locate_DevNodeW(out node,id,0)!=0)continue;
                if(found!=null)return null;
                using(var dev=k.OpenSubKey(suffix)){
                    if(dev==null || !String.Equals(dev.GetValue("Service") as string,"i8042prt",StringComparison.OrdinalIgnoreCase)
                        || !String.Equals(dev.GetValue("ClassGUID") as string,"{4d36e96b-e325-11ce-bfc1-08002be10318}",StringComparison.OrdinalIgnoreCase))
                        return null;
                }
                found=id;
            }
        }
        return found;
    }
}
