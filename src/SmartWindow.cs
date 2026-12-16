using System.Windows;
using System.Windows.Controls;

namespace AYai;
public partial class MainWindow
{
    internal void Preview(Scan scan)
    {
        var plan=SmartPlan.Build(scan,CurrentUsage,chosen);
        var tip=VpnTip.For(scan,CurrentUsage,chosen);
        var p=new Pane(this,"智能修复方案","返回");
        p.Window.Width=Math.Min(566,SystemParameters.WorkArea.Width-20);
        void Block(string number,string title,string status)
        {
            var row=new DockPanel{Margin=new(0,14,4,4)};
            var state=Text(status,12,"#12796E",true);
            DockPanel.SetDock(state,Dock.Right);row.Children.Add(state);
            row.Children.Add(Text(number+"    "+title,14,"#173D49",true));
            p.Body.Children.Add(row);
        }
        void Note(string value)
        {
            var t=Text(value,12.5,"#4F6878");t.LineHeight=20;t.Margin=new(0,2,5,2);p.Body.Children.Add(t);
        }
        void Banner(string label)
        {
            var t=Text(label,13,"#125951",true);t.LineHeight=21;
            p.Body.Children.Add(new Border{Background=ColorOf("#E7F6F2"),CornerRadius=new(9),Padding=new(13,10,13,10),Margin=new(0,0,5,0),Child=t});
        }
        Banner(plan.Summary);
        int passed=scan.Matches.Count(x=>x.Passed);
        Block("01","代理端口",scan.Matched?$"{passed} / {scan.Matches.Length} 通过":"沿用当前线路");
        Note(plan.PortNote);
        ComboBox? ports=null;
        var valid=scan.Matches.Where(m=>m.Passed).ToArray();
        if(plan.Match!=null){
            ports=new ComboBox{Height=34,Margin=new(0,5,6,4),VerticalContentAlignment=VerticalAlignment.Center,FontSize=13};
            System.Windows.Automation.AutomationProperties.SetName(ports,"Windows 手动代理方案");
            ports.Items.Add("保留原出口，不调整 Windows 代理");
            foreach(var m in valid)ports.Items.Add($"使用 127.0.0.1:{m.Endpoint.Port}   ·   {m.Endpoint.Source}   ·   两项验证通过");
            ports.SelectedIndex=plan.SelectPort?Array.IndexOf(valid,plan.Match)+1:0;
            p.Body.Children.Add(ports);
            Note("将修改当前用户的 Windows 手动代理，暂时关闭自动检测，影响依赖它的其他应用。不改环境代理、VPN 或例外列表。");
        }
        else if(scan.Matches.Length>0)
            Note(string.Join("\n",scan.Matches.Select(m=>m.Caption)));
        if(CurrentUsage==Usage.Unknown && chosen==Symptom.Unknown && plan.AllowOptions && !scan.Config.Error && scan.Account.Kind!=AuthState.Login)
            p.Link("只有网页能用，Codex 一直重连？按此情况判断  →",()=>{
                p.Window.Close();UsageBox.SelectedIndex=(int)Usage.BrowserOnly;Preview(scan);
            });

        Block("02","Codex 文件与配置",scan.NeedsWindows?"检查应用":scan.Config.Error?"配置待核对":
            scan.Config.Custom||scan.Route.Other?"自定义入口":scan.Files==FileState.Present?"核心文件存在":"需核实");
        CheckBox? config=null,env=null;
        if(scan.NeedsWindows||scan.App.Error){
            Note(scan.Findings(CurrentUsage)[1].Caption+"。"+AppFiles.Detail(scan.Files));
            Note("优先使用系统的「修复」（如有），不要点「重置」。急救箱不会覆盖安装文件。");
            if(scan.App.Installed)p.Link("打开 Windows 应用设置  →",AppOptions);
            p.Link("去商店查看更新  →",Store);
        } else {
            Note(scan.Config.Text+"。"+(scan.App.Migration!=null?"如需迁盘可在手动选项中选择。":""));
            if(plan.AllowOptions && scan.Config.Change is Step edit){
                config=p.Choice(edit.Label,plan.SelectSyntax);
                Note(edit.Kind==Op.Syntax?"只注释出错的顶层模型选项，保留原文。应用前备份还原信息，再验证整份 TOML。":"如果你主动使用其他服务，请保留原配置。勾选会停用自定义入口和关联模型。");
            }
            if(plan.AllowOptions && scan.Route.Change is Step change){
                env=p.Choice(change.Label);
                Note("仅在明确恢复官方入口时勾选；影响当前用户的其他程序，已打开的终端可能仍保留旧值。");
            }
            if(scan.Route.Pending)Note("当前进程与用户入口不一致，请核对环境变量后重新打开应用。");
            if(config!=null||env!=null)Note("修改配置前请保存工作，从托盘退出 Codex。不会关闭任务或清空聊天。");
            if(scan.Account.Kind==AuthState.Login||chosen==Symptom.Auth)
                p.Link("查看登录与本地服务修复步骤  →",()=>{p.Window.Close();Guide(Symptom.Auth);});
        }
        Block("03","VPN 与虚拟网卡",scan.Adapter==""?"按需判断":scan.Adapter);
        Note($"全局代理：{tip.Global}　　TUN：{tip.Tun}");
        Note(tip.Reason);
        Note(TunnelCheck.Describe(scan.Link.Tunnel));
        if(plan.AllowOptions)p.Link("手动选项：指定端口、迁回 C 盘等  →",()=>{p.Window.Close();Repair();});
        if(scan.App.Installed)p.Action("打开 Codex",Launch);
        if(ports!=null||config!=null||env!=null){
            Note("仅执行所选项。应用前建立加密还原点，回读失败会尝试还原。修改后请在 Codex 中实际收发。");
            PortMatch? Selected()=>ports is {SelectedIndex:>0}?valid[ports.SelectedIndex-1]:null;
            List<Step> List()=>plan.Changes(scan,config?.IsChecked==true,env?.IsChecked==true,Selected());
            var apply=p.Action("确认应用",()=>{
                var list=List();
                if(list.Count==0)return;
                var target=Selected()?.Endpoint;
                p.Window.Close();
                _=RunRepair(list,target?.Port,target);
            },true,false);
            void Refresh(){
                int count=List().Count;
                apply.Content=count==0?"未选择改动":$"确认应用 {count} 项";
                apply.IsEnabled=count>0;
            }
            if(ports!=null)ports.SelectionChanged+=(_,_)=>Refresh();
            if(config!=null)config.Click+=(_,_)=>Refresh();
            if(env!=null)env.Click+=(_,_)=>Refresh();
            Refresh();
        }
        else p.Action("重新检测",async()=>await RunScan(),true);
        p.Show();
    }
}
