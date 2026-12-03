using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator {}
[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDevices {
    void EnumEndpoints(int flow, int state, out IntPtr unused);
    void GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
}
[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDevice {
    void Activate(ref Guid iid, int context, IntPtr args, [MarshalAs(UnmanagedType.IUnknown)] out object result);
    void OpenPropertyStore(int mode, out IntPtr store);
    void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
}
[ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IVolume {
    void Register(IntPtr sink);
    void Unregister(IntPtr sink);
    void GetChannelCount(out uint count);
    void SetDb(float value, IntPtr context);
    void SetScalar(float value, IntPtr context);
    void GetDb(out float value);
    void GetScalar(out float value);
}

public class Output {
    public string Id, Name;
    public bool Active;
    public override string ToString() { return Name + (Active ? "" : " (disconnected)") + "  ·  " + Id.Substring(1,8); }
}
static class Audio {
    const string Root = @"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render";
    public static System.Collections.Generic.List<Output> Outputs() {
        var list = new System.Collections.Generic.List<Output>();
        using (var root = Registry.LocalMachine.OpenSubKey(Root))
        foreach (var id in root.GetSubKeyNames()) {
            using (var k = root.OpenSubKey(id))
            using (var p = k.OpenSubKey("Properties")) {
                if (p == null) continue;
                string name = Convert.ToString(p.GetValue("{a45c254e-df1c-4efd-8020-67d146a850e0},2"));
                if (name.Length > 0) list.Add(new Output { Id=id, Name=name, Active=(Convert.ToInt32(k.GetValue("DeviceState")) & 1)!=0 });
            }
        }
        list.Sort((a,b)=>a.Active != b.Active ? b.Active.CompareTo(a.Active) : string.Compare(a.Name,b.Name));
        return list;
    }
    public static string Current(out float level, string maximizeEndpoint=null, float? expected=null) {
        IDevices devices = (IDevices)new Enumerator();
        IDevice device = null;
        object volume = null;
        try {
            devices.GetDefaultAudioEndpoint(0,0,out device);
            string id; device.GetId(out id);
            Guid iid=typeof(IVolume).GUID;
            device.Activate(ref iid,23,IntPtr.Zero,out volume);
            ((IVolume)volume).GetScalar(out level);
            string endpoint=id.Substring(id.LastIndexOf('{'));
            if(endpoint==maximizeEndpoint && level<1f && (!expected.HasValue || expected.Value==level)){
                ((IVolume)volume).SetScalar(1f,IntPtr.Zero);
                level=1f;
            }
            return endpoint;
        } finally {
            if(volume!=null) Marshal.ReleaseComObject(volume);
            if(device!=null) Marshal.ReleaseComObject(device);
            Marshal.ReleaseComObject(devices);
        }
    }
}
