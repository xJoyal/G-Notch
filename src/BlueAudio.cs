using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

// Connects and disconnects a paired Bluetooth headphone or speaker, as the button in Windows' sound settings does: the request goes
// from the sound output, through what it is plugged into, to the Bluetooth sound driver. Other devices have no such switch.
static class BlueAudio
{
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IEnumerator_ { [PreserveSig] int EnumAudioEndpoints(int flow, int states, out ICollection_ all); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice d); [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IDevice d); }
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ICollection_ { [PreserveSig] int GetCount(out int n); [PreserveSig] int Item(int i, out IDevice d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDevice { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); [PreserveSig] int OpenPropertyStore(int access, out IStore s); [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id); [PreserveSig] int GetState(out int state); }
    [StructLayout(LayoutKind.Sequential)] struct PKEY { public Guid Id; public int Pid; } [StructLayout(LayoutKind.Sequential)] struct VARIANT { public short Kind, a, b, c; public IntPtr P, Q; }
    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IStore { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetAt(int i, out PKEY k); [PreserveSig] int GetValue(ref PKEY k, out VARIANT v); }
    [ComImport, Guid("2A07407E-6497-4A18-9787-32F79BD0D98F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ITopology { [PreserveSig] int GetConnectorCount(out int n); [PreserveSig] int GetConnector(int i, out IConnector c); }
    [ComImport, Guid("9C2C4058-23F5-41DE-877A-DF3AF236A09E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IConnector { [PreserveSig] int GetType_(out int t); [PreserveSig] int GetDataFlow(out int f); [PreserveSig] int ConnectTo(IConnector c); [PreserveSig] int Disconnect(); [PreserveSig] int IsConnected(out bool on); [PreserveSig] int GetConnectedTo(out IConnector c); [PreserveSig] int GetConnectorIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id); [PreserveSig] int GetDeviceIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id); }
    [StructLayout(LayoutKind.Sequential)] struct KSP { public Guid Set; public int Id, Flags; }
    [ComImport, Guid("28F54685-06FD-11D2-B27A-00A0C9223196"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IKs { [PreserveSig] int KsProperty(ref KSP p, int size, IntPtr data, int len, out int back); }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref VARIANT v);
    static readonly Guid sound = new Guid("7FA06C40-B8F6-4C7E-8556-E8C33A12E54D");   // the Bluetooth sound driver's own set: 0 connects, 1 disconnects

    class Way { public string Name; public IKs Ks; }
    // every Bluetooth sound device, also those that are away. Slow (some ms each): not on the UI thread
    static List<Way> All()
    {
        var to = new List<Way>(); var e = (IEnumerator_)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));   // not a class of its own: .NET keeps one a CLSID, and Audio has it
        ICollection_ l; int n; if (e.EnumAudioEndpoints(2, 0xF, out l) != 0 || l.GetCount(out n) != 0) return to; var topo = typeof(ITopology).GUID; var ksId = typeof(IKs).GUID; var seen = new HashSet<string>();
        for (int i = 0; i < n; i++)
        {
            IDevice d, driver; object o; IConnector c; string at; if (l.Item(i, out d) != 0 || d.Activate(ref topo, 23, IntPtr.Zero, out o) != 0) continue; int cn; var t = (ITopology)o; if (t.GetConnectorCount(out cn) != 0 || cn < 1 || t.GetConnector(0, out c) != 0 || c.GetDeviceIdConnectedTo(out at) != 0 || at == null) continue;
            if (at.IndexOf("bth", StringComparison.OrdinalIgnoreCase) < 0 || !seen.Add(at) || e.GetDevice(at, out driver) != 0 || driver.Activate(ref ksId, 23, IntPtr.Zero, out o) != 0) continue; to.Add(new Way { Name = Name(d), Ks = (IKs)o });
        }
        return to;
    }
    static string Name(IDevice d)
    {
        IStore s; if (d.OpenPropertyStore(0, out s) != 0) return ""; var k = new PKEY { Id = new Guid("026E516E-B814-414B-83CD-856D6FEF4822"), Pid = 2 }; VARIANT v; if (s.GetValue(ref k, out v) != 0) return ""; try { return v.Kind == 31 ? Marshal.PtrToStringUni(v.P) ?? "" : ""; } finally { PropVariantClear(ref v); }
    }
    // Windows calls it "boAt Rockerz 510", its sound outputs also "... Stereo" or "... Hands-Free AG Audio"
    internal static bool Same(string device, string output) { return device.Length > 0 && output.IndexOf(device, StringComparison.OrdinalIgnoreCase) >= 0; }
    public static HashSet<string> Can(IEnumerable<string> devices) { var a = All().Where(w => { var p = new KSP { Set = sound, Id = 0, Flags = 0x200 }; int b; return w.Ks.KsProperty(ref p, Marshal.SizeOf(typeof(KSP)), IntPtr.Zero, 0, out b) >= 0; }).Select(w => w.Name).ToList(); return new HashSet<string>(devices.Where(d => a.Any(o => Same(d, o)))); }
    public static bool Switch(string device, bool on) { bool any = false; foreach (var w in All().Where(w => Same(device, w.Name))) { var p = new KSP { Set = sound, Id = on ? 0 : 1, Flags = 1 }; int b; any |= w.Ks.KsProperty(ref p, Marshal.SizeOf(typeof(KSP)), IntPtr.Zero, 0, out b) >= 0; } return any; }
}
