using System.Buffers.Binary;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace AYai;

internal sealed record LocalEndpoint(int Port,string Source,int Owner=0);
internal sealed record PortMatch(LocalEndpoint Endpoint,bool Listening,int Chat=0,int Login=0)
{
    internal bool Passed => Listening && LinkResult.Accept(Chat) && LinkResult.Accept(Login);
    internal string Result => !Listening?"未监听":Passed?"两项 HTTPS 已通过":Chat==407||Login==407?"代理需要认证":"未通过双站验证";
    internal string Caption => $"{Endpoint.Source} · {Endpoint.Port} · {Result}";
}

// Only configured IPv4 loopback proxies, or a documented port on a known running local client.
// No network range or blind port probing. Never use cookies, credentials or a certificate exception.
internal static class PortFinder
{
    [DllImport("iphlpapi.dll",ExactSpelling=true)]
    static extern uint GetExtendedTcpTable([Out] byte[]? table,ref int bytes,[MarshalAs(UnmanagedType.Bool)]bool sorted,int family,int tableClass,int reserved);
    // AF_INET / TCP_TABLE_OWNER_PID_LISTENER. Filter the OS metadata before opening any sockets.
    static Dictionary<int,int> Listeners()
    {
        var result=new Dictionary<int,int>();
        int bytes=0;
        if(GetExtendedTcpTable(null,ref bytes,false,2,3,0)!=122 || bytes is <4 or >4194304)return result;
        var buf=new byte[bytes];
        if(GetExtendedTcpTable(buf,ref bytes,false,2,3,0)!=0)return result;
        int count=BitConverter.ToInt32(buf,0);
        if(count<0 || count>(buf.Length-4)/24)return result;
        for(int i=0;i<count;i++){
            int p=4+i*24;
            uint address=BitConverter.ToUInt32(buf,p+4);
            if(address!=0x0100007F && address!=0)continue;
            int port=BinaryPrimitives.ReadUInt16BigEndian(buf.AsSpan(p+8,2));
            int pid=BitConverter.ToInt32(buf,p+20);
            if(pid>0 && !result.TryAdd(port,pid))result[port]=-1;
        }
        return result;
    }
    internal static string? Family(string name)=>name.ToLowerInvariant() switch {
        "clash" or "clash-win64" or "clash-meta" or "clash-verge" or "clash for windows" or "verge-mihomo" or "mihomo" or "mihomo-windows-amd64" => "Clash / Mihomo",
        "v2rayn" or "xray" or "v2ray" =>"v2rayN / Xray",
        "sing-box" or "singbox" or "sing-box-client" =>"sing-box",
        "singlink" or "singlinkvpn" or "singlink-core" =>"SingLink",
        _=>null
    };
    internal static string AdapterName(string label) {
        foreach(var known in new[]{"SingLink","WireGuard","OpenVPN","Mihomo","Clash","Tailscale","sing-box","Wintun"})
            if(label.Contains(known,StringComparison.OrdinalIgnoreCase))return known;
        return "VPN / TUN";
    }
    internal static string ActiveAdapter()
    {
        try {
            foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()){
                if(nic.OperationalStatus!=OperationalStatus.Up || nic.NetworkInterfaceType==NetworkInterfaceType.Loopback)continue;
                string label=nic.Name+" "+nic.Description;
                if(TunnelCheck.LooksLikeTunnel(nic.NetworkInterfaceType,label))return AdapterName(label);
            }
        } catch { }
        return "";
    }
    internal static bool DefaultHttp(string family,int port)=>family switch {
        "Clash / Mihomo"=>port is 7890 or 7897,
        "v2rayN / Xray"=>port is 10809 or 10808,
        "sing-box" or "SingLink"=>port is 7890 or 7897 or 2080,
        _=>false
    };
    // Accept only an unambiguous top-level integer declaration. Ignore controllers, DNS, SOCKS and providers.
    internal static int[] Declared(IEnumerable<string> lines)
    {
        var result=new Dictionary<string,int>();
        int bytes=0;
        foreach(string line in lines.Take(1024)){
            bytes+=line.Length;
            if(line.Length>8192||bytes>131072)return [];
            var m=Regex.Match(line,@"^(mixed-port|port)\s*:\s*([0-9]{1,5})\s*(?:#.*)?$");
            if(!m.Success || !Rules.TryLocal(m.Groups[2].Value,out int n))continue;
            if(!result.TryAdd(m.Groups[1].Value,n))return [];
        }
        return result.Values.Distinct().ToArray();
    }
    static HashSet<int> DeclaredPorts()
    {
        var ports=new HashSet<int>();
        string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var appData=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        foreach(var path in new[]{Path.Combine(home,".config","clash","config.yaml"),Path.Combine(home,".config","mihomo","config.yaml"),
            Path.Combine(appData,"io.github.clash-verge-rev.clash-verge-rev","clash-verge.yaml"),
            Path.Combine(appData,"io.github.clash-verge-rev.clash-verge-rev","clash-verge-check.yaml")}){
            try {
                if(File.Exists(path)&&Settings.SafePath(path)&&new FileInfo(path).Length<=2097152)
                    ports.UnionWith(Declared(File.ReadLines(path)));
            } catch { }
        }
        return ports;
    }
    static Dictionary<int,string> KnownClients()
    {
        var clients=new Dictionary<int,string>();
        using var self=Process.GetCurrentProcess();
        int session=self.SessionId;
        foreach(var proc in Process.GetProcesses())using(proc){
            try{
                string? family=Family(proc.ProcessName);
                if(family!=null && proc.SessionId==session)clients[proc.Id]=family;
            }catch{}
        }
        return clients;
    }
    internal static LocalEndpoint[] Select(Proxy? system,IEnumerable<(string Key,string? Value)> env,
        IReadOnlyDictionary<int,int> listeners,IReadOnlyDictionary<int,string> owners,ISet<int> declared)
    {
        var result=new List<LocalEndpoint>();
        void Add(int port,string label,int pid=0){
            if(port is <1 or >65535 || result.Any(x=>x.Port==port) || result.Count>=6)return;
            result.Add(new(port,label,pid));
        }
        if(system is {Enabled:true,Port:>0})Add(system.Port,"Windows 手动代理");
        foreach(var (k,v) in env){
            if(k is not ("HTTPS_PROXY" or "HTTP_PROXY" or "ALL_PROXY") || v is not { Length:>0 and <=96 })continue;
            if(v.Contains(':') && Rules.TryLocal(v,out var n))Add(n,k);
        }
        foreach(var (port,pid) in listeners.OrderBy(x=>x.Key)){
            if(pid<=0||!owners.TryGetValue(pid,out var family))continue;
            if(family=="Clash / Mihomo"&&declared.Contains(port))Add(port,family+" 配置",pid);
            else if(DefaultHttp(family,port))Add(port,family+" 监听",pid);
        }
        return result.ToArray();
    }
    internal static LocalEndpoint[] Read(Proxy? system)
    {
        var env=new List<(string,string?)>();
        foreach(string key in new[]{"HTTPS_PROXY","HTTP_PROXY","ALL_PROXY"})
            foreach(var scope in new[]{EnvironmentVariableTarget.Process,EnvironmentVariableTarget.User,EnvironmentVariableTarget.Machine}){
                try{env.Add((key,Environment.GetEnvironmentVariable(key,scope)));}catch{}
            }
        Dictionary<int,int> listeners=new();
        Dictionary<int,string> clients=new();
        HashSet<int> declared=new();
        try {
            clients=KnownClients();
            if(clients.Count>0)listeners=Listeners();
            if(clients.ContainsValue("Clash / Mihomo"))declared=DeclaredPorts();
        } catch { }
        return Select(system,env,listeners,clients,declared);
    }
    internal static async Task<PortMatch[]> Match(LocalEndpoint[] candidates,Func<int,Task<bool>> listening,Func<int,Task<(int Chat,int Login)>> test)
    {
        async Task<PortMatch> One(LocalEndpoint endpoint)
        {
            bool up=false;
            try{
                up=await listening(endpoint.Port);
                if(up){
                    var (chat,login)=await test(endpoint.Port);
                    return new(endpoint,true,chat,login);
                }
            } catch { }
            return new(endpoint,up);
        }
        return await Task.WhenAll(candidates.Where(x=>x.Port is >0 and <=65535).DistinctBy(x=>x.Port).Take(6).Select(One));
    }
}
