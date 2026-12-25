using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyVersion("2.2.0.0")]
internal static class Installer
{
    const string Title="Acer Keyboard Switch";
    const string Self="AcerKeyboardSwitch-Setup.exe";
    const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunName="AcerKeyboardAutoSwitch";
    const string Auto="Automatic Keyboard Switching.exe";
    const string Toggle="Laptop Keyboard Toggle.exe";
    const string Launcher="Laptop Keyboard Shortcut.exe";
    static readonly string[] Payload={Auto,Toggle,Launcher,"AcerFilter.dll","README.md","THIRD-PARTY.md","GPL-3.0.txt","LGPL-3.0.txt"};
    static readonly string Dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Programs\Laptop Keyboard Toggle");
    static readonly string Menu=Environment.GetFolderPath(Environment.SpecialFolder.Programs);
    static readonly string Desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    static readonly string StartCommand="\""+Path.Combine(Dir,Auto)+"\" --watch";
    static readonly List<string> Created=new List<string>();
    static string[][] Links(string menu,string desktop){
        return new string[][]{
            new[]{Path.Combine(desktop,"Laptop Keyboard Toggle.lnk"),Launcher,"","CTRL+ALT+K"},
            new[]{Path.Combine(menu,"Enable Laptop Keyboard.lnk"),Toggle,"--enable",""},
            new[]{Path.Combine(menu,"Automatic Keyboard Switching.lnk"),Auto,"--settings",""},
            new[]{Path.Combine(menu,"Uninstall Acer Keyboard Switch.lnk"),Self,"--remove",""}
        };
    }
    static bool Admin(){
        using(var id=WindowsIdentity.GetCurrent())
            return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
    }
    static int Elevated(string verb){
        var start=new ProcessStartInfo(Path.Combine(Dir,Self),verb){
            WorkingDirectory=Environment.SystemDirectory,UseShellExecute=true,Verb="runas"
        };
        using(var p=Process.Start(start)){p.WaitForExit();return p.ExitCode;}
    }
    static void WriteApp(string dir){
        foreach(string file in Payload){
            string dest=Path.Combine(dir,file);
            using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream(file)){
                if(src==null || src.Length==0)throw new InvalidDataException("Missing installer resource "+file);
                using(var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write)){
                    Created.Add(dest); src.CopyTo(output);
                }
            }
        }
        var setup=Path.Combine(dir,Self);
        File.Copy(Application.ExecutablePath,setup,false);
        Created.Add(setup);
    }
    static void Shortcuts(string dir,string menu,string desktop,bool test){
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        foreach(var link in Links(menu,desktop)){
            string file=link[0];
            if(File.Exists(file))throw new IOException("Shortcut already exists. "+file);
            dynamic shortcut=shell.CreateShortcut(file);
            shortcut.TargetPath=Path.Combine(dir,link[1]);
            shortcut.WorkingDirectory=dir;
            shortcut.Arguments=link[2];
            shortcut.IconLocation=Path.Combine(Environment.SystemDirectory,"osk.exe")+",0";
            if(link[3]!="" && !test)shortcut.Hotkey=link[3];
            shortcut.Save();
            Created.Add(file);
            dynamic saved=shell.CreateShortcut(file);
            if(!String.Equals((string)saved.TargetPath,Path.Combine(dir,link[1]),StringComparison.OrdinalIgnoreCase)
               || (string)saved.Arguments!=link[2])throw new IOException("Shortcut verification failed.");
            if(!test && link[3]!="" && String.IsNullOrEmpty((string)saved.Hotkey))throw new IOException("Could not assign Ctrl + Alt + K.");
        }
    }
    static void Rollback(string dir){
        foreach(string path in Created)try{File.Delete(path);}catch(IOException){}
        try{Directory.Delete(dir,false);}catch(IOException){}
    }
    static int Verify(string[] args){
        var temp=Path.Combine(Path.GetTempPath(),"AcerSwitch-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try{
            WriteApp(temp);
            Shortcuts(temp,temp,temp,true);
            var driver=Path.Combine(temp,"keyboard.sys");
            Created.Add(driver);
            var zip=args.Length==2 ? File.ReadAllBytes(args[1]) : DriverPackage.Fetch();
            DriverPackage.Extract(zip,driver);
            Console.WriteLine("Verified app payload, four shortcut targets, archive, installer, driver and signature.");
            Console.WriteLine("Compatible Acer keyboard: "+Setup.Scope()+". ASUS connected: "+KeyboardSwitch.AsusReady()+".");
            return 0;
        }finally{Rollback(temp);}
    }
    static int Install(){
        if(!Setup.Scope() || !KeyboardSwitch.BuiltIn().CanSwitchOff)
            throw new InvalidOperationException("This build requires an Acer Predator PH315-53 with one working ACPI MSFT0001 PS/2 keyboard.");
        if(KeyboardSwitch.Linked() || Directory.Exists(Dir))
            throw new InvalidOperationException("An installation or filter already exists. Leave a working installation in place. This installer only supports a clean install.");
        if(!KeyboardSwitch.AsusReady())throw new InvalidOperationException("Pair the ASUS KW100 over Bluetooth, wake it and test typing before running setup.");
        foreach(var link in Links(Menu,Desktop))
            if(File.Exists(link[0]))throw new IOException("A shortcut with this name already exists. "+link[0]);
        using(var key=Registry.CurrentUser.CreateSubKey(RunKey))
            if(key.GetValue(RunName)!=null)throw new InvalidOperationException("The automatic sign-in entry is already in use.");
        if(MessageBox.Show("Install Acer Keyboard Switch for this account and start automatic switching at sign-in?\r\n\r\nSetup downloads Interception 1.0.1 from GitHub and installs its signed keyboard filter only on the Acer PS/2 keyboard. This affects every user of the laptop. Use only for non-commercial purposes. Security software or anti-cheat may reject this driver.\r\n\r\nKeep the ASUS connected. You will need to restart Windows once. Setup will not restart it for you.",
            Title,MessageBoxButtons.OKCancel,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return 1;
        byte[] zip=DriverPackage.Fetch();
        Directory.CreateDirectory(Dir);
        bool attached=false;
        string driver=Path.Combine(Dir,"keyboard.sys");
        try{
            WriteApp(Dir);
            Created.Add(driver);
            DriverPackage.Extract(zip,driver);
            Shortcuts(Dir,Menu,Desktop,false);
            int code=Elevated("--attach");
            attached=KeyboardSwitch.Linked();
            if(code!=0 || !attached)
                throw new InvalidOperationException("Setup could not confirm installation. Code "+code+". See the README for recovery instructions. Leave Windows security settings enabled.");
            using(var key=Registry.CurrentUser.CreateSubKey(RunKey))
                key.SetValue(RunName,StartCommand,RegistryValueKind.String);
        }finally{
            if(!attached && !KeyboardSwitch.Linked())Rollback(Dir);
        }
        MessageBox.Show("Installed. Save your work and restart Windows once. After sign-in, connect the ASUS KW100. Press Ctrl + Alt + K on it to switch manually.",Title);
        return 0;
    }
    static void Release(string name){
        EventWaitHandle signal;
        if(EventWaitHandle.TryOpenExisting(@"Local\Acer"+name+"-25DE1430",out signal))
            using(signal)signal.Set();
    }
    static int Uninstall(){
        if(!String.Equals(Application.ExecutablePath,Path.Combine(Dir,Self),StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Use Uninstall Acer Keyboard Switch from the Start menu.");
        if(MessageBox.Show("Restore keyboard input and remove the Acer driver, shortcuts and automatic switching? A restart is required after removal.",Title,
            MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return 1;
        Release("AutoQuit");Release("KeyboardRestore");
        Thread.Sleep(700);
        int code=Elevated("--detach");
        if(code!=0)throw new InvalidOperationException("Removal failed with code "+code+". Keep the setup files and check the README.");
        using(var key=Registry.CurrentUser.CreateSubKey(RunKey))
            if((string)key.GetValue(RunName)==StartCommand)key.DeleteValue(RunName,false);
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        foreach(var link in Links(Menu,Desktop)){
            if(File.Exists(link[0]) && String.Equals((string)shell.CreateShortcut(link[0]).TargetPath,Path.Combine(Dir,link[1]),StringComparison.OrdinalIgnoreCase))
                File.Delete(link[0]);
        }
        foreach(string file in Payload)File.Delete(Path.Combine(Dir,file));
        File.Delete(Path.Combine(Dir,"keyboard.sys"));
        MessageBox.Show("Filter removed. Restart Windows to finish. You can then delete the remaining installer in "+Dir+".",Title);
        return 0;
    }
    [STAThread]public static int Main(string[] args){
        string arg=args.Length>0?args[0]:"";
        bool privileged=arg=="--attach" || arg=="--detach";
        try{
            if(privileged){
                if(!Admin())return 5;
                return arg=="--attach"?Setup.Install():Setup.Remove();
            }
            if(arg=="--verify")return Verify(args);
            if(Admin())throw new InvalidOperationException("Run setup normally from your own account. Setup requests elevation only for the driver.");
            if(arg=="--remove")return Uninstall();
            if(arg!="")return 87;
            return Install();
        }catch(Exception e){
            if(privileged)return 40000+Setup.stage;
            if(arg=="--verify")Console.Error.WriteLine(e.Message);
            else MessageBox.Show(e.Message,Title,MessageBoxButtons.OK,MessageBoxIcon.Error);
            return 10;
        }
    }
}
