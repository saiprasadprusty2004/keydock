using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

internal static class InputDevices
{
    [StructLayout(LayoutKind.Sequential)]
    struct Device { public IntPtr Handle; public uint Type; }
    [StructLayout(LayoutKind.Sequential)]
    struct Property { public Guid Format; public uint Number; }
    [DllImport("user32.dll")]
    static extern uint GetRawInputDeviceList([Out] Device[] devices,ref uint count,uint size);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern uint GetRawInputDeviceInfoW(IntPtr device,uint command,StringBuilder data,ref uint chars);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    static extern uint CM_Get_Device_Interface_PropertyW(string path,ref Property property,out uint type,
        [Out] byte[] buffer,ref uint bytes,uint flags);

    internal static string Resolve(IntPtr device){
        if(device==IntPtr.Zero)return null;
        uint chars=2048;
        var path=new StringBuilder((int)chars);
        if(GetRawInputDeviceInfoW(device,0x20000007,path,ref chars)==UInt32.MaxValue)return null;
        // DEVPKEY_Device_InstanceId. Ask Windows for the exact devnode behind this interface.
        var key=new Property{Format=new Guid("78c34fc8-104a-4aca-9ea4-524d52996e57"),Number=256};
        byte[] data=new byte[512];
        uint bytes=(uint)data.Length,type;
        if(CM_Get_Device_Interface_PropertyW(path.ToString(),ref key,out type,data,ref bytes,0)!=0 ||
            type!=18 || bytes<4 || bytes>data.Length || bytes%2!=0)return null;
        string id=Encoding.Unicode.GetString(data,0,(int)bytes).TrimEnd('\0');
        return Hardware.Keyboard(id,true)?id:null;
    }
    internal static List<string> Present(){
        var ids=new List<string>();
        uint size=(uint)Marshal.SizeOf(typeof(Device)),count=0;
        if(GetRawInputDeviceList(null,ref count,size)!=0 || count==0)return ids;
        var devices=new Device[count];
        uint read=GetRawInputDeviceList(devices,ref count,size);
        if(read>devices.Length)return ids;
        for(int i=0;i<read;i++){
            if(devices[i].Type!=1)continue;
            string id=Resolve(devices[i].Handle);
            if(id!=null && !ids.Exists(x=>Hardware.Equal(x,id)))ids.Add(id);
        }
        return ids;
    }
    internal static bool PairValid(string laptop,string other){
        if(!Hardware.Keyboard(laptop,true) || !Hardware.Backup(laptop,other))return false;
        string primary=Hardware.PrimaryId(laptop);
        if(!KeyboardSwitch.Specific(primary))return false;
        var devices=Present();
        return devices.Exists(x=>Hardware.Equal(x,laptop)) && devices.Exists(x=>Hardware.Equal(x,other));
    }
}

internal sealed class Pairing : Form
{
    [StructLayout(LayoutKind.Sequential)]
    struct Usage { public ushort Page,Id; public uint Flags; public IntPtr Window; }
    [DllImport("user32.dll")]
    static extern bool RegisterRawInputDevices(Usage[] devices,uint count,uint size);
    [DllImport("user32.dll")]
    static extern uint GetRawInputData(IntPtr input,uint command,[Out] byte[] buffer,ref uint bytes,uint header);

