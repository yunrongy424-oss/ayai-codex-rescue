using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Diagnostics;
using System.Windows.Input;
using Microsoft.Win32;
using Brush=System.Windows.Media.Brush;

namespace AYai;

public partial class MainWindow:Window
{
    private Scan? last;
    private bool busy;
    private Symptom chosen;
    internal readonly Journal journal;
    static readonly string[] Names=["安装位置","应用与更新","账户与服务","本地配置","网络出口","连接测试","模型与额度","官方状态"];
    static readonly string[] Icons=["\uE7F1","\uE895","\uE77B","\uE713","\uE774","\uE968","\uE8A0","\uE753"];
    static readonly string[] Descriptions=["Codex 所在磁盘与迁移条件","桌面应用包和运行版本","本地 app-server 响应与登录状态","自定义模型入口和环境变量","自动匹配本机 HTTP / 混合代理","DNS、HTTPS 和 WebSocket 握手","可见模型和使用额度窗口","OpenAI 公告与服务中断"];
    static Brush ColorOf(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;
    internal MainWindow()
    {
        InitializeComponent();
        Height=Math.Min(Height,SystemParameters.WorkArea.Height-8);
        journal=new Journal(new WindowsChanges(),Journal.Location);
        UsageBox.SelectedIndex=0;
        Quick("账户身份验证不可用","本地 app-server 异常", "\uE72E",Symptom.Auth,"#B06C21","#FFF2DF");
        Quick("模型已满载","Selected model is at capacity", "\uE916",Symptom.Capacity,"#6259AD","#F0EEFF");
        Quick("一直在重新连接","检查代理与网络出口", "\uE839",Symptom.Connection,"#0C8177","#E1F5F1");
        Shortcut("打开 Codex","\uE8A7",Launch);
        Shortcut("商店更新","\uE719",Store);
        Shortcut("网络设置","\uE774",NetworkOptions);
        Shortcut("官方状态","\uE946",OnlineStatus);
        SetScan(null);
        Closing+=(_,e)=>{if(busy)e.Cancel=true;};
    }
    internal Button Btn(string content,Action action,string style="Plain")
    {
        Button b=new(){Content=content,Style=(Style)FindResource(style)};
        b.Click+=(_,_)=>{if(!busy)action();};
        return b;
    }
    private TextBlock Glyph(string ch,double size=15) => new(){Text=ch,FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=size,VerticalAlignment=VerticalAlignment.Center};
    internal static TextBlock Text(string text,double size=13,string color="#425B6B",bool strong=false)=> new(){
        Text=text,FontSize=size,Foreground=ColorOf(color),TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center,
        FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal
    };
    void Quick(string title,string sub,string icon,Symptom which,string color,string bg)
    {
        var b=Btn("",()=>Guide(which)); b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Padding=new(3,7,3,7);
        var panel=new DockPanel();
        var g=Glyph(icon,16);g.Foreground=ColorOf(color);
        var tile=new Border{Width=35,Height=35,CornerRadius=new(10),Background=ColorOf(bg),Child=g,Margin=new(0,0,11,0),VerticalAlignment=VerticalAlignment.Center};
        g.HorizontalAlignment=HorizontalAlignment.Center;panel.Children.Add(tile);
        var arrow=Glyph("\uE76C",11);arrow.Foreground=ColorOf("#7B90A0");DockPanel.SetDock(arrow,Dock.Right);panel.Children.Add(arrow);
        var lines=new StackPanel{VerticalAlignment=VerticalAlignment.Center};lines.Children.Add(Text(title,13,"#213B4D",true));
        var t=Text(sub,11.5,"#657A8C");t.Margin=new(0,3,0,0);lines.Children.Add(t);
        panel.Children.Add(lines); b.Content=panel;QuickRows.Children.Add(b);
        System.Windows.Automation.AutomationProperties.SetName(b,title);
    }
    void Shortcut(string title,string glyph,Action action)
    {
        var b=Btn("",action,"Ghost");b.Margin=new(3);b.Padding=new(4,9,4,9);
        var panel=new StackPanel{Orientation=Orientation.Horizontal};
        var icon=Glyph(glyph,14);icon.Margin=new(0,0,7,0);icon.Foreground=ColorOf("#227B77");
        panel.Children.Add(icon);panel.Children.Add(Text(title,12.5,"#304D5B"));
        b.Content=panel;Shortcuts.Children.Add(b);
        System.Windows.Automation.AutomationProperties.SetName(b,title);
    }
    private void Row(int i,Finding? data)
    {
        var b=Btn("",()=>Detail(i));b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Padding=new(4,0,4,0);b.MinHeight=43;
        var dock=new DockPanel();
        var icon=Glyph(Icons[i],16);icon.Foreground=ColorOf("#547284");icon.Width=27;dock.Children.Add(icon);
        var name=Text(Names[i],13,"#203C4C",true);name.Width=96;dock.Children.Add(name);
        var arrow=Glyph("\uE76C",10);arrow.Foreground=ColorOf("#99AAB6");arrow.Margin=new(9,0,0,0);
        DockPanel.SetDock(arrow,Dock.Right);dock.Children.Add(arrow);
        var palette=data?.Level switch{
            Level.Good=>("#E6F6EF","#137555"), Level.Error=>("#FDEBE9","#B4433F"),
            Level.Attention=>("#FFF3E1","#935714"),_=>("#F0F4F7","#647888")};
        var state=Text(data?.State??"待检测",11.5,palette.Item2);
        var pill=new Border{CornerRadius=new(6),Background=ColorOf(palette.Item1),Padding=new(8,4,8,4),VerticalAlignment=VerticalAlignment.Center,Child=state};
        DockPanel.SetDock(pill,Dock.Right);dock.Children.Add(pill);
        var text=Text(data?.Caption??Descriptions[i],12.5,"#5C7384");text.Margin=new(0,3,6,3);dock.Children.Add(text);
        b.Content=dock;
        Rows.Children.Add(new Border{Child=b,BorderThickness=new(0,1,0,0),BorderBrush=ColorOf("#EDF1F4")});
        System.Windows.Automation.AutomationProperties.SetName(b,Names[i]+"，"+text.Text+"，"+state.Text);
    }
    internal void SetScan(Scan? scan)
    {
        last=scan; var findings=scan?.Findings(CurrentUsage);
        Rows.Children.Clear();
        for(int i=0;i<8;i++)Row(i,findings?[i]);
        ExportBtn.IsEnabled=scan!=null;
        WithAccount.Visibility=Visibility.Visible;
        When.Text=scan==null?"8 项检查":"本次检测  "+scan.Time.ToString("HH:mm:ss");
        int failed=findings?.Count(x=>x.Level==Level.Error)??0;
        int attention=findings?.Count(x=>x.Level==Level.Attention)??0;
        bool vpnTrouble=CurrentUsage is Usage.BrowserOnly or Usage.GlobalStillFails or Usage.Neither;
        bool review=scan!=null&&(CurrentUsage==Usage.Works||chosen is Symptom.Capacity or Symptom.Quota||
            failed==0 && !vpnTrouble && !scan.Config.Custom && !scan.Route.Other && scan.App.Migration==null);
        MainLabel.Text=review?"查看检测建议":"一键智能修复";
        MainGlyph.Text=review?"\uE946":"\uE90F";
        Headline.Text=scan==null?"检查 Codex 连接与配置":failed>0?$"发现 {failed} 项异常":
            chosen==Symptom.Capacity?"模型满载，保留当前网络":chosen==Symptom.Quota?"请先核对使用额度":
            CurrentUsage==Usage.Neither?"先检查 VPN 连接":vpnTrouble?"排查 Codex 重连":
            attention>0?$"有 {attention} 项需要确认":"未发现明确故障";
        Subline.Text=scan==null?"保持 VPN 在线，自动匹配本机端口、检查应用文件和 VPN。确认后才修改。":
            CurrentUsage==Usage.Works?"你已确认能正常收发。保留当前网络，不必为匿名探测结果做修复。":
            chosen is Symptom.Capacity or Symptom.Quota?"先核对官方提示。切换网络或迁盘不会增加容量或额度。":
            scan.Status.Related?"官方服务有异常，建议先查看公告，暂缓本地修改。":
            scan.Account.Exhausted==true?"额度窗口已达上限，请先核对官方应用中的重置时间。":
            scan.Account.Kind==AuthState.Login?"本地服务已响应，请先打开 Codex 完成登录。":
            scan.Config.Change?.Kind==Op.Syntax?"有可隔离的配置错误。请先保存工作，再核对修复方案。":
            SmartPlan.Build(scan,CurrentUsage,chosen).Match!=null?"找到通过测试的本机代理。请查看匹配结果，确认后再应用。":
            scan.ConfirmedPortProblem?"配置中的本机代理端口未响应，请核对 VPN 客户端。":
            vpnTrouble?"请看下方 VPN 建议。每次只调整一项，在 Codex 里确认是否收到回复。":
            scan.App.Migration!=null?"可迁回 C 盘。确认修复前，请保存任务并退出 Codex。":
            "网页探测仅供参考。Codex 能正常收发时，无需调整网络。";
        RefreshTip();
    }
    private bool checkedAccount;
    private Usage CurrentUsage => UsageBox.SelectedIndex<0?Usage.Unknown:(Usage)UsageBox.SelectedIndex;
    private void RefreshTip()
    {
        var tip=VpnTip.For(last,CurrentUsage,chosen);
        GlobalAdvice.Text=tip.Global;TunAdvice.Text=tip.Tun;
        VpnBar.ToolTip=tip.Reason;
    }
    private void UsageChanged(object sender,SelectionChangedEventArgs e)
    {
        if(!IsInitialized || busy)return;
        if(CurrentUsage is Usage.Unknown or Usage.Works)chosen=Symptom.Unknown;
        else if(chosen==Symptom.Unknown)chosen=Symptom.Connection;
        SetScan(last);
    }
    private void VpnClick(object sender,RoutedEventArgs e)
    {
        var tip=VpnTip.For(last,CurrentUsage,chosen);
        var p=new Pane(this,"VPN 使用建议");
        p.Para("全局代理："+tip.Global+"　　虚拟网卡："+tip.Tun,true);
        p.Para(tip.Reason);
        if(last is Scan s){
            p.Para("本次网络检查",true);
            p.Para(s.Findings(CurrentUsage).Single(x=>x.Name=="网络出口").Caption+"。"+TunnelCheck.Describe(s.Link.Tunnel));
            p.Para(s.Link.Text+"。"+s.Link.Details);
        }
        p.Para("如何验证",true);
        p.Para("保持 VPN 在线，在 Codex 里发一条简短消息。把首页下拉框改为实际结果，建议会随之更新。可以收发就不用动。");
        p.Para("全局是 VPN 客户端的分流模式，TUN 是虚拟网卡，Windows 系统代理又是另一项设置。系统路由只能作参考，无法据此断言某个应用的实际出口。");
        p.Para("如需尝试，每次只改一项并复测。它们可能影响其他程序，仅在设备允许时操作，无改善就恢复原设置。急救箱不会代开 VPN 或安装驱动。");
        p.Action("打开 Codex",Launch);
        p.Action("重新检测",async()=>await RunScan(),true);
        p.Show();
    }
    async Task Work(string heading,string detail,Func<Task> action)
    {
        if(busy)return;
        busy=true;
        VpnBar.IsEnabled=MainBtn.IsEnabled=AgainBtn.IsEnabled=WithAccount.IsEnabled=RestoreBtn.IsEnabled=ExportBtn.IsEnabled=PasteBtn.IsEnabled=QuickRows.IsEnabled=Rows.IsEnabled=Shortcuts.IsEnabled=false;
        Headline.Text=heading; Subline.Text=detail;Progress.Visibility=Visibility.Visible;
        try{await action();}
        catch { Notify("操作未完成","遇到系统或文件访问错误。请检查权限与配置，必要时在恢复中心核对还原点。"); }
        finally {
            busy=false;Progress.Visibility=Visibility.Collapsed;
            VpnBar.IsEnabled=MainBtn.IsEnabled=AgainBtn.IsEnabled=WithAccount.IsEnabled=RestoreBtn.IsEnabled=PasteBtn.IsEnabled=QuickRows.IsEnabled=Rows.IsEnabled=Shortcuts.IsEnabled=true;
            SetScan(last);
        }
    }
    internal async Task<bool> RunScan()
    {
        bool completed=false;
        await Work("正在检查连接与配置…","匹配本机端口、检查 Codex 文件和 VPN。只做检测，不发送消息。",async()=>{
            bool account=WithAccount.IsChecked==true;
            bool match=CurrentUsage!=Usage.Works && chosen is not (Symptom.Capacity or Symptom.Quota);
            last=await Task.Run(()=>Scan.Run(account,match));
            checkedAccount=account;
            completed=true;
        });
        return completed;
    }
    private async void MainClick(object s,RoutedEventArgs e)
    {
        if(busy)return;
        bool refresh=last==null || DateTimeOffset.Now-last.Time>TimeSpan.FromMinutes(2) ||
            checkedAccount!=(WithAccount.IsChecked==true) || (!last.Matched && last.CanProxy && CurrentUsage!=Usage.Works && chosen is not (Symptom.Capacity or Symptom.Quota));
        if(refresh && !await RunScan())return;
        if(last!=null)Preview(last);
    }
    private async void AgainClick(object s,RoutedEventArgs e)=>await RunScan();
    private void RestoreClick(object s,RoutedEventArgs e)=>Recovery();
    private void HelpClick(object s,RoutedEventArgs e){if(!busy)Help();}
    private void PasteClick(object s,RoutedEventArgs e)=>Paste();
    private void ExportClick(object s,RoutedEventArgs e) {
        if(last==null)return;
        var dialog=new SaveFileDialog{Title="导出脱敏检查报告",Filter="文本报告 (*.txt)|*.txt",FileName=$"AYai-Codex-{DateTime.Now:yyyyMMdd-HHmmss}.txt",AddExtension=true};
        if(dialog.ShowDialog(this)!=true)return;
        try{File.WriteAllText(dialog.FileName,last.Report(chosen,CurrentUsage),new UTF8Encoding(true));Notify("报告已保存","报告不包含邮箱、密钥、完整路径、代理地址或粘贴的原始报错。");}
        catch{Notify("保存失败","请选择有写入权限的位置。");}
    }
    internal void Notify(string title,string message)=>MessageBox.Show(this,message,title,MessageBoxButton.OK,MessageBoxImage.Information);
    void Open(string url)
    {
        try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}catch{Notify("打开失败","系统未提供相应的打开方式。");}
    }
    void Launch() {
        try{Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe")){UseShellExecute=false,Arguments=@"shell:AppsFolder\"+Package.Family+"!App"});}
        catch{Notify("未能打开 Codex","请检查应用是否安装，或从开始菜单打开。");}
    }
    private async void Restart()
    {
        var agreed=MessageBox.Show(this,
            "请先保存工作，确保没有任务运行。急救箱将请求正常关闭当前用户的 Codex 桌面窗口，再启动官方应用并复检。\n\n如果应用仍在托盘，请手动退出。不会强制结束进程、清除登录或发送消息。",
            "重启并复检",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No);
        if(agreed!=MessageBoxResult.Yes)return;
        await Work("正在等待 Codex 退出…","若应用留在托盘，请右击它并选择退出。不会强制结束进程。",async()=>{
            var package=await Package.Inspect();
            if(!package.Installed){Notify("没有找到应用","请在商店核对桌面应用的安装状态。");return;}
            if(package.Running){
                foreach(var title in new[]{"ChatGPT","Codex"})
                    foreach(var proc in Process.GetProcessesByName(title))using(proc) {
                        try {
                            var expected=Path.Combine(package.DirectoryPath,"app",title+".exe");
                            if(proc.MainWindowHandle!=IntPtr.Zero&&string.Equals(proc.MainModule?.FileName,expected,StringComparison.OrdinalIgnoreCase))
                                proc.CloseMainWindow();
                        } catch { /* Never terminate processes or elevate for a restart. */ }
                    }
                var until=DateTime.UtcNow.AddSeconds(26);
                do {await Task.Delay(1500);package=await Package.Inspect();}while(package.Running && DateTime.UtcNow<until);
                if(!package.Installed||package.Running){Notify("尚未完全退出","请手动从托盘退出 Codex，然后重试。");return;}
            }
            Headline.Text="正在启动并复检…";Subline.Text="只检查服务响应和连接，不自动提交任何对话。";
            Launch();await Task.Delay(3500);
            bool include=WithAccount.IsChecked==true;
            last=await Task.Run(()=>Scan.Run(include));
            Notify("复检已完成",last.Account.Description+"。\n"+(last.App.Running?"请在官方界面检查原报错是否消失，并手动发送测试消息。":"尚未确认桌面窗口已启动，请从开始菜单打开。"));
        });
    }
    void OnlineStatus()=>Open("https://status.openai.com/");
    void Store()=>Open("ms-windows-store://pdp/?ProductId=9PLM9XGG6VKS");
    void AppOptions()=>Open("ms-settings:appsfeatures");
    void NetworkOptions()=>Open("ms-settings:network-proxy");
}
