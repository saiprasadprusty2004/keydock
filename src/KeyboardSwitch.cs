using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

#if AUTOMATIC
[assembly: AssemblyTitle("Automatic Keyboard Switching")]
[assembly: AssemblyProduct("Laptop Keyboard Toggle")]
[assembly: AssemblyVersion("3.0.0.0")]
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32 | DllImportSearchPath.AssemblyDirectory)]
#elif !SETUP
[assembly: AssemblyTitle("Laptop Keyboard Toggle")]
[assembly: AssemblyProduct("Laptop Keyboard Toggle")]
[assembly: AssemblyDescription("Switch the built-in keyboard on or off")]
[assembly: AssemblyVersion("3.0.0.0")]
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32 | DllImportSearchPath.AssemblyDirectory)]
#endif

internal static class KeyboardSwitch
{
    internal static string Target { get { return Hardware.Target; } }
    const string Caption = "Laptop Keyboard Toggle";
    const string Disconnected = "Connect a saved external keyboard or add one in Manage External Keyboards in Start.";
    const string Library = "AcerFilter.dll";
    const string Signal = @"Local\AcerKeyboardRestore-25DE1430";
    const string Active = @"Local\AcerKeyboardIsOff-25DE1430";
    const string Missing = "The keyboard filter is not active. After setup, restart Windows once. If the issue persists, open Uninstall Laptop Keyboard Switch in Start.";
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
        string laptop=Target;
        if(!Hardware.Keyboard(laptop,false))return false;
        using (var k=Registry.LocalMachine.OpenSubKey(Hardware.Devices+laptop)) {
            var u=k==null?null:k.GetValue("UpperFilters") as string[];
            return u!=null && u.Length==1 && Hardware.Equal(u[0],"keyboard");
        }
    }
    internal static bool Specific(string id){
        return !String.IsNullOrEmpty(id) && id.IndexOf('\\')>0;
    }
    internal static bool Matches(string list,string expected)
    {
        if(!Specific(expected))return false;
        foreach(string entry in list.Split('\0'))if(Hardware.Equal(entry,expected))return true;
        return false;
    }
    internal static int OnlyMatch(string[] slots,string expected)
    {
        int match=0;
        for(int n=0;n<slots.Length;n++){
            if(String.IsNullOrEmpty(slots[n]))continue;
            if(match!=0 || !Matches(slots[n],expected))return 0;
            match=n+1;
        }
        return match;
    }
    static int FindTarget(IntPtr ctx)
    {
        string[] slots=new string[10];
        for(int n=1;n<=slots.Length;n++){
            byte[] buf=new byte[4096];
            uint used=interception_get_hardware_id(ctx,n,buf,(uint)buf.Length);
            if(used>buf.Length || (used%2)!=0) return 0;
            if(used==0) continue;
            slots[n-1]=Encoding.Unicode.GetString(buf,0,(int)used);
        }
        return OnlyMatch(slots,Hardware.PrimaryId(Target));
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
        if(!Hardware.Ready()){
            if(automatic)return 2;
            using (var wake=new NotifyIcon()){
                wake.Icon=System.Drawing.SystemIcons.Information;
                wake.Text="Waiting for external keyboard";
                wake.Visible=true;
                wake.ShowBalloonTip(3000,"Wake your external keyboard","Tap Shift on the external keyboard within 15 seconds. Press Ctrl + Alt + K again to cancel.",ToolTipIcon.Info);
                var waiting=Stopwatch.StartNew();
                while(!Hardware.Ready() && waiting.ElapsedMilliseconds<15000){
                    if(stop.WaitOne(200))return 0;
                    Application.DoEvents();
                }
                wake.Visible=false;
            }
            if(!Hardware.Ready()){Tell(Disconnected);return 2;}
        }
        if(!Linked() || !Hardware.Keyboard(Target,true)){if(!automatic)Tell(Missing);return 3;}
        if(!Released()){if(!automatic)Tell("Release Ctrl, Alt and K, then try again.");return 4;}
        IntPtr ctx=interception_create_context();
        if(ctx==IntPtr.Zero){if(!automatic)Tell(Missing);return 5;}
        bool activated=false;
        int device=0;
        using(var active=new EventWaitHandle(false,EventResetMode.ManualReset,Active))
        using(var tray=new NotifyIcon()){
            try{
                device=FindTarget(ctx);
                if(device==0) throw new InvalidOperationException(Missing);
                tray.Icon=System.Drawing.SystemIcons.Information;
                tray.Text="Laptop keyboard off - click to enable";
                tray.MouseClick+=delegate {finish=true;};
                SystemEvents.SessionSwitch+=OnSession;
                SystemEvents.PowerModeChanged+=OnPower;
                SystemEvents.SessionEnding+=OnEnding;
                if(stop.WaitOne(0) || finish) return 0;
                if(!Hardware.Ready() || !Linked() || !Hardware.Keyboard(Target,true)) return 2;
                if(interception_switch(ctx,device,0xffff)!=1) throw new InvalidOperationException("Windows rejected the keyboard filter command. The external keyboard was unaffected.");
                activated=true;
                active.Set();
                tray.Visible=true;
                tray.ShowBalloonTip(1600,"Laptop keyboard off","Press Ctrl + Alt + K on the external keyboard to turn it on.",ToolTipIcon.Info);
                Stopwatch check=Stopwatch.StartNew();
                int misses=0;
                while(!finish && !stop.WaitOne(0)){
                    int id=interception_wait_with_timeout(ctx,60);
                    if(id!=0 && (id!=device || interception_discard(ctx,id)==0)) break;
                    Application.DoEvents();
                    if(check.ElapsedMilliseconds>=700){
                        misses=Hardware.Ready()?0:misses+1;
                        if(misses>=3 && automatic)return 11;
                        if(misses>=3 || !Linked() || !Hardware.Keyboard(Target,true))break;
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
        bool ready=Hardware.Keyboard(Target,true);
        bool linked=Linked();
        bool external=Hardware.Ready();
        Console.WriteLine("Laptop running={0}; external ready={1}; device filter registered={2}",ready,external,linked);
        EventWaitHandle active;
        if(EventWaitHandle.TryOpenExisting(Active,out active)){
            using(active)if(active.WaitOne(0)){Console.WriteLine("Laptop input is currently blocked.");return 0;}
        }
        if(!ready || !linked)return 6;
        IntPtr ctx=interception_create_context();
        if(ctx==IntPtr.Zero){Console.WriteLine("Driver interface is not loaded.");return 5;}
        try{
            int device=FindTarget(ctx);
            Console.WriteLine("Matched laptop device slot={0}",device);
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
                    Tell(Hardware.Keyboard(Target,true)?"The laptop keyboard is already on.":Missing);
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
