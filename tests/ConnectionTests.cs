using System;
class ConnectionTests
{
    static int n;
    static void Verify(bool actual,bool expected){ n++; if (actual!=expected) throw new Exception("Step "+n); }
    static void Main(){
        Verify(Hardware.Supported("Acer","Predator PH315-53"),true);
        Verify(Hardware.Supported("Other","Predator PH315-53"),false);
        Verify(Hardware.Supported("Acer","Predator PH315-54"),false);
        Verify(Hardware.Supported(null,null),false);
        Verify(KeyboardSwitch.IsAcer(@"ACPI\VEN_MSFT&DEV_0001"),true);
        Verify(KeyboardSwitch.IsAcer(@"ACPI\MSFT0001"),true);
        Verify(KeyboardSwitch.IsAcer(@"HID\ASUS"),false);
        Verify(KeyboardSwitch.IsAcer(@"ACPI\MSFT00010"),false);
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
        Console.WriteLine("PASSED {0} checks for initial presence, override, short dropout, reconnect, active manual filter and session reset.",n);
    }
}
