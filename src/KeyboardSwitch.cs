// Built for the Acer Predator PH315-53. Blocks only the verified internal PS/2 keyboard during an active user session.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

#if AUTOMATIC
[assembly: AssemblyTitle("Automatic Keyboard Switching")]
[assembly: AssemblyProduct("Laptop Keyboard Toggle")]
[assembly: AssemblyVersion("2.2.0.0")]
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32 | DllImportSearchPath.AssemblyDirectory)]
#elif !SETUP
[assembly: AssemblyTitle("Laptop Keyboard Toggle")]
[assembly: AssemblyProduct("Laptop Keyboard Toggle")]
[assembly: AssemblyDescription("Switch the built-in Acer keyboard on or off")]
[assembly: AssemblyVersion("2.2.0.0")]
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32 | DllImportSearchPath.AssemblyDirectory)]
#endif

internal static class KeyboardSwitch
{
    internal static readonly string Target = Hardware.Find();
    const string AsusPrefix = @"HID\{00001812-0000-1000-8000-00805f9b34fb}_Dev_VID&020b05_PID&1aa0_";
    const string KeyboardClass = "{4d36e96b-e325-11ce-bfc1-08002be10318}";
    const string Caption = "Laptop Keyboard Toggle";
    const string Recovery = "To turn it back on, press Ctrl + Alt + K or double-click Laptop Keyboard Toggle on the desktop.";
    const string Disconnected = "Windows has not reconnected the ASUS KW100. Wake it or switch it to the paired Bluetooth channel, then press Ctrl + Alt + K on the ASUS.";
    const uint Started = 0x8, ProblemDisabled = 22, ProblemRestart = 14;
    const uint UI_Not_OK = 4, PresentHid = 0x101;

    [DllImport("cfgmgr32.dll", CharSet=CharSet.Unicode)]
    static extern uint CM_Locate_DevNodeW(out uint node, string id, uint flags);
    [DllImport("cfgmgr32.dll")]
    static extern uint CM_Get_DevNode_Status(out uint status, out uint problem, uint node, uint flags);
    [DllImport("cfgmgr32.dll", CharSet=CharSet.Unicode)]
    static extern uint CM_Get_Device_ID_List_SizeW(out uint size, string filter, uint flags);
    [DllImport("cfgmgr32.dll", CharSet=CharSet.Unicode)]
    static extern uint CM_Get_Device_ID_ListW(string filter, [Out] char[] buffer, uint size, uint flags);

    internal struct State
    {
        public uint Node, Status, Problem, Config;
        public bool On { get { return (Status & Started) != 0 && Problem == 0; } }
        public bool Off { get { return (Status & Started) == 0 && Problem == ProblemDisabled; } }
        public bool RequestedOff { get { return (Config & 1) != 0; } }
        public bool Restore { get { return RequestedOff || Problem == ProblemDisabled || Problem == ProblemRestart; } }
        public bool CanSwitchOff { get { return On && !Restore; } }
    }

    static bool Equal(string a, string b) { return String.Equals(a,b,StringComparison.OrdinalIgnoreCase); }

    static bool Read(string id, string service, out State s)
    {
        s = new State();
        if (String.IsNullOrEmpty(id) || CM_Locate_DevNodeW(out s.Node,id,0) != 0 ||
            CM_Get_DevNode_Status(out s.Status,out s.Problem,s.Node,0) != 0) return false;
        using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\" + id))
        {
            if (key == null || !Equal(key.GetValue("ClassGUID") as string,KeyboardClass) ||
                !Equal(key.GetValue("Service") as string,service)) return false;
            s.Config = Convert.ToUInt32(key.GetValue("ConfigFlags",0));
        }
        return true;
    }

    internal static State BuiltIn()
    {
        State s;
        if (!Read(Target,"i8042prt",out s))
            throw new InvalidOperationException("Windows could not verify the Acer PS/2 keyboard. Check its status in Device Manager under Keyboards.");
        return s;
    }

    // Check for a working Bluetooth keyboard of this model, including after re-pairing.
    // A mouse or USB receiver with an extra HID interface is insufficient.
    internal static bool AsusReady()
    {
        for (int attempt=0; attempt<3; attempt++)
        {
            uint size;
            if (CM_Get_Device_ID_List_SizeW(out size,"HID",PresentHid)!=0 || size<2) return false;
            char[] chars = new char[size];
            if (CM_Get_Device_ID_ListW("HID",chars,size,PresentHid)!=0) continue;
            foreach (string id in new string(chars).Split('\0'))
            {
                State ext;
                if (id.StartsWith(AsusPrefix,StringComparison.OrdinalIgnoreCase) &&
                    Read(id,"kbdhid",out ext) && ext.CanSwitchOff) return true;
            }
            break;
        }
        return false;
    }


