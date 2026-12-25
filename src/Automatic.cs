using System;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

// One activation per stable connection. A manual restore wins until the next
// disconnect. All device checks and filtering use the same code as the hotkey.
internal sealed class Connection
{
    int good, missing;
    internal bool handled;
    internal void Reset(){good=0;missing=0;handled=false;}
    internal bool Sample(bool present,bool manualRunning)
    {
        if(!present){
            good=0;
            if(++missing>=3)Reset();
            return false;
        }
        missing=0;
        if(manualRunning) handled=true;
        if(handled || ++good<2)return false;
        handled=true;
        return true;
    }
}

internal static class Automatic
{
    const string Key=@"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Name="AcerKeyboardAutoSwitch";
    const string Title="Automatic Keyboard Switching";
    const string ExitEvent=@"Local\AcerAutoQuit-25DE1430";
    const string Toggle=@"Local\AcerKeyboardRestore-25DE1430";
    static string Command{get{return "\""+Application.ExecutablePath+"\" --watch";}}
    static volatile bool locked, sleeping, reset, quitting;
    static bool IsEnabled(){
        using(var k=Registry.CurrentUser.OpenSubKey(Key))
            return k!=null && string.Equals(k.GetValue(Name) as string,Command,StringComparison.OrdinalIgnoreCase);
    }
    static bool Running(string name,bool signal=false)
    {
        EventWaitHandle e;
        if(!EventWaitHandle.TryOpenExisting(name,out e))return false;
        using(e)if(signal)e.Set();
        return true;
    }
    static void Configure(bool enable)
    {
        using(var k=Registry.CurrentUser.CreateSubKey(Key)){
            var value=k.GetValue(Name);
            if(value!=null && !string.Equals(value as string,Command,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Another program already uses this sign-in entry.");
            if(enable)k.SetValue(Name,Command,RegistryValueKind.String);
            else k.DeleteValue(Name,false);
        }
        if(!enable)Running(ExitEvent,true);
        else if(!Running(ExitEvent)){
            var info=new ProcessStartInfo(Application.ExecutablePath,"--watch");
            info.WorkingDirectory=Application.StartupPath;
            info.UseShellExecute=false;
            info.CreateNoWindow=true;
            using(var p=Process.Start(info)){}
        }
    }
    static void Session(object sender,SessionSwitchEventArgs e)
    {
        switch(e.Reason){
            case SessionSwitchReason.SessionLock:
            case SessionSwitchReason.ConsoleDisconnect:
            case SessionSwitchReason.RemoteDisconnect:
                locked=true;break;
            case SessionSwitchReason.SessionUnlock:
            case SessionSwitchReason.ConsoleConnect:
            case SessionSwitchReason.RemoteConnect:
                locked=false;break;
            default:return;
        }
        reset=true; KeyboardSwitch.ReleaseAutomatic();
    }
    static void Power(object sender,PowerModeChangedEventArgs e)
    {
        if(e.Mode==PowerModes.StatusChange)return;
        sleeping=e.Mode==PowerModes.Suspend;
        reset=true; KeyboardSwitch.ReleaseAutomatic();
    }
    static void Quit(){quitting=true;KeyboardSwitch.ReleaseAutomatic();}
    static void Ending(object sender,SessionEndingEventArgs e){Quit();}
    static int Watch()
    {
        bool first;
        using(var stop=new EventWaitHandle(false,EventResetMode.ManualReset,ExitEvent,out first)){
            if(!first || !IsEnabled())return 0;
            var registration=ThreadPool.RegisterWaitForSingleObject(stop,delegate{Quit();},null,-1,true);
            SystemEvents.SessionSwitch+=Session;
            SystemEvents.PowerModeChanged+=Power;
            SystemEvents.SessionEnding+=Ending;
            try{
                var connection=new Connection();
                int retries=0;
                while(!quitting && !stop.WaitOne(450)){
                    Application.DoEvents();
                    if(reset){reset=false; connection.Reset();retries=0;}
                    if(locked || sleeping || quitting)continue;
                    try{
                        if(!KeyboardSwitch.Linked() || !Hardware.Keyboard(KeyboardSwitch.Target,true)){
                            connection.Reset();
                            retries=0;
                            continue;
                        }
                        bool ready=Hardware.Ready();
                        if(!ready)retries=0;
                        if(!connection.Sample(ready,Running(Toggle)))continue;
                        if(locked || sleeping || quitting || stop.WaitOne(0))continue;
                        int rc=KeyboardSwitch.AutoBlock();
                        if(rc==11 || rc==2){connection.Reset();retries=0;}
                        else if((rc==3 || rc==4 || rc==5) && ++retries<=4)connection.Reset();
                    }catch(Exception){
                        // Hold always restores input in its finally block.
                        // Avoid repeated filter attempts until a fresh connection.
                        connection.handled=true;
                    }
                }
            }finally{
                registration.Unregister(null);
                SystemEvents.SessionSwitch-=Session;
                SystemEvents.PowerModeChanged-=Power;
                SystemEvents.SessionEnding-=Ending;
            }
        }
        return 0;
    }
    [STAThread]public static int Main(string[] args)
    {
        var arg=args.Length==1?args[0]:"--settings";
        try{
            Application.EnableVisualStyles();
            if(arg=="--watch")return Watch();
            if(arg=="--status"){
                Console.WriteLine("Sign-in enabled={0}, monitor running={1}, external ready={2}, laptop filter installed={3}",
                    IsEnabled(),Running(ExitEvent),Hardware.Ready(),KeyboardSwitch.Linked());
                return 0;
            }
            if(arg=="--enable" || arg=="--disable"){Configure(arg=="--enable");return 0;}
            if(arg!="--settings")return 87;
            bool on=IsEnabled();
            var question=on?"Turn off automatic switching?\r\n\r\nThe laptop keyboard will be restored if it was switched off automatically. Ctrl + Alt + K will still work."
                :"Turn on automatic switching now and at sign-in?\r\n\r\nConnecting a saved keyboard turns the laptop keyboard off. Disconnecting the last one turns the laptop keyboard back on.";
            if(MessageBox.Show(question,Title,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes)
                Configure(!on);
            else if(on && !Running(ExitEvent))Configure(true);
            return 0;
        }catch(Exception ex){if(arg=="--settings")MessageBox.Show(ex.Message,Title);return 9;}
    }
}