    readonly Label step=new Label(),instruction=new Label(),status=new Label();
    internal string Laptop,External;
    internal Pairing(string laptop){
        Laptop=laptop;
        Text="Laptop Keyboard Switch";
        StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=MinimizeBox=false;
        BackColor=Color.White;
        AutoScaleMode=AutoScaleMode.Dpi;
        AutoScaleDimensions=new SizeF(96,96);
        ClientSize=new Size(534,270);
        Label[] labels={step,instruction,status};
        int[] tops={26,61,141}, heights={26,74,98}, sizes={10,17,11};
        for(int i=0;i<labels.Length;i++){
            var label=labels[i];
            label.SetBounds(28,tops[i],478,heights[i]);
            label.ForeColor=i==0?Color.FromArgb(22,89,177):Color.FromArgb(31,45,69);
            label.Font=new Font("Segoe UI",sizes[i],i==0?FontStyle.Bold:FontStyle.Regular);
            label.UseMnemonic=false;
            Controls.Add(label);
        }
        step.Text=laptop==null?"STEP 1 OF 2    /    LAPTOP":"ADD EXTERNAL KEYBOARD";
        instruction.Text="Tap Space on the "+(laptop==null?"built-in laptop":"external")+" keyboard.";
        status.Text="Click this window first. Only Space is used to identify the keyboard. Close the window or press Esc to cancel.";
    }
    protected override void OnShown(EventArgs e){
        base.OnShown(e);
        var usage=new Usage{Page=1,Id=6,Window=Handle};
        if(!RegisterRawInputDevices(new[]{usage},1,(uint)Marshal.SizeOf(typeof(Usage)))){
            MessageBox.Show("Windows could not identify keyboard input. Setup stopped.",Text);
            Close();
        }else Activate();
    }
    protected override void OnFormClosed(FormClosedEventArgs e){
        var remove=new Usage{Page=1,Id=6,Flags=1};
        RegisterRawInputDevices(new[]{remove},1,(uint)Marshal.SizeOf(typeof(Usage)));
        base.OnFormClosed(e);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(key==Keys.Escape){Close();return true;}
        return base.ProcessCmdKey(ref msg,key);
    }
    internal static bool SpaceUp(byte[] data,int header){
        return data.Length==header+16 && BitConverter.ToUInt32(data,0)==1 &&
            (BitConverter.ToUInt16(data,header+2)&1)!=0 && BitConverter.ToUInt16(data,header+6)==32;
    }
    void ReadSpace(IntPtr input){
        int header=IntPtr.Size==8?24:16;
        uint bytes=(uint)header+16;
        byte[] data=new byte[bytes];
        if(GetRawInputData(input,0x10000003,data,ref bytes,(uint)header)!=data.Length || !SpaceUp(data,header))return;
        string id=InputDevices.Resolve(IntPtr.Size==8?new IntPtr(BitConverter.ToInt64(data,8)):new IntPtr(BitConverter.ToInt32(data,8)));
        if(id==null){
            status.Text="Windows could not match that key to an active PS/2 or HID keyboard. Try again or close this window.";
        }else if(Laptop==null){
            Laptop=id;
            step.Text="STEP 2 OF 2    /    EXTERNAL";
            instruction.Text="Tap Space on the external keyboard.";
            status.Text="Laptop keyboard detected. Use the keyboard you want to keep typing on.";
        }else if(!InputDevices.PairValid(Laptop,id)){
            status.Text="Use a different physical keyboard. Both keyboards must be connected and available to Windows.";
        }else{
            External=id;
            DialogResult=DialogResult.OK;
        }
    }
    protected override void WndProc(ref Message m){
        // Foreground WM_INPUT only. Act on release to ignore held-key repeats.
        if(m.Msg==0xff && m.WParam==IntPtr.Zero && ContainsFocus && External==null){
            try{ReadSpace(m.LParam);}
            catch(Exception){status.Text="Device detection failed. Reconnect the keyboards and try again.";}
        }
        base.WndProc(ref m);
    }
}

internal sealed class KeyboardManager : Form
{
    readonly string laptop;
    readonly ListBox list=new ListBox();
    readonly Button remove=new Button();
    readonly Label info=new Label();
    string[] saved;
    internal KeyboardManager(string target){
        laptop=target;
        Text="Manage External Keyboards";
        Font=new Font("Segoe UI",10);
        StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=MinimizeBox=false;
        AutoScaleMode=AutoScaleMode.Dpi;
        AutoScaleDimensions=new SizeF(96,96);
        ClientSize=new Size(560,324);
        BackColor=Color.White;
        info.SetBounds(20,18,520,50);
        list.SetBounds(20,72,520,172);
        list.HorizontalScrollbar=true;
        list.SelectedIndexChanged+=delegate {remove.Enabled=list.SelectedIndex>=0;};
        var add=new Button{Text="Add keyboard"};
        add.SetBounds(20,262,144,38);
        add.Click+=delegate {
            using(var pair=new Pairing(laptop)){
                if(pair.ShowDialog(this)!=DialogResult.OK)return;
                Hardware.AddExternal(pair.External);
                RefreshList();
            }
        };
        remove.Text="Forget selected";
        remove.SetBounds(174,262,150,38);
        remove.Click+=delegate {
            int index=list.SelectedIndex;
            if(index<0)return;
            var current=new List<string>(Hardware.Externals);
            current.RemoveAll(id=>Hardware.Equal(id,saved[index]));
            Hardware.Externals=current.ToArray();
            RefreshList();
        };
        var done=new Button{Text="Done",DialogResult=DialogResult.OK};
        done.SetBounds(436,262,104,38);
        CancelButton=done;
        Controls.AddRange(new Control[]{info,list,add,remove,done});
        Activated+=delegate{RefreshList();};
        RefreshList();
    }
    void RefreshList(){
        saved=Hardware.Externals;
        info.Text=saved.Length==0?"Add an external keyboard to enable switching. Both keyboards must be connected.":
            "Any connected keyboard below can trigger automatic switching. Changes are saved immediately.";
        list.Items.Clear();
        remove.Enabled=false;
        for(int i=0;i<saved.Length;i++){
            string id=saved[i];
            string state=Hardware.Backup(laptop,id)?"Connected":"Offline";
            string model=Hardware.PrimaryId(id) ?? "Unrecognized keyboard";
            list.Items.Add((i+1)+"    "+state+"    "+model);
        }
    }
}
