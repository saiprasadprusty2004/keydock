using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyVersion("3.0.0.0")]
internal static class Installer
{
    const string Title="Laptop Keyboard Switch";
    const string Self="LaptopKeyboardSwitch-Setup.exe";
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
            new[]{Path.Combine(menu,"Manage External Keyboards.lnk"),Self,"--keyboards",""},
            new[]{Path.Combine(menu,"Uninstall Laptop Keyboard Switch.lnk"),Self,"--remove",""}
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
        var temp=Path.Combine(Path.GetTempPath(),"LaptopSwitch-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try{
            WriteApp(temp);
            Shortcuts(temp,temp,temp,true);
            var driver=Path.Combine(temp,"keyboard.sys");
            Created.Add(driver);
            var zip=args.Length==2 ? File.ReadAllBytes(args[1]) : DriverPackage.Fetch();
            DriverPackage.Extract(zip,driver);
            Console.WriteLine("Verified app payload, five shortcut targets, archive, installer, driver and signature.");
            var ids=InputDevices.Present();
            Console.WriteLine("Mapped {0} active PS/2 or HID keyboard interfaces. No system changes.",ids.Count);
            foreach(string id in ids)
                if(String.IsNullOrEmpty(Hardware.PrimaryId(id)))throw new InvalidDataException("Missing hardware identifier.");
            return 0;
        }finally{Rollback(temp);}
    }
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern bool IsWow64Process2(IntPtr process,out ushort guest,out ushort native);
    static bool NativeX64(){
        ushort guest,native;
        try{
            return IsWow64Process2(new IntPtr(-1),out guest,out native) && native==0x8664;
        }catch(EntryPointNotFoundException){return false;}
    }
    static string Encode(string id){return Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(id));}
    static string Decode(string data){return System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(data));}
    static int Manage(){
        string laptop=Hardware.Target;
        if(!KeyboardSwitch.Linked())throw new InvalidOperationException("No version 3 installation was found.");
        using(var manager=new KeyboardManager(laptop))manager.ShowDialog();
        return 0;
    }
    static int Install(bool preview){
        if(!preview && (Setup.Existing() || Directory.Exists(Dir)))
            throw new InvalidOperationException("An installation or filter already exists. This version requires a clean install. See the README for upgrade instructions.");
        string laptop,other;
        using(var prompt=new Pairing(null)){
            if(prompt.ShowDialog()!=DialogResult.OK)return 1;
            laptop=prompt.Laptop;
            other=prompt.External;
        }
        string pair="Laptop to switch off: "+Hardware.PrimaryId(laptop)+"\r\nExternal to keep on: "+Hardware.PrimaryId(other);
        if(preview){
            MessageBox.Show(pair+"\r\n\r\nTwo keyboards detected. No installation or settings changes were made.",Title);
            return 0;
        }
        if(!InputDevices.PairValid(laptop,other))throw new InvalidOperationException("Reconnect both keyboards before running setup.");
        foreach(var link in Links(Menu,Desktop))
            if(File.Exists(link[0]))throw new IOException("A shortcut with this name already exists. "+link[0]);
        using(var key=Registry.CurrentUser.CreateSubKey(RunKey))
            if(key.GetValue(RunName)!=null)throw new InvalidOperationException("The automatic sign-in entry is already in use.");
        if(MessageBox.Show(pair+"\r\n\r\nContinue only if you pressed Space on the laptop FIRST and the external keyboard SECOND.\r\n\r\nInstall automatic switching at sign-in? Setup downloads Interception 1.0.1 and installs its signed filter on the first keyboard for all users. Use only for non-commercial purposes. Security software or anti-cheat may reject this driver.\r\n\r\nKeep the external keyboard connected. Restart Windows once after setup.",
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
            int code=Elevated("--attach "+Encode(laptop)+" "+Encode(other));
            attached=KeyboardSwitch.Linked() && Hardware.Equal(Hardware.Target,laptop);
            if(code!=0 || !attached)
                throw new InvalidOperationException("Setup could not confirm installation. Code "+code+". See the README for recovery instructions. Leave Windows security settings enabled.");
            Hardware.Externals=new[]{other};
            using(var key=Registry.CurrentUser.CreateSubKey(RunKey))
                key.SetValue(RunName,StartCommand,RegistryValueKind.String);
        }finally{
            if(!attached && !KeyboardSwitch.Linked())Rollback(Dir);
        }
        MessageBox.Show("Installed. Save your work and restart Windows once. After sign-in, connect your saved keyboard. Press Ctrl + Alt + K on it to switch manually.",Title);
        return 0;
    }
    static void Release(string name){
        EventWaitHandle signal;
        if(EventWaitHandle.TryOpenExisting(@"Local\Acer"+name+"-25DE1430",out signal))
            using(signal)signal.Set();
    }
    static int Uninstall(){
        if(!String.Equals(Application.ExecutablePath,Path.Combine(Dir,Self),StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Use Uninstall Laptop Keyboard Switch from the Start menu.");
        if(MessageBox.Show("Restore keyboard input and remove the keyboard filter, shortcuts and automatic switching? A restart is required after removal.",Title,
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
        Hardware.Externals=new string[0];
        foreach(string file in Payload)File.Delete(Path.Combine(Dir,file));
        File.Delete(Path.Combine(Dir,"keyboard.sys"));
        MessageBox.Show("Filter removed. Restart Windows to finish. Before reinstalling, remove the remaining setup file and empty folder at "+Dir+".",Title);
        return 0;
    }
    [STAThread]public static int Main(string[] args){
        string arg=args.Length>0?args[0]:"";
        bool privileged=arg=="--attach" || arg=="--detach";
        try{
            if(!NativeX64())throw new PlatformNotSupportedException("Setup requires Windows 10 version 1709 or later on an Intel or AMD x64 laptop.");
            if(privileged){
                if(!Admin())return 5;
                if(arg=="--detach")return Setup.Remove();
                if(args.Length!=3)return 87;
                return Setup.Install(Decode(args[1]),Decode(args[2]));
            }
            if(arg=="--verify")return Verify(args);
            Application.EnableVisualStyles();
            if(arg=="--identify")return Install(true);
            if(Admin())throw new InvalidOperationException("Run setup normally from your own account. Setup requests elevation only for the driver.");
            if(arg=="--keyboards")return Manage();
            if(arg=="--remove")return Uninstall();
            if(arg!="")return 87;
            return Install(false);
        }catch(Exception e){
            if(privileged)return 40000+Setup.stage;
            if(arg=="--verify")Console.Error.WriteLine(e.Message);
            else MessageBox.Show(e.Message,Title,MessageBoxButtons.OK,MessageBoxIcon.Error);
            return 10;
        }
    }
}
