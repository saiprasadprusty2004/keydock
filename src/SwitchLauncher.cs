using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
[assembly: System.Reflection.AssemblyTitle("Laptop Keyboard Shortcut")]
class SwitchLauncher
{
    // Explorer can activate an existing shortcut target instead of launching it
    // again. The shortcut target must exit before the next hotkey press.
    [STAThread]
    static int Main(string[] args)
    {
        try{
            EventWaitHandle signal;
            if(EventWaitHandle.TryOpenExisting(@"Local\AcerKeyboardRestore-25DE1430",out signal)){
                using(signal)signal.Set();
                return 0;
            }
            var run=new ProcessStartInfo(Path.Combine(Application.StartupPath,"Laptop Keyboard Toggle.exe"),"--toggle");
            run.WorkingDirectory=Application.StartupPath;
            run.UseShellExecute=false;
            run.CreateNoWindow=true;
            using(var child=Process.Start(run)){}
            return 0;
        }catch(Exception ex){
            MessageBox.Show(ex.Message,"Laptop Keyboard Toggle");
            return 1;
        }
    }
}
