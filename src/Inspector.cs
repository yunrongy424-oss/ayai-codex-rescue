using System.Diagnostics;
using Microsoft.Win32;
namespace AYai;

internal enum Level { Neutral, Good, Attention, Error }
internal record Finding(string Name, string Caption, Level Level, string Detail, string? Badge=null)
{
    internal string State => Badge??(Level switch { Level.Good=>"正常",Level.Error=>"异常",Level.Attention=>"需确认",_=>"未验证" });
}
internal sealed record BaseSetting(bool Other,bool Pending,Step? Change)
{
    internal static string UserValue => Environment.GetEnvironmentVariable("OPENAI_BASE_URL",EnvironmentVariableTarget.User)??"";
    internal static BaseSetting Read()
    {
        var user=UserValue;
        bool Custom(string? s)=>!string.IsNullOrEmpty(s)&&!Rules.IsOfficial(s);
        var session=Environment.GetEnvironmentVariable("OPENAI_BASE_URL");
        var system=Environment.GetEnvironmentVariable("OPENAI_BASE_URL",EnvironmentVariableTarget.Machine);
        bool other=Custom(session)||Custom(system)||Custom(user);
        return new(other,Custom(session)&&user!=session, Custom(user)&&Rules.SafeBase(user) ? new(Op.BaseUrl,user,""):null);
    }
}
internal sealed record Scan(Package App,SettingResult Config,BaseSetting Route,Proxy? SystemProxy,bool Managed,
    int Hint,bool? Listening,Account Account,LinkResult Link,PublicStatus Status,DateTimeOffset Time)
{
    internal FileState Files {get;init;}
    internal PortMatch[] Matches {get;init;}=[];
    internal string Adapter {get;init;}="";
    internal bool Matched {get;init;}
    internal bool NeedsWindows => !App.Error && (!App.Installed || !App.Ready || App.OtherVersion ||
        Files is FileState.CheckApp or FileState.CheckService || Account.Kind==AuthState.Missing);
    internal static async Task<Scan> Run(bool checkAccount=true,bool matchPorts=false)
    {
        var package=Package.Inspect();
        var status=Network.Status();
        Proxy? proxy=null;bool managed=true;
        try{proxy=Internet.Read(); managed=Proxy.IsManaged;}catch{}
        int hint=Proxy.PortHint();
        int local=proxy is {Enabled:true,Port:>0}?proxy.Port:0;
        int configuredPort=local>0?local:hint;
        var listen=configuredPort==0?null:Proxy.Listening(configuredPort);
        // Diagnostics respect the user's current .NET route, including NO_PROXY and VPN routing.
        // Only the separately confirmed repair path may explicitly override a route.
        var network=Network.Test();
        bool match=matchPorts && !managed && proxy is {Editable:true};
        var matches=match ? PortFinder.Match(PortFinder.Read(proxy),Proxy.Listening,Network.Pair) : Task.FromResult(Array.Empty<PortMatch>());
        var config=Settings.Inspect(Settings.ConfigPath);
        var route=BaseSetting.Read();
        var app=await package;
        var files=AppFiles.Inspect(app);
        var account=checkAccount && files is not (FileState.CheckService or FileState.CheckApp) && !config.Custom && !config.Error && !route.Other && app.Installed
            ?await Probe.Run(app):new Account();
        var env=await network;var service=await status;var found=await matches;
        return new(app,config,route,proxy,managed,hint,listen==null?null:await listen,account,env,service,DateTimeOffset.Now)
            { Files=files, Matched=match, Matches=found,Adapter=PortFinder.ActiveAdapter() };
    }
    internal bool CanProxy => !Managed&&SystemProxy is {Editable:true};
    internal bool CanSelect => CanProxy || App.Migration!=null || Config.Change!=null || Route.Change!=null;
    internal List<Finding> Findings(Usage usage=Usage.Unknown)
    {
        var list=new List<Finding>();
        void Add(string n,string c,Level l,string detail)=>list.Add(new(n,c,l,detail));
        var p=App;
        Add("安装位置",p.Error?"Windows 应用信息读取失败":!p.Installed?"未找到受支持的商店版":$"{p.Root[0]} 盘  ·  {p.Version}",
            p.Error?Level.Attention:!p.Installed?Level.Error:p.Root=="C:"?Level.Good:Level.Attention,
            p.Migration!=null?"可选择将应用和应用数据迁回 C 盘。项目文件不会搬动。安装在其他盘不一定是出错原因。":
            p.Installed?"仅支持 Windows 包管理器已挂载且允许迁移的卷。不会强制卸载。":"请在 Microsoft Store 核对官方应用，单独安装的 CLI 不属于桌面应用。");
        Add("应用与更新",!p.Installed?"未检测到可核对的应用包":p.OtherVersion?"运行版本和注册版本不同":!p.Ready?"应用包状态异常":Files==FileState.CheckService?"内置服务文件待核实":Files==FileState.CheckApp?"主程序文件待核实":p.Running?"包状态正常 · 当前版本在运行":"包状态正常 · 未检测到主程序",
            !p.Installed?Level.Neutral:NeedsWindows?Level.Attention:Level.Good,
            AppFiles.Detail(Files)+" 不代表已是最新版。若更新卡住，先保存工作并从托盘退出，再打开商店检查更新。Windows 设置中优先选“修复”，不要选“重置”。");
        Add("账户与服务",Account.Description,Account.Kind switch {AuthState.Missing=>Level.Error, AuthState.Login=>Level.Attention,
            AuthState.Skipped or AuthState.Failed or AuthState.TimedOut=>Level.Neutral,_=>Level.Good},
            "用安装包自带的 app-server 做独立检查，不读取聊天。未获得结果不等于桌面端已掉线；若实际收发正常，无需重登。返回登录态不保证令牌有效，也不代表前台会话可用。自定义入口或配置异常时跳过。");
        Add("本地配置",Config.Error?Config.Text:Route.Other?"发现自定义环境变量入口":Config.Text,Config.Error?Level.Error:Config.Custom||Route.Other?Level.Attention:Level.Good,
            Config.Text+"。仅检查用户级配置和入口变量。自定义入口可能是你主动设置的，确认要恢复官方入口再修改。"+(Route.Pending?" 当前进程仍沿用其他环境变量，请检查并重新登录 Windows。":""));
        // User feedback is not a successful HTTP probe. Retain evidence, but don't label a
        // working client as offline on the basis of a separate, unauthenticated request.
        Finding NetworkRow(Finding row)=>usage==Usage.Works && row.Level is Level.Error or Level.Attention
            ? row with { Level=Level.Neutral, Badge="仅参考", Detail=row.Detail+"\n你已确认可正常收发。此项只描述急救箱的探测，不建议因此修改 VPN。" }
            : row;
        list.Add(NetworkRow(ExitFinding()));
        list.Add(NetworkRow(ConnectionFinding()));
        var models=Account.Visible;
        Add("模型与额度",Account.Exhausted==true?"至少一个额度窗口已用完":models is {Length:>0}?$"探针列出 {models.Length} 个 GPT 模型"+(Account.Exhausted==false?"  ·  有剩余额度":"  ·  额度待确认"):"未取得可核对的模型列表",
            Account.Exhausted==true?Level.Attention:models is {Length:>0}?Level.Good:Level.Neutral,
            (models is {Length:>0}?string.Join("、",models.Take(10))+"。\n":"")+"仅供参考，具体可选项以桌面端为准。模型出现在菜单里，不代表此刻有空余容量。");
        Add("官方状态",Status.Text,!Status.Known?Level.Neutral:Status.Issue?Level.Attention:Level.Good,
            (Status.Stamp!=null?"公告更新时间 "+Status.Stamp+"（本地时间）。":"")+"来自 OpenAI 状态页。总体正常时个别模型仍可能临时满载。");
        return list;
    }
    internal bool LocalManual => SystemProxy is {Enabled:true,Port:>0};
    internal bool ConfiguredLocal => LocalManual||Hint>0;
    internal bool ConfirmedPortProblem => ConfiguredLocal && Listening==false && !Link.AnyResponse;
    private Finding ExitFinding()
    {
        string source=LocalManual?"系统代理":"环境代理";
        int port=LocalManual?SystemProxy!.Port:Hint;
        string caption=ConfiguredLocal?$"{source}端口 {port}  ·  "+(Listening switch {true=>"正在监听",false=>"未响应",_=>"未检测"}):
            SystemProxy switch {null=>"未读到系统代理",{HasPac:true}=>"使用自动配置脚本",{Enabled:true}=>"自定义系统代理",_=>"未启用 Windows 手动代理"};
        Level level=ConfirmedPortProblem?Level.Error:ConfiguredLocal&&Listening!=true||SystemProxy==null?Level.Neutral:Level.Good;
        return new("网络出口",caption,level,
            "系统代理与环境变量可独立工作，端口不同本身不是故障。只检测配置中已知的本机端口，监听并不等于能对话。"+
            (Adapter==""?"":"识别到 "+Adapter+"。")+TunnelCheck.Describe(Link.Tunnel)+
            (Matched?"\n端口匹配："+(Matches.Length>0?string.Join("\n",Matches.Select(x=>x.Caption)):"没有可自动验证的本机代理端口。"):"")+
            (CanProxy?" 正常使用时无需更改代理。":" 保留受管或复杂配置。"));
    }
    private Finding ConnectionFinding()
    {
        var level=Level.Neutral;string? badge="仅参考";
        string note="匿名页面和实际对话的验证要求不同。单个页面未响应、403、404 或匿名握手未完成，不代表 Codex 断网。";
        if(Link.ProxyChallenge){level=Level.Error;badge=null;note="代理返回 407，请先核对已配置的代理认证。";}
        else if(Link.Good){level=Level.Good;badge=null;note="两项 HTTPS 检查通过。模型能否回复需在官方客户端验证。";}
        else if(!Link.AnyResponse && !ConfirmedPortProblem){
            bool offline=!Link.Dns && !Status.Known && !ConfiguredLocal && Account.Exhausted==null;
            level=offline?Level.Error:Status.Known||Account.Exhausted!=null?Level.Neutral:Level.Attention;
            badge=level==Level.Neutral?"仅参考":null;
            note=offline?"两个匿名网页端点和 DNS 均无响应，请先确认当前网络。":"两个匿名页面都没收到响应。请以当前实际收发为准，稍后复测。";
        }
        return new("连接测试",Link.Text,level,Link.Details+"\n"+note,badge);
    }
    internal string Report(Symptom symptom=Symptom.Unknown, Usage usage=Usage.Unknown)
    {
        var b=new StringBuilder("AYai Codex 急救箱 0.2.0 · 本地检查报告\n");
        b.AppendLine(Time.ToString("yyyy-MM-dd HH:mm:ss zzz")+" | Windows "+Environment.OSVersion.Version+" | x64");
        b.AppendLine("用户选择的现象："+(symptom switch { Symptom.Auth=>"账户验证不可用",Symptom.Capacity=>"模型满载",Symptom.Connection=>"连接异常",Symptom.Quota=>"用量限制",_=>"未指定"}));
        b.AppendLine("用户反馈："+(usage switch { Usage.Works=>"Codex 能正常收发",Usage.BrowserOnly=>"只有网页能用，Codex 重连",Usage.GlobalStillFails=>"已试全局，仍只有网页能用",Usage.Neither=>"网页和 Codex 都不通",_=>"未指定" }));
        foreach(var row in Findings(usage)) {
            var text=row.Name=="网络出口"?Regex.Replace(row.Caption,@"端口 \d+","端口 [隐藏]"):row.Caption;
            b.AppendLine($"{row.Name} [{row.State}] {text}");
        }
        b.AppendLine(AppFiles.Detail(Files));
        if(Matched)b.AppendLine($"本机代理匹配：{Matches.Length} 项候选，{Matches.Count(x=>x.Passed)} 项通过双站 HTTPS 测试。");
        b.AppendLine(Link.Details);
        b.AppendLine(TunnelCheck.Describe(Link.Tunnel));
        var tip=VpnTip.For(this,usage,symptom);
        b.AppendLine($"VPN 建议：全局代理 {tip.Global}；虚拟网卡（TUN）{tip.Tun}。未更改 VPN 设置。");
        b.AppendLine($"DNS: {(Link.Dns?"OK":"未确认")} | 公告更新时间: {Status.Stamp??"未知"}");
        b.AppendLine("此报告不含账户、令牌、代理地址、路径或聊天记录。未发送模型请求，须在桌面端验证实际收发。");
        return b.ToString();
    }
}

