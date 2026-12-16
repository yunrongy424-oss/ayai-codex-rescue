using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Net.Sockets;
namespace AYai;

internal sealed record Proxy(int Flags, string Server)
{
    internal bool Enabled => (Flags&2)!=0;
    internal bool HasPac => (Flags&4)!=0;
    internal int Port => Server.Contains(':') && Rules.TryLocal(Server,out int p)?p:0;
    internal string State => JsonSerializer.Serialize(this);
    internal static Proxy Decode(string v) => JsonSerializer.Deserialize<Proxy>(v) ?? throw new InvalidDataException();
    internal static bool IsManaged
    {
        get {
            const string root=@"SOFTWARE\Policies\Microsoft\";
            foreach(var hive in new[]{Registry.CurrentUser,Registry.LocalMachine})
            {
                using var lockKey=hive.OpenSubKey(root+@"Internet Explorer\Control Panel");
                using var policies=hive.OpenSubKey(root+@"Windows\CurrentVersion\Internet Settings");
                if(lockKey?.GetValue("Proxy") is 1 || policies?.GetValue("ProxySettingsPerUser") is 0 || policies?.GetValue("ProxyServer")!=null) return true;
            }
            return false;
        }
    }
    internal bool Editable => !HasPac && (Flags&~15)==0 && (string.IsNullOrEmpty(Server) || Port!=0);
    internal static Step? ToStep(Proxy current,int port)
    {
        if(!current.Editable||port is <0 or >65535) return null;
        if(port==0 && !current.Enabled || port>0 && current.Enabled && port==current.Port) return null;
        // Preserve the user's stored server on disable. Leave bypass rules and VPN profiles alone.
        var next=port==0 ? current with{Flags=1} : new Proxy(3,$"127.0.0.1:{port}");
        return new(Op.Proxy,current.State,next.State);
    }
    internal static int PortHint()
    {
        foreach (var key in new[]{"HTTPS_PROXY","HTTP_PROXY","ALL_PROXY"}) {
            var value=Environment.GetEnvironmentVariable(key);
            if (value?.Contains(':')==true && Rules.TryLocal(value,out var p)) return p;
        }
        return 0;
    }
    internal static async Task<bool> Listening(int port)
    {
        using var tcp=new TcpClient();using var cts=new CancellationTokenSource(1400);
        try { await tcp.ConnectAsync(System.Net.IPAddress.Loopback,port,cts.Token);return true; }catch{return false;}
    }
}

// WinINet per-connection API, LAN profile only. x64 INTERNET_PER_CONN_OPTION has an aligned 8-byte union.
internal static class Internet
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Options { internal int Size; internal IntPtr Connection; internal int Count; internal int Error; internal IntPtr Data; }
    [DllImport("wininet.dll",SetLastError=true)] static extern bool InternetQueryOptionW(IntPtr h,int option,ref Options data,ref int size);
    [DllImport("wininet.dll",SetLastError=true)] static extern bool InternetSetOptionW(IntPtr h,int option,ref Options data,int size);
    [DllImport("wininet.dll",EntryPoint="InternetSetOptionW")] static extern bool Notify(IntPtr h,int option,IntPtr data,int size);
    [DllImport("kernel32.dll")] static extern IntPtr GlobalFree(IntPtr p);
    internal static Proxy Read() => Access(null);
    internal static void Write(Proxy p)
    {
        if(!p.Editable || Proxy.IsManaged) throw new Stop("系统代理由策略管理或为复杂配置。");
        Access(p);
        Notify(IntPtr.Zero,39,IntPtr.Zero,0);
        Notify(IntPtr.Zero,37,IntPtr.Zero,0);
    }
    private static Proxy Access(Proxy? value)
    {
        if(IntPtr.Size!=8) throw new PlatformNotSupportedException();
        var mem=Marshal.AllocHGlobal(32); IntPtr server=IntPtr.Zero;
        try {
            for(int i=0;i<32;i+=8) Marshal.WriteInt64(mem,i,0);
            var data=new Options{Size=Marshal.SizeOf<Options>(),Count=2,Data=mem};
            Marshal.WriteInt32(mem,0,value==null?10:1);
            Marshal.WriteInt32(mem,16,2);
            int len=data.Size;
            if(value!=null) {
                server=Marshal.StringToHGlobalUni(value.Server);
                Marshal.WriteInt32(mem,8,value.Flags);
                Marshal.WriteIntPtr(mem,24,server);
                if(!InternetSetOptionW(IntPtr.Zero,75,ref data,len)) throw new Stop("Windows 拒绝写入手动代理。");
                return value;
            }
            if(!InternetQueryOptionW(IntPtr.Zero,75,ref data,ref len)) throw new Stop("无法查询 Windows 系统代理。");
            server=Marshal.ReadIntPtr(mem,24);
            return new(Marshal.ReadInt32(mem,8),Marshal.PtrToStringUni(server)??"");
        } finally {
            if(server!=IntPtr.Zero) { if(value==null) GlobalFree(server); else Marshal.FreeHGlobal(server); }
            Marshal.FreeHGlobal(mem);
        }
    }
}
