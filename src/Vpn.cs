using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
namespace AYai;

internal enum TunnelEvidence { Unknown, NoMatch, Adapter, MatchingRoute, Mixed }
internal enum Usage { Unknown, Works, BrowserOnly, GlobalStillFails, Neither }

internal static class TunnelCheck
{
    // This query asks Windows about routes; it sends no packets and never edits the route table.
    [DllImport("iphlpapi.dll",ExactSpelling=true)]
    private static extern uint GetBestInterfaceEx([In] byte[] destination,out uint index);

    internal static bool LooksLikeTunnel(NetworkInterfaceType type,string label) =>
        type==NetworkInterfaceType.Ppp ||
        // IF_TYPE_PROP_VIRTUAL (53) drivers may join the brand and VPN/Tun in one word.
        (int)type==53 && Regex.IsMatch(label,@"(?i)vpn|tun(?:nel)?(?=\d|\b|adapter|interface)") && !Regex.IsMatch(label,@"(?i)(teredo|isatap|6to4)") ||
        Regex.IsMatch(label,@"(?i)(wireguard|wintun|openvpn|ipsec vpn|tun2socks|tap-windows|tailscale|sing[- ]?box|mihomo|clash|\bvpn\b|\btun\b|虚拟专用网络)") ||
        type==NetworkInterfaceType.Tunnel && !Regex.IsMatch(label,@"(?i)(teredo|isatap|6to4)");

    internal static TunnelEvidence Read(IPAddress[] destinations)
    {
        try {
            var tunnels=new HashSet<uint>();
            foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()) {
                if(nic.OperationalStatus!=OperationalStatus.Up || nic.NetworkInterfaceType==NetworkInterfaceType.Loopback ||
                    !LooksLikeTunnel(nic.NetworkInterfaceType,nic.Name+" "+nic.Description)) continue;
                var props=nic.GetIPProperties();
                if(nic.Supports(NetworkInterfaceComponent.IPv4) && props.GetIPv4Properties() is {Index:>0} v4)tunnels.Add((uint)v4.Index);
                if(nic.Supports(NetworkInterfaceComponent.IPv6) && props.GetIPv6Properties() is {Index:>0} v6)tunnels.Add((uint)v6.Index);
            }
            if(tunnels.Count==0)return TunnelEvidence.NoMatch;
            bool vpn=false,other=false;
            foreach(var addr in destinations.Distinct().Take(12)) {
                if(IPAddress.IsLoopback(addr))continue;
                var address=new IPEndPoint(addr,443).Serialize();
                byte[] bytes=new byte[address.Size];
                for(int i=0;i<bytes.Length;i++)bytes[i]=address[i];
                if(GetBestInterfaceEx(bytes,out var index)!=0)continue;
                if(tunnels.Contains(index))vpn=true;else other=true;
            }
            return vpn ? (other?TunnelEvidence.Mixed:TunnelEvidence.MatchingRoute):TunnelEvidence.Adapter;
        } catch {return TunnelEvidence.Unknown;}
    }
    internal static string Describe(TunnelEvidence value)=>value switch {
        TunnelEvidence.MatchingRoute=>"系统到聊天域名的已查路由匹配隧道网卡。",
        TunnelEvidence.Mixed=>"部分目标路由匹配隧道网卡，部分走其他接口。",
        TunnelEvidence.Adapter=>"检测到活动的疑似 VPN 网卡，未确认聊天路由经过它。",
        TunnelEvidence.NoMatch=>"没有识别到活动隧道网卡，VPN 仍可能通过代理工作。",
        _=>"尚未确认系统隧道路由。"
    };
}
internal record VpnTip(string Global,string Tun,string Reason)
{
    internal static VpnTip For(Scan? s, Usage actual, Symptom symptom)
    {
        const string keep="保持现状";
        const string skip="无需额外开启";
        static VpnTip Preserve(string reason) => new(keep,skip,reason);
        if(actual==Usage.Works)return Preserve("你已确认 Codex 能收到回复。保留目前的 VPN、代理和网卡设置，不必为网页探测结果改动。");
        if(symptom is Symptom.Capacity or Symptom.Quota || s?.Account.Exhausted==true || s?.Status.Related==true)
            return Preserve("模型满载、用量上限或官方服务异常不靠切换 VPN 模式解决。先核对官方提示。");
        if(symptom==Symptom.Auth || s?.Account.Kind is AuthState.Login or AuthState.Missing)
            return Preserve("优先检查本地登录服务和官方登录状态，这类提示本身不说明网络分流有误。");
        if(s!=null && actual!=Usage.GlobalStillFails && SmartPlan.Build(s,actual,symptom) is {Match:not null} plan)
            return plan.SelectPort ? new(keep,"暂不切换","已找到通过测试的本机代理。先核对修复方案里的端口，暂时不要同时调整 VPN。") :
                new(keep,"先核对现有线路","候选代理可用。请先核对其来源和当前隧道路由，一次只调整一个选项。");
        if(s?.Link.ProxyChallenge==true || s?.ConfirmedPortProblem==true)
            return Preserve("先核对代理软件的运行状态、端口或身份验证，再复测。不要叠加多个代理。");
        bool onRoute=s?.Link.Tunnel is TunnelEvidence.MatchingRoute or TunnelEvidence.Mixed;
        if(actual==Usage.Neither)
            return new("先检查 VPN 连接","暂不切换","先在 VPN 客户端检查连接，再看登录页和官方状态。网页也不通时，没有证据表明单独开启 TUN 会修复。");
        if(actual==Usage.GlobalStillFails) {
            if(onRoute)return new("恢复原模式","先核对现有隧道","全局无效先恢复原模式。已有路由匹配隧道，避免重复开启其他虚拟网卡，先核对分流、登录和连接详情。");
            if(s?.Link.Tunnel==TunnelEvidence.Adapter)
                return new("恢复原模式","先核对是否已开","全局无效先恢复原模式。已识别到疑似 VPN 网卡，请在原客户端确认 TUN 状态。仅在尚未开启、设备允许时单独试用，不要叠加。");
            return new("恢复原模式","未开启时可试用","全局模式无效时先切回原模式。若 VPN 支持 TUN、当前未开且设备允许，可单独开启后复测。无改善就还原。");
        }
        if(actual==Usage.BrowserOnly)
            return new("可临时试用","暂不切换","网页正常而 Codex 一直重连时，先核对分流规则。若仍不通，可在原 VPN 内临时切到全局模式，发一条测试消息。不要同时改 TUN。");
        if(s==null)return new("按需判断","按需判断","先保持 VPN 连接，点击检测，或选择实际收发情况。");
        if(s.Link.Good || s.Link.Socket || s.Account.Exhausted!=null)
            return Preserve("已有成功响应。若 Codex 能收发，继续沿用当前线路即可。网页探测无法替代真实对话。");
        return new(keep,"暂不切换","单靠匿名网页探测不足以判断要不要开全局或 TUN。请在首页选择实际使用情况。");
    }
}