    const string Library = "AcerFilter.dll";
    const string Signal = @"Local\AcerKeyboardRestore-25DE1430";
    const string Active = @"Local\AcerKeyboardIsOff-25DE1430";
    const string Missing = "The Acer keyboard filter is not active. After setup, restart Windows once. If the issue persists, open Uninstall Acer Keyboard Switch in Start.";
    [DllImport(Library,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr interception_create_context();
    [DllImport(Library,CallingConvention=CallingConvention.Cdecl)] static extern void interception_destroy_context(IntPtr context);
    [DllImport(Library,CallingConvention=CallingConvention.Cdecl)] static extern uint interception_get_hardware_id(IntPtr context,int device,[Out] byte[] buffer,uint length);
    [DllImport(Library,CallingConvention=CallingConvention.Cdecl)] static extern int interception_switch(IntPtr context,int device,ushort mask);
    [DllImport(Library,CallingConvention=CallingConvention.Cdecl)] static extern int interception_wait_with_timeout(IntPtr context,uint ms);
    [DllImport(Library,CallingConvention=CallingConvention.Cdecl)] static extern int interception_discard(IntPtr context,int device);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    static volatile bool finish;
    static void OnSession(object s,SessionSwitchEventArgs e) { finish=true; }
    static void OnPower(object s,PowerModeChangedEventArgs e) { if(e.Mode!=PowerModes.StatusChange)finish=true; }
    static void OnEnding(object s,SessionEndingEventArgs e) { finish=true; }
    static void Tell(string text) { MessageBox.Show(text,Caption,MessageBoxButtons.OK,MessageBoxIcon.Information); }
    internal static bool Linked()
    {
        using (var k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\"+Target)) {
            var u=k==null?null:k.GetValue("UpperFilters") as string[];
            return u!=null && u.Length==1 && Equal(u[0],"keyboard");
        }
    }
    internal static bool IsAcer(string list)
    {
        foreach (string id in list.Split('\0'))
            if(Equal(id,@"ACPI\VEN_MSFT&DEV_0001") || Equal(id,@"ACPI\MSFT0001") || Equal(id,"*MSFT0001")) return true;
        return false;
    }
    static int FindAcer(IntPtr ctx)
    {
        int match=0;
        for(int n=1;n<=10;n++){
            byte[] buf=new byte[4096];
            uint used=interception_get_hardware_id(ctx,n,buf,(uint)buf.Length);
            if(used>buf.Length || (used%2)!=0) return 0;
            if(used==0) continue;
            if(!IsAcer(Encoding.Unicode.GetString(buf,0,(int)used)) || match!=0) return 0;
            match=n;
        }
        return match;
    }
    static bool Released()
    {
        for(int attempt=0;attempt<80;attempt++){
            if(GetAsyncKeyState(0x11)>=0 && GetAsyncKeyState(0x12)>=0 && GetAsyncKeyState(0x4b)>=0) return true;
            Thread.Sleep(25);
        }
        return false;
    }
    internal static void ReleaseAutomatic(){finish=true;}
    internal static int AutoBlock()
    {
        finish=false;
        bool fresh;
        using(var stop=new EventWaitHandle(false,EventResetMode.ManualReset,Signal,out fresh)){
            if(!fresh)return 12;
            return Hold(stop,true);
        }
    }
    static int Hold(EventWaitHandle stop,bool automatic=false)
    {
        if(!AsusReady()){
            if(automatic)return 2;
            using (var wake=new NotifyIcon()){
                wake.Icon=System.Drawing.SystemIcons.Information;
                wake.Text="Waiting for ASUS KW100";
                wake.Visible=true;
                wake.ShowBalloonTip(3000,"Wake your ASUS KW100","Tap Shift on the ASUS within 15 seconds. Press Ctrl + Alt + K again to cancel.",ToolTipIcon.Info);
                var waiting=Stopwatch.StartNew();
                while(!AsusReady() && waiting.ElapsedMilliseconds<15000){
                    if(stop.WaitOne(200))return 0;
                    Application.DoEvents();
                }
                wake.Visible=false;
            }
            if(!AsusReady()){Tell(Disconnected);return 2;}
        }
        if(!Linked() || !BuiltIn().CanSwitchOff){if(!automatic)Tell(Missing);return 3;}
        if(!Released()){if(!automatic)Tell("Release Ctrl, Alt and K, then try again.");return 4;}
        IntPtr ctx=interception_create_context();
        if(ctx==IntPtr.Zero){if(!automatic)Tell(Missing);return 5;}
        bool activated=false;
        int device=0;
        using(var active=new EventWaitHandle(false,EventResetMode.ManualReset,Active))
        using(var tray=new NotifyIcon()){
            try{
                device=FindAcer(ctx);
                if(device==0) throw new InvalidOperationException(Missing);
                tray.Icon=System.Drawing.SystemIcons.Information;
                tray.Text="Laptop keyboard off - click to enable";
                tray.MouseClick+=delegate {finish=true;};
                SystemEvents.SessionSwitch+=OnSession;
                SystemEvents.PowerModeChanged+=OnPower;
                SystemEvents.SessionEnding+=OnEnding;
                if(stop.WaitOne(0) || finish) return 0;
                if(!AsusReady()) return 2;
                if(interception_switch(ctx,device,0xffff)!=1) throw new InvalidOperationException("Windows rejected the Acer keyboard filter command. The ASUS was unaffected.");
                activated=true;
                active.Set();
                tray.Visible=true;
                tray.ShowBalloonTip(1600,"Laptop keyboard off","Press Ctrl + Alt + K on the ASUS to turn it on.",ToolTipIcon.Info);
                Stopwatch check=Stopwatch.StartNew();
                int misses=0;
                while(!finish && !stop.WaitOne(0)){
                    int id=interception_wait_with_timeout(ctx,60);
                    if(id!=0 && (id!=device || interception_discard(ctx,id)==0)) break;
                    Application.DoEvents();
                    if(check.ElapsedMilliseconds>=700){
                        misses=AsusReady()?0:misses+1;
                        if(misses>=3 && automatic)return 11;
                        if(misses>=3 || !BuiltIn().CanSwitchOff)break;
                        check.Restart();
                    }
                }
            }
            finally{
                try { if(device>0 && interception_switch(ctx,device,0)!=1) interception_switch(ctx,device,0); }
                finally{ interception_destroy_context(ctx); active.Reset(); }
                tray.Visible=false;
                SystemEvents.SessionSwitch-=OnSession;
                SystemEvents.PowerModeChanged-=OnPower;
                SystemEvents.SessionEnding-=OnEnding;
            }
            if(activated && !automatic) System.Media.SystemSounds.Asterisk.Play();
        }
        return 0;
    }
    static int Check()
    {
        bool ready=BuiltIn().CanSwitchOff;
        bool linked=Linked();
        bool asus=AsusReady();
        Console.WriteLine("Acer running={0}; ASUS ready={1}; device filter registered={2}",ready,asus,linked);
        EventWaitHandle active;
        if(EventWaitHandle.TryOpenExisting(Active,out active)){
            using(active)if(active.WaitOne(0)){Console.WriteLine("Acer input is currently blocked.");return 0;}
        }
        IntPtr ctx=interception_create_context();
        if(ctx==IntPtr.Zero){Console.WriteLine("Driver interface is not loaded.");return 5;}
        try{
            int device=FindAcer(ctx);
            Console.WriteLine("Matched Acer device slot={0}",device);
            return ready && linked && device>0 ? 0 : 6;
        }finally{interception_destroy_context(ctx);}
    }
    [STAThread] static int Main(string[] args)
    {
        string arg=args.Length==0?"--toggle":args[0];
        try{
            if(arg=="--check")return Check();
            if(arg!="--toggle" && arg!="--enable")return 87;
            Application.EnableVisualStyles();
            bool fresh;
            using(var stop=new EventWaitHandle(false,EventResetMode.ManualReset,Signal,out fresh)){
                if(!fresh){stop.Set(); return 0;}
                if(arg=="--enable"){
                    Tell(BuiltIn().CanSwitchOff?"The laptop keyboard is already on.":Missing);
                    return 0;
                }
                return Hold(stop);
            }
        } catch(Exception ex) {
            if(arg=="--check")Console.WriteLine(ex.ToString());else Tell(ex.Message);
            return 10;
        }
    }
}
