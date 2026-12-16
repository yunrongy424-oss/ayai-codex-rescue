namespace AYai;

// The plan is a pure projection of the scan and the user's chosen symptom. It never applies a change.
internal sealed record SmartPlan(PortMatch? Match,bool SelectPort,bool SelectSyntax,bool AllowOptions,string Summary,string PortNote)
{
    internal static SmartPlan Build(Scan s,Usage usage,Symptom symptom)
    {
        bool problem=usage is Usage.BrowserOnly or Usage.GlobalStillFails || symptom==Symptom.Connection || s.ConfirmedPortProblem || !s.Link.AnyResponse;
        bool service=s.Status.Related||s.Account.Exhausted==true||symptom is Symptom.Capacity or Symptom.Quota;
        bool auth=s.Account.Kind==AuthState.Login || symptom==Symptom.Auth;
        bool works=usage==Usage.Works;
        bool block=works||service||s.NeedsWindows||s.App.Error;
        bool allowProxy=!block&&!auth&&!s.Link.ProxyChallenge&&s.CanProxy&&usage!=Usage.Neither;
        var good=s.Matches.Where(x=>x.Passed).ToArray();
        bool current=s.LocalManual&&good.Any(x=>x.Endpoint.Port==s.SystemProxy!.Port);
        // Changing WinINet cannot repair an explicit, unavailable process override.
        bool envDown=s.Hint>0&&s.Matches.Any(x=>x.Endpoint.Port==s.Hint&&!x.Listening);
        var match=allowProxy&&!current&&!envDown&&problem ? good.FirstOrDefault():null;
        bool chooseFile=!block&&s.Config.Change?.Kind==Op.Syntax;
        bool choosePort=match!=null && usage!=Usage.GlobalStillFails && good.Length==1 && !s.Config.Error && !s.Config.Custom && !s.Route.Other &&
            !(s.Link.Tunnel is TunnelEvidence.MatchingRoute or TunnelEvidence.Mixed && !s.ConfirmedPortProblem);
        string note=works?"已确认能正常收发，保留当前出口。":
            !s.CanProxy?"保留受管、自动脚本或复杂代理，不尝试替换。":
            s.Link.ProxyChallenge?"代理要求验证，请先在原客户端处理登录。":
            envDown?"环境变量中的代理未监听。请先核对原客户端端口；仅改系统代理可能无效。":
            current?"Windows 当前的代理已通过双站测试，保留原设置。":
            match!=null&&good.Length>1?"有多个可用端口，请核对来源后选择一个。不确定时保留原网络。":
            match!=null?"已找到双站验证通过的本机端口。确认来自你信任的客户端后再使用。":
            !s.Matched?"未测试其他端口，已保留原出口。":
            s.Matches.Length==0?"没有找到已知本机 HTTP 端口。VPN 也可能只用虚拟网卡，无需凭空创建端口。":
            good.Length>0?"候选端口可用；当前没有足够依据更改系统代理。":
            "没有候选同时通过两项 HTTPS 测试，不会写入。";
        string summary=works?"你已确认收发正常，无需修复。":
            service?"先处理官方服务、模型满载或用量问题，不改本机配置。":
            s.App.Error?"应用状态未读到，先核对 Windows 应用信息。":
            s.NeedsWindows?"请先用 Windows 修复或更新应用，不替换安装目录的文件。":
            chooseFile?"建议先隔离有语法错误的配置行，其他内容保持原样。":
            auth?"请先检查本地服务和登录状态，暂不调整代理。":
            choosePort?"找到一个匹配的本机代理。请核对后确认，未确认前不会写入。":
            match!=null?"有可用的代理选项，核对后按需选择。":
            s.Config.Error?"配置需要人工核对，已保留文件。":
            s.Config.Custom||s.Route.Other?"检测到自定义入口。只有要恢复官方入口时才勾选。":
            problem||usage==Usage.Neither?"暂不建议直接改写设置。请按下方 VPN 建议排查。":
            "未发现需要自动修改的项目。实际能否使用，以 Codex 收到回复为准。";
        return new(match,choosePort,chooseFile,!block,summary,note);
    }
    internal List<Step> Changes(Scan scan,bool config,bool env,PortMatch? selected)
    {
        var result=new List<Step>();
        if(!AllowOptions)return result;
        if(config&&scan.Config.Change is Step c)result.Add(c);
        if(env&&scan.Route.Change is Step e)result.Add(e);
        if(selected!=null && Match!=null && scan.CanProxy && scan.Matches.Contains(selected) && selected.Passed &&
           Proxy.ToStep(scan.SystemProxy!,selected.Endpoint.Port) is Step step)result.Add(step);
        return result;
    }
}
