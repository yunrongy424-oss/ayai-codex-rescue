using AYai;

internal static partial class Program
{
    static Scan UserCase() => new(
        new Package {Root="C:",FullName="OpenAI.Codex_1.0.0.0_x64__2p2nqsd0c76g0",Version="1.0.0.0",Ready=true,Running=true},
        new SettingResult("未发现自定义顶层入口"),new BaseSetting(false,false,null),
        new Proxy(1,""),false,7897,true,new Account(AuthState.Chat,["gpt-6.3-astra"]),
        new LinkResult(0,200,false,true),new PublicStatus(true),DateTimeOffset.Now);
    static void TestNetworkVerdicts()
    {
        var s=UserCase();
        Finding Row(Scan sample,string n="连接测试")=>sample.Findings().Single(x=>x.Name==n);
        var port=Row(s,"网络出口");var network=Row(s);
        Console.WriteLine($"CASE manual=off env=loopback:7897 listening=true chat=no_response login=200 WS=unverified DNS=true => exit={port.State}, connection={network.State}, errors={s.Findings().Count(x=>x.Level==Level.Error)}");
        Check(port.Level==Level.Good,"listening environment proxy alone is not a conflict");
        Check(network.Level==Level.Neutral && !s.Findings().Any(x=>x.Level is Level.Error or Level.Attention),"one missing homepage is inconclusive, no repair suggested");
        Check(Row(s with {Link=new(200,0,false,true)}).Level==Level.Neutral,"symmetric partial result");
        Check(Row(s with {Link=new(200,200,false,true)}).Level==Level.Good,"positive HTTPS probes do not require anonymous WS");
        Check(Row(s with {Link=new(403,404,false,true)}).Level==Level.Neutral,"auth gates are not a broken VPN");
        Check(Row(s with {Link=new(407,200,false,true)}).Level==Level.Error,"proxy authentication error still reported");
        Check(Row(s with {Link=new(0,0,false,true)}).Level!=Level.Good,"two missed web probes never count as success");
        Check(Row(s with {Link=new(0,0,false,false),Hint=0,Listening=null,Status=new()}).Level==Level.Error,"offline DNS and no connectivity remain visible");
        Check(Row(s with {SystemProxy=new(3,"127.0.0.1:7890"),Hint=0,Listening=false,Link=new(0,0,false,true)},"网络出口").Level==Level.Error,"real configured proxy down");
        Check(Row(s with {SystemProxy=new(3,"127.0.0.1:7890"),Hint=7897,Listening=true,Link=new(200,200,false,true)},"网络出口").Level!=Level.Attention,"different ports do not establish failure");
        Check(!s.Link.Good && !new LinkResult(403,200,false,true).Good,"preflight still demands both HTTPS successes");
        Check(!s.Report().Contains("7897")&&!s.Report().Contains("[异常]"),"export matches the revised verdict without raw port");
        var missed=s with {Link=new(0,0,false,false),Hint=0,Listening=null,Status=new()};
        Check(missed.Findings(Usage.Works).Single(x=>x.Name=="连接测试").State=="仅参考","working client overrides anonymous probe failures only");
        var dead=s with {Listening=false,Link=new(0,0,false,true)};
        Check(dead.Findings(Usage.Works).Single(x=>x.Name=="网络出口").Level==Level.Neutral && dead.Report(usage:Usage.Works).Contains("未响应"),"working VPN: preserve dead port evidence without alleging client failure");
        Check((s with {Link=new(407,200,false,true)}).Findings(Usage.Works).Single(x=>x.Name=="连接测试").Detail.Contains("407"),"working client: still show proxy challenge in detail");
        Check(s.Report(usage:Usage.Works).Contains("用户反馈：Codex 能正常收发"),"distinguish self report from network probe");
        var inconclusive=s with {Account=new(AuthState.Failed)};
        Check(Row(inconclusive,"账户与服务").Level==Level.Neutral,"no independent RPC result does not prove desktop sign-in failed");
        var slow=s with {Account=new(AuthState.TimedOut)};
        Check(Row(slow,"账户与服务").State=="未验证" && slow.Report().Contains("超时"),"account probe timeout stays visible and unverified");
        Check(VpnTip.For(slow,Usage.BrowserOnly,Symptom.Connection).Global=="可临时试用","inconclusive independent probe does not hide VPN advice");
        Check(Row(s with {Account=new(AuthState.Missing)},"账户与服务").Level==Level.Error,"missing bundled service is an actionable error");
        Check(VpnTip.For(s with {Account=new(AuthState.Login)},Usage.BrowserOnly,Symptom.Connection).Global=="保持现状","explicit login required takes priority over routing");
        var link=s.Link with {Tunnel=TunnelEvidence.MatchingRoute};
        Check(TunnelCheck.LooksLikeTunnel(System.Net.NetworkInformation.NetworkInterfaceType.Ethernet,"Wintun Userspace Tunnel"),"recognize VPN adapter by hint");
        Check(TunnelCheck.LooksLikeTunnel((System.Net.NetworkInformation.NetworkInterfaceType)53,"ExampleVPN ExampleTun"),"recognize joined brand and VPN on proprietary virtual interface");
        Check(TunnelCheck.LooksLikeTunnel((System.Net.NetworkInformation.NetworkInterfaceType)53,"SampleTun0"),"recognize suffixed Tun with a device number");
        Check(!TunnelCheck.LooksLikeTunnel((System.Net.NetworkInformation.NetworkInterfaceType)53,"Virtual adapter"),"proprietary virtual interface alone is inconclusive");
        Check(!TunnelCheck.LooksLikeTunnel(System.Net.NetworkInformation.NetworkInterfaceType.Ethernet,"Hyper-V Virtual Ethernet Adapter"),"virtual Ethernet alone is not VPN evidence");
        Check(!TunnelCheck.LooksLikeTunnel(System.Net.NetworkInformation.NetworkInterfaceType.Tunnel,"Teredo Tunneling Pseudo-Interface"),"Teredo not a VPN signal");
        Check(VpnTip.For(s,Usage.Works,Symptom.Unknown).Global=="保持现状","working client: no global switch");
        Check(VpnTip.For(s,Usage.BrowserOnly,Symptom.Connection).Global=="可临时试用","web-only: try global first");
        Check(VpnTip.For(s,Usage.BrowserOnly,Symptom.Connection).Tun=="暂不切换","do not change both settings together");
        Check(VpnTip.For(s,Usage.GlobalStillFails,Symptom.Connection).Tun=="未开启时可试用","suggest TUN only when appropriate");
        Check(VpnTip.For(s with {Link=link},Usage.GlobalStillFails,Symptom.Connection).Tun=="先核对现有隧道","do not stack TUN on a matching route");
        Check(VpnTip.For(s with {Link=s.Link with {Tunnel=TunnelEvidence.Adapter}},Usage.GlobalStillFails,Symptom.Connection).Tun=="先核对是否已开","do not assume the VPN adapter is unused");
        Check(VpnTip.For(s,Usage.Neither,Symptom.Connection).Global=="先检查 VPN 连接","both unavailable: troubleshoot VPN first");
        foreach(var symptom in new[]{Symptom.Capacity,Symptom.Auth,Symptom.Quota})
            Check(VpnTip.For(s,Usage.BrowserOnly,symptom).Global=="保持现状","do not suggest network changes for "+symptom);
        Check(VpnTip.For(s with {Status=new(true,true,true)},Usage.BrowserOnly,Symptom.Connection).Global=="保持现状","global incident overrides routing advice");
    }
}
