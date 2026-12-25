using System;
class ConnectionTests
{
    static int n;
    static void Verify(bool actual,bool expected){ n++; if (actual!=expected) throw new Exception("Step "+n); }
    static void Main(){
        const string cls="{4d36e96b-e325-11ce-bfc1-08002be10318}";
        const string laptop=@"ACPI\PNP0303\1";
        const string usb=@"HID\VID_0011&PID_AB12&MI_00\8&1&0&0000";
        const string second=@"HID\VID_0011&PID_AB12&MI_00\8&2&0&0000";
        Verify(Hardware.Supported(laptop,"i8042prt",cls),true);
        Verify(Hardware.Supported(usb,"kbdhid",cls),true);
        Verify(Hardware.Supported(@"HID\I2C0001&COL01\1","KBDHID",cls),true);
        Verify(Hardware.Supported(@"HID\{00001812-0000-1000-8000-00805f9b34fb}_Dev_VID&1234\1","kbdhid",cls),true);
        Verify(Hardware.Supported(@"HID\{00001124-0000-1000-8000-00805f9b34fb}_VID&1234\1","kbdhid",cls),true);
        Verify(Hardware.Supported(null,"kbdhid",cls),false);
        Verify(Hardware.Supported(@"ROOT\RDP_KBD\1","kbdhid",cls),false);
        Verify(Hardware.Supported(@"HID\..\1","kbdhid",cls),false);
        Verify(Hardware.Supported(@"HID\ID\1\UpperFilters","kbdhid",cls),false);
        Verify(Hardware.Supported(usb,"mouhid",cls),false);
        Verify(Hardware.Supported(usb,"kbdhid","mouse"),false);
        Verify(Hardware.Distinct(laptop,laptop.ToLowerInvariant(),null,null),false);
        Verify(Hardware.Distinct(usb,second,"same","SAME"),false);
        Verify(Hardware.Distinct(usb,second,"first","second"),true);
        Verify(Hardware.Distinct(laptop,usb,null,null),true);
        Verify(KeyboardSwitch.Matches("ACPI\\PNP0303\0*PNP0303\0","acpi\\pnp0303"),true);
        Verify(KeyboardSwitch.Matches("HID\\ABC\0HID_DEVICE\0","HID\\ABC"),true);
        Verify(KeyboardSwitch.Matches("HID\\ABCD\0","HID\\ABC"),false);
        Verify(KeyboardSwitch.Matches("HID_DEVICE\0","HID_DEVICE"),false);
        Verify(KeyboardSwitch.Matches("",null),false);
        const string model=@"HID\VID_0011&PID_AB12&MI_00";
        Verify(KeyboardSwitch.OnlyMatch(new[]{null,model,null},model)==2,true);
        Verify(KeyboardSwitch.OnlyMatch(new[]{model,model},model)==0,true);
        Verify(KeyboardSwitch.OnlyMatch(new[]{model,"unrelated"},model)==0,true);
        Verify(KeyboardSwitch.OnlyMatch(new string[10],model)==0,true);
        Verify(Hardware.AnyReady(laptop,new[]{usb,second},(a,b)=>b==second),true);
        Verify(Hardware.AnyReady(laptop,new[]{usb,second},(a,b)=>b==usb),true);
        Verify(Hardware.AnyReady(laptop,new[]{usb,second},(a,b)=>false),false);
        Verify(Hardware.AnyReady(laptop,new[]{laptop},(a,b)=>true),false);
        Verify(Hardware.AnyReady(laptop,new string[0],(a,b)=>true),false);
        Verify(Hardware.AnyReady(null,new[]{usb},(a,b)=>true),false);
        Verify(Hardware.AnyReady(laptop,new[]{"invalid"},(a,b)=>true),false);
        foreach(int header in new[]{16,24}){
            byte[] data=new byte[header+16];
            data[0]=1;data[header+6]=32;
            Verify(Pairing.SpaceUp(data,header),false);
            data[header+2]=1;
            Verify(Pairing.SpaceUp(data,header),true);
            data[header+6]=65;
            Verify(Pairing.SpaceUp(data,header),false);
            data[0]=0;data[header+6]=32;
            Verify(Pairing.SpaceUp(data,header),false);
        }
        var c=new Connection();
        Verify(c.Sample(false,false),false);
        Verify(c.Sample(true,false),false);
        Verify(c.Sample(true,false),true);
        for(int i=0;i<100;i++) Verify(c.Sample(true,false),false);
        Verify(c.Sample(false,false),false);
        Verify(c.Sample(false,false),false);
        Verify(c.Sample(true,false),false);
        Verify(c.Sample(true,false),false);
        for(int i=0;i<3;i++) Verify(c.Sample(false,false),false);
        Verify(c.Sample(true,false),false);
        Verify(c.Sample(true,false),true);
        c.Reset();
        Verify(c.Sample(true,true),false);
        Verify(c.Sample(true,false),false);
        Verify(c.Sample(true,false),false);
        c.Reset();
        Verify(c.Sample(true,false),false);
        Verify(c.Sample(true,false),true);
        Console.WriteLine("PASSED {0} checks for hardware selection, Space detection, initial presence, override, short dropout, reconnect, active manual filter and session reset.",n);
    }
}
