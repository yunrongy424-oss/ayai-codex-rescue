using System.Windows;
using System.Windows.Controls;
using System.Diagnostics;
using System.Windows.Media;
namespace AYai;

public partial class MainWindow
{
    // Keep the irreversible steps (store install, sign-in) outside the repair transaction.
    internal sealed class Pane
    {
        internal Window Window;
        internal StackPanel Body=new();
        private readonly StackPanel actions=new(){Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new(0,18,0,0)};
        private readonly MainWindow host;
        internal Pane(MainWindow host,string title,string close="关闭")
        {
            this.host=host;
            Window=new Window{Owner=host,Title=title,Width=522,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,
                WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,Background=Brushes.White,FontFamily=host.FontFamily,FontSize=13,UseLayoutRounding=true};
            var area=new DockPanel{Margin=new(24,21,24,22)};
            var heading=Text(title,20,"#163C43",true);heading.Margin=new(0,0,0,11);
            DockPanel.SetDock(heading,Dock.Top);area.Children.Add(heading);
            DockPanel.SetDock(actions,Dock.Bottom);area.Children.Add(actions);
            var scroll=new ScrollViewer {Content=Body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,MaxHeight=Math.Clamp(SystemParameters.WorkArea.Height-206,230,560)};
            area.Children.Add(scroll);Window.Content=area;
            var cancel=host.Btn(close,Window.Close,"Ghost");cancel.IsCancel=true;actions.Children.Add(cancel);
        }
        internal void Para(string s,bool bold=false) {
            var t=Text(s,13,bold?"#173E43":"#4B6374",bold);
            t.LineHeight=22;t.Margin=new(0,bold?10:3,4,5);Body.Children.Add(t);
        }
        internal CheckBox Choice(string text,bool selected=false){
            var c=new CheckBox{Content=Text(text,13,"#153E45",true),IsChecked=selected,VerticalContentAlignment=VerticalAlignment.Center,Margin=new(0,11,5,4),Padding=new(5,0,0,0)};
            Body.Children.Add(c);return c;
        }
        internal Button Action(string label, Action act,bool primary=false,bool dismiss=true) {
            var b=host.Btn(label,()=>{if(dismiss)Window.Close();act();},primary?"Fill":"Ghost");b.Margin=new(8,0,0,0);
            actions.Children.Add(b);return b;
        }
        internal void Link(string label,Action action) {
            var b=host.Btn(label,action);b.Foreground=ColorOf("#00796D");b.HorizontalAlignment=HorizontalAlignment.Left;b.Padding=new(0,5,0,5);
            Body.Children.Add(b);
        }
        internal void Show()=>Window.ShowDialog();
    }
    private void Detail(int i) {
        var f=last?.Findings(CurrentUsage)[i];var p=new Pane(this,Names[i]);
        p.Para(f?.Caption??Descriptions[i],true);p.Para(f?.Detail??"请先执行一次检测。检测不会应用修复、更改安装盘或修改系统代理。");
        if(i==1||i==0)p.Link("打开 Windows 应用修复设置  →",AppOptions);
        if(i==2)p.Link("如何处理账户验证错误  →",()=>{p.Window.Close();Guide(Symptom.Auth);});
        if(i==6)p.Link("如何处理模型满载  →",()=>{p.Window.Close();Guide(Symptom.Capacity);});
        if(i is 4 or 5)p.Link("查看系统代理设置  →",NetworkOptions);
        if(i==7)p.Action("查看公告",OnlineStatus,true);
        else if(last==null)p.Action("开始检测",async ()=>await RunScan(),true);
        else if(i==1)p.Action("商店更新",Store,true);
        else if(i is 2 or 6)p.Action("打开 Codex",Launch,true);
        else p.Action("修复选项",Repair,true);
        p.Show();
    }
    private void Guide(Symptom kind)
    {
        if(CurrentUsage==Usage.Works && kind!=Symptom.Unknown)UsageBox.SelectedIndex=0;
        chosen=kind;
        SetScan(last);
        var p=new Pane(this,kind switch{Symptom.Capacity=>"模型已满载",Symptom.Quota=>"使用额度已达上限",Symptom.Auth=>"账户身份验证不可用",Symptom.Connection=>"一直在重新连接",_=>"还需更多信息"});
        switch(kind) {
            case Symptom.Capacity:
                p.Para("“Selected model is at capacity” 指向服务端容量，不等于账户额度用完。",true);
                p.Para("先保留当前对话，稍后重试。着急使用时，从官方应用的模型菜单改选其他可用模型。不会自动重发任务或替你改默认模型。");
                if(last?.Account.Visible is {Length:>0} list) p.Para("独立探针列出的选项："+string.Join("、",list.Take(7))+"。以客户端为准，列表不代表实时容量。");
                p.Para("不要仅因满载就迁盘、清空配置或切换网络。若多个模型持续报错，请保留时间和请求编号，联系官方支持。");
                p.Action("查看公告",OnlineStatus);p.Action("打开 Codex",Launch,true);break;
            case Symptom.Quota:
                p.Para("先查看官方应用显示的额度重置时间。套餐额度、工作区权限和服务器临时满载是不同情况。");
                p.Para("不会通过清空登录、迁盘或改代理来处理额度问题。");
                p.Action("打开 Codex",Launch,true);break;
            case Symptom.Auth:
                p.Para(last?.Account.Description??"桌面端没从本地 app-server 取得登录信息，不代表账号被封。",true);
                p.Para("1. 保存当前任务，从系统托盘完全退出 Codex，再重新打开。若提示登录，请在官方界面完成。");
                p.Para("2. 若检查显示非 C 盘安装或自定义模型入口，可在修复选项中处理。只改自己确认的项目。");
                p.Para("3. 如果服务仍未响应，打开 Windows 应用设置，选择该应用的「高级选项 → 修复」（如有），避免点“重置”。");
                p.Link("打开 Windows 应用设置  →",AppOptions);
                p.Action("重启并复检",Restart); AddCheckOrRepair(p);break;
            case Symptom.Connection:
                p.Para(last?.Link.Text??"先判断是连接超时、代理端口失效，还是服务器返回了具体错误。",true);
                p.Para("如果下一行是“Selected model is at capacity”，请走「模型已满载」，不需要改动本机网络。");
                p.Para("使用 VPN 时先保持原连接。按首页的实际使用情况选择，分别查看全局代理与 TUN 的建议。");
                p.Link("查看 VPN 使用建议  →",()=>{p.Window.Close();VpnClick(this,new RoutedEventArgs());});
                p.Link("查看 Windows 代理设置  →",NetworkOptions);AddCheckOrRepair(p);break;
            default:
                p.Para("这条提示还不足以确定原因。建议先运行检测，再从检测项目进入详细说明。");
                p.Para("如果需要协助，可导出脱敏报告。粘贴文本只在本次窗口中处理。");AddCheckOrRepair(p);break;
        }
        p.Show();
    }
    void AddCheckOrRepair(Pane p)
    {
        if(last==null)p.Action("开始检测",async ()=>await RunScan(),true);
        else p.Action("修复选项",Repair,true);
    }
    void Paste()
    {
        var p=new Pane(this,"识别报错文字");
        p.Para("仅在本地匹配文字。请不要粘贴访问令牌、密码或完整日志。");
        var box=new TextBox{MaxLength=2048,AcceptsReturn=true,Height=105,Padding=new(8),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,TextWrapping=TextWrapping.Wrap};
        p.Body.Children.Add(box);
        p.Action("识别报错",()=>{var kind=Rules.Classify(box.Text);box.Clear();Guide(kind);},true);
        p.Show();
    }
    private void Help()
    {
        var p=new Pane(this,"使用说明与隐私");
        p.Para("先检测，按需修复，再用真实对话确认。",true);
        p.Para("检测将查询 Windows 应用包、代理、用户级配置及官方服务。选中账户检查时，会运行官方桌面端自带的独立服务，按原有登录状态查询模型与额度。不读取聊天，不发送模型请求。");
        p.Para("自动匹配会从 Windows 代理、环境变量和已知本机代理客户端寻找 HTTP 或混合端口，最多验证 6 个候选。只有你确认的项目才写入。");
        p.Para("网络检测会访问 chatgpt.com、auth.openai.com、status.openai.com。服务会看到正常联网所需的网络信息。未接入第三方统计。");
        p.Para("还原点以当前 Windows 用户身份加密，仅在本机保留。每次可撤销最近一批仍匹配的修改。商店操作、登录操作和手动修改不在还原范围内。");
        p.Para("AYai Codex 急救箱 0.2.0 · 独立开源工具，非 OpenAI 官方出品。内含 Tomlyn（BSD-2-Clause），许可见随附说明。");
        p.Link("开源许可与第三方声明  →",()=>{
            using var file=typeof(MainWindow).Assembly.GetManifestResourceStream("AYai.Licenses");
            if(file==null)return;
            using var reader=new StreamReader(file);
            var info=new Window{Title="开源许可",Owner=p.Window,Width=620,Height=Math.Min(520,SystemParameters.WorkArea.Height-40),WindowStartupLocation=WindowStartupLocation.CenterOwner,
                Content=new TextBox{Text=reader.ReadToEnd(),TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,IsReadOnly=true,Padding=new(15)}};
            info.ShowDialog();
        });
        p.Link("查看 OpenAI 模型报错说明  ↗",()=>Open("https://help.openai.com/en/articles/10258669-troubleshooting-model-feature-access"));
        p.Link("前往阿杨ai源头的 Codex 排查教程（第三方）  ↗",()=>Open("https://aiytw.com/guide/codex-baocuo-403-denglu-shibai-jiejue"));
        p.Show();
    }
    internal void Recovery()
    {
        Backup? b;
        try {b=journal.Latest();}catch{Notify("还原点不可读","请确认使用的是创建还原点的 Windows 账户。");return;}
        var p=new Pane(this,"恢复中心","返回");
        if(b==null) {p.Para("还没有还原点。",true);p.Para("应用设置变更前会自动创建本地还原点。仅运行检测不会生成还原点。");}
        else {
            p.Para("最近一次修复 · "+b.When.ToString("yyyy-MM-dd HH:mm:ss"),true);
            foreach(var s in b.Steps)p.Para("撤销："+s.Label);
            p.Para("请先从托盘退出 Codex。若设置已被其他程序修改，将停止还原。逆向迁移也需要系统支持、原盘在线及管理员确认。");
            p.Action("确认还原",async()=>await Work("正在还原…","正在核对原始状态，请勿关闭窗口。",async()=>{
                var result=await Task.Run(()=>journal.Restore(b));last=null;
                Notify(result.Ok?"已还原":"还原未完成",result.Text);
            }),true);
        }
        p.Show();
    }
    void Repair()
    {
        if(last is not Scan scan)return;
        var p=new Pane(this,"选择修复项目","取消");
        bool blockDefault=CurrentUsage!=Usage.Unknown || chosen is Symptom.Capacity or Symptom.Quota ||scan.Account.Exhausted==true||scan.Status.Related;
        p.Para(blockDefault?"当前未预选任何改动。先按首页的 VPN 建议或官方提示排查，别同时改代理和安装盘。":"只修改勾选项。执行前会保存加密还原点，验证失败会尝试自动还原。");
        CheckBox? move=null,config=null,env=null;
        if(scan.App.Migration is Step m){
            move=p.Choice(m.Label,!blockDefault);
            p.Para("Windows 将移动应用及应用数据，不动项目目录。需从托盘退出 Codex 并同意系统授权。");
        } else p.Para(scan.App.Installed&&scan.App.Root=="C:"?"安装位置：已在 C 盘，无需迁移。":"当前应用包或系统卷不满足迁移条件。");
        if(scan.Config.Change is Step c){config=p.Choice(c.Label);p.Para(c.Kind==Op.Syntax?scan.Config.Text+"。只注释出错项，不重写整个文件。":"仅注释顶层模型入口和绑定的模型名，保留 MCP、项目信任、提供商定义和聊天。");}
        if(scan.Route.Change is Step e){env=p.Choice(e.Label);p.Para("这会影响当前用户其他读取该变量的应用，已打开的进程可能仍保留旧值。");}
        if((scan.Config.Error&&scan.Config.Change==null)||scan.Route.Pending)p.Para("配置读取异常或环境变量尚未刷新，请先手动检查。未自动重置配置或删除凭据。");
        p.Para("网络出口 · 当前 Windows 用户",true);
        p.Para("这里更改的是 Windows 手动代理，不是 VPN 的全局或 TUN 开关。VPN 正常时请保持原设置。");
        var options=new ComboBox {Margin=new(0,3,0,6),Height=33,VerticalContentAlignment=VerticalAlignment.Center};
        options.Items.Add("保持现有网络，不改代理");options.SelectedIndex=0;
        var port=new TextBox{Height=32,Padding=new(8,4,8,4),Width=102,MaxLength=5,VerticalContentAlignment=VerticalAlignment.Center};
        if(scan.CanProxy){
            options.Items.Add("使用已有的本机 HTTP / 混合代理端口");
            if(CurrentUsage==Usage.Unknown && scan.Link.Tunnel==TunnelEvidence.NoMatch && scan.LocalManual && scan.ConfirmedPortProblem)
                options.Items.Add("停用失效的本机手动代理，先测试直接连接");
            var hint=scan.Matches.FirstOrDefault(m=>m.Passed)?.Endpoint.Port ?? (scan.Hint>0?scan.Hint:scan.SystemProxy!.Port);
            if(hint>0)port.Text=hint.ToString();
            p.Body.Children.Add(options);
            var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,2,0,4),Visibility=Visibility.Collapsed};
            row.Children.Add(Text("代理地址   127.0.0.1 :   "));row.Children.Add(port);p.Body.Children.Add(row);
            options.SelectionChanged+=(_,_)=>row.Visibility=options.SelectedIndex==1?Visibility.Visible:Visibility.Collapsed;
            p.Para("修改会影响采用系统代理的其他应用。测试通过并应用后会暂时关闭自动检测，不改 VPN 或绕过列表。只使用你信任的代理，HTTPS 测试不通过时不写入。");
        } else p.Para("检测到管理策略、自动脚本、复杂代理或读取失败，仅允许手动处理。");
        if(scan.Account.Kind==AuthState.Login)p.Link("去官方应用登录  →",Launch);
        if(scan.App.Installed)p.Link("本地服务异常？正常重启 Codex 并复检  →",()=>{p.Window.Close();Restart();});
        p.Link("打开商店检查更新  →",Store);
        if(!scan.CanSelect){p.Para("没有可自动修复的选项，请查看对应检测项目的建议。");p.Show();return;}
        p.Action("核对改动",()=>{
            var list=new List<Step>();int? target=null;
            if(move?.IsChecked==true)list.Add(scan.App.Migration!);
            if(config?.IsChecked==true)list.Add(scan.Config.Change!);
            if(env?.IsChecked==true)list.Add(scan.Route.Change!);
            if(options.SelectedIndex>0){
                int number=0;
                if(options.SelectedIndex==1&&(!Regex.IsMatch(port.Text,@"^[1-9]\d{0,4}$")||!Rules.TryLocal(port.Text,out number))){
                    MessageBox.Show(p.Window,"请输入 1 到 65535 之间的本机 HTTP 端口。");return;}
                if(Proxy.ToStep(scan.SystemProxy!,number) is Step proxy){list.Add(proxy);target=number;}
            }
            if(list.Count==0){MessageBox.Show(p.Window,"未选择变更，或目标与现状一致。无需修复。");return;}
            var summary=string.Join("\n",list.Select(x=>"• "+x.Label))+
                (target==null?"":target==0?"\n将直接联网测试，停用当前手动代理。":$"\n将测试并应用 127.0.0.1:{target}，影响当前用户的系统代理。")+
                "\n\n请先保存工作。确认仅执行以上修改？";
            if(MessageBox.Show(p.Window,summary,"应用修复",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            p.Window.Close();_=RunRepair(list,target);
        },true,false);
        p.Show();
    }
    async Task RunRepair(List<Step> list,int? port,LocalEndpoint? expected=null)
    {
        bool applied=false;
        await Work("正在核对并修复…","可能弹出 Windows 授权提示，请勿关闭窗口。",async()=>{
            if(list.Any(s=>s.Kind!=Op.Proxy)) {
                var current=await Package.Inspect();
                if(current.Error||current.Running){
                    Notify("请先退出 Codex","请保存任务，右击系统托盘的 Codex 或 ChatGPT 图标，选择退出，再点修复。本次没有写入。");return;}
            }
            if(port!=null){
                if(expected!=null && !await Task.Run(()=>PortFinder.Read(Internet.Read()).Contains(expected))){
                    Notify("代理已变化","原客户端或已配置的端口发生变化，请重新匹配。本次没有写入。");return;
                }
                if(port>0&&!await Proxy.Listening(port.Value)){Notify("本机端口未响应","请先启动原代理软件并确认 HTTP 端口。本次没有写入。");return;}
                var link=await Network.Test(port);
                if(!link.Good) {Notify("新出口未通过预检",link.Text+"。本次没有写入，请先检查本机代理和网络。");return;}
            }
            if(expected!=null && !await Task.Run(()=>PortFinder.Read(Internet.Read()).Contains(expected))){
                Notify("出口已变化","验证期间端口发生变化，请重新检测。本次没有写入。");return;
            }
            var outcome=await Task.Run(()=>journal.Run(list));
            last=null;
            if(!outcome.Ok){Notify("修复未完成",outcome.Text);return;}
            applied=true;
            Headline.Text="正在复检运行环境…";
            checkedAccount=WithAccount.IsChecked==true;
            try { last=await Task.Run(()=>Scan.Run(checkedAccount)); }
            catch { /* The verified transaction is separate from this best-effort app recheck. */ }
        });
        if(applied)AfterRepair(list);
    }
    internal void AfterRepair(List<Step> done)
    {
        var p=new Pane(this,"已应用，等待实际收发验证","稍后验证");
        p.Para("已回读核对 "+done.Count+" 项改动",true);
        foreach(var step in done)p.Para("✓  "+step.Label);
        p.Para(last==null?"自动复检未完成，请再点「深度检测」。":last.Account.Description+"。"+last.Link.Text+"。");
        p.Para("请在 Codex 中亲自发一条消息，再回来确认。急救箱不会替你发消息。若未改善，可在首页恢复原始设置。");
        if(last?.App.Installed==true)p.Link("打开 Codex  →",Launch);
        p.Action("仍有问题",()=>{UsageBox.SelectedIndex=0;Guide(Symptom.Connection);});
        p.Action("已收到回复",()=>{chosen=Symptom.Unknown;UsageBox.SelectedIndex=(int)Usage.Works;SetScan(last);},true);
        p.Show();
    }
}