internal sealed class WindowsChanges : IChanges
{
    static Package CurrentPkg()=>Package.Inspect().GetAwaiter().GetResult();
    static string Drive(Step s) {
        var p=CurrentPkg(); if(!p.Installed||p.FullName!=s.Extra)throw new Stop("应用包或版本发生了变化。"); return p.Root;
    }
    public string Read(Step s)=>s.Kind switch {
        Op.Move=>Drive(s),Op.Proxy=>Internet.Read().State,Op.Settings or Op.Syntax=>Settings.State(Settings.ConfigPath),
        Op.BaseUrl=>BaseSetting.UserValue,_=>throw new InvalidDataException()
    };
    public void Apply(Step s,bool undo)
    {
        var target=undo?s.Before:s.After;
        if(s.Kind!=Op.Proxy) {
            var p=CurrentPkg();
            if(p.Error||p.Running)throw new Stop("请先保存任务，从托盘完全退出 Codex。");
        }
        if(Read(s)!=(undo?s.After:s.Before))throw new Stop("状态已变化。");
        switch(s.Kind){
            case Op.Move: Package.Move(s.Extra,undo?s.After:s.Before,target); break;
            case Op.Proxy: Internet.Write(Proxy.Decode(target));break;
            case Op.Settings:case Op.Syntax:Settings.Edit(Settings.ConfigPath,s,undo);break;
            case Op.BaseUrl:
                if(target!=""&&!Rules.SafeBase(target))throw new Stop("不支持该入口。");
                Environment.SetEnvironmentVariable("OPENAI_BASE_URL",target==""?null:target,EnvironmentVariableTarget.User);
                break;
            default:throw new InvalidDataException();
        }
    }
    public bool Verify(Step s) {
        if(s.Kind==Op.Move) return CurrentPkg().Ready;
        if(s.Kind is Op.Settings or Op.Syntax)return !Settings.Inspect(Settings.ConfigPath).Error;
        if(s.Kind!=Op.Proxy)return true;
        var p=Internet.Read();
        return Network.Test(p.Enabled?p.Port:0).GetAwaiter().GetResult().Good;
    }
}
