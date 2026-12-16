using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using AYai;

internal static partial class Program
{
    static partial void TestUi(string[] args)
    {
        if(!args.Contains("--ui"))return;
        var application=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var window=new MainWindow {ShowInTaskbar=false,ShowActivated=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-20000,Top=30};
        var output=Path.GetFullPath(Path.Combine(Environment.CurrentDirectory,"out","qa"));
        Directory.CreateDirectory(output);
        window.Show(); window.UpdateLayout();
        Save(window,"welcome");
        Check(window.Rows.Children.Count==8 && !window.ExportBtn.IsEnabled,"WPF start with eight checks and no unsolicited scan");
        Check(window.MainLabel.Text=="一键智能修复" && window.AgainBtn.IsVisible && window.RestoreBtn.IsVisible,"three primary actions at startup");
        var pkg=new Package{Root="D:",FullName="OpenAI.Codex_1.0.0.0_x64__2p2nqsd0c76g0",CanMove=true,Ready=true,Version="1.0.0.0"};
        var s=new Scan(pkg,new SettingResult("未发现自定义顶层入口"),new BaseSetting(false,false,null),new Proxy(3,"127.0.0.1:7890"),false,7891,false,
            new Account(AuthState.Failed),new LinkResult(0,0,false,true),new PublicStatus(true),DateTimeOffset.Now);
        window.SetScan(UserCase()); Save(window,"user-case");
        Check(window.Headline.Text=="未发现明确故障" && window.MainLabel.Text=="查看检测建议","WPF partial response does not prompt for repair");
        window.UsageBox.SelectedIndex=(int)Usage.Works;Save(window,"vpn-working");
        Check(window.GlobalAdvice.Text=="保持现状" && window.TunAdvice.Text=="无需额外开启","working VPN advice visible");
        window.UsageBox.SelectedIndex=(int)Usage.BrowserOnly;
        Check(window.GlobalAdvice.Text=="可临时试用" && window.TunAdvice.Text=="暂不切换","web-only guidance updates live");
        window.UsageBox.SelectedIndex=(int)Usage.GlobalStillFails;Save(window,"vpn-second-step");
        Check(window.TunAdvice.Text=="未开启时可试用","TUN suggestion visible");
        Check(window.Headline.Text.Contains("重连") && window.MainLabel.Text=="一键智能修复","do not dismiss reported reconnects or offer a reset");
        window.UsageBox.SelectedIndex=(int)Usage.Neither;
        Check(window.Headline.Text.Contains("VPN") && window.GlobalAdvice.Text=="先检查 VPN 连接","web and app unavailable: start at VPN");
        window.UsageBox.SelectedIndex=0;
        Modal((Button)window.QuickRows.Children[1],"capacity-first","满载");
        window.UsageBox.SelectedIndex=(int)Usage.BrowserOnly;
        Check(window.GlobalAdvice.Text=="保持现状","capacity guidance survives reporting web-only connectivity");
        window.UsageBox.SelectedIndex=0;
        window.SetScan(s);Save(window,"simulated-result");
        Check(window.Headline.Text.Contains("1 项异常") && window.ExportBtn.IsEnabled,"WPF simulated results, counts and export");
        Check(!s.Report().Contains("127.0.0.1")&&!s.Report().Contains("OpenAI.Codex_"),"no package path or proxy address in export");
        static IEnumerable<T> Find<T>(DependencyObject obj) where T:DependencyObject
        {
            if(obj is T instance)yield return instance;
            foreach(var child in LogicalTreeHelper.GetChildren(obj).OfType<DependencyObject>())
                foreach(var item in Find<T>(child))yield return item;
        }
        void Modal(Button btn,string name,string title)
        {
            bool ok=false;
            window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{
                var dialog=application.Windows.OfType<Window>().FirstOrDefault(w=>w!=window&&w.IsVisible);
                if(dialog==null)return;
                try {
                    ok=dialog.Title.Contains(title);Save(dialog,name);
                    var apply=Find<Button>(dialog).FirstOrDefault(b=>b.Content?.ToString()?.StartsWith("确认应用")==true);
                    if(name=="smart-proxy"){
                        var choice=Find<ComboBox>(dialog).Single();
                        Check(choice.SelectedIndex==1 && apply?.IsEnabled==true,"preselected verified proxy with visible apply count");
                        choice.SelectedIndex=0;
                        Check(apply?.IsEnabled==false,"selecting keep disables apply");
                    }
                    if(name=="smart-keep")Check(apply==null,"healthy confirmation has no apply button");
                    if(name=="smart-file")Check(Find<CheckBox>(dialog).Single().IsChecked==true && apply!=null,"specific syntax plan is ready for review");
                } finally{dialog.Close();}
            }));
            btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(ok,"WPF dialog "+name);
        }
        Modal(window.VpnBtn,"vpn-advice","VPN");
        Modal(window.Btn("review",()=>window.Preview(s)),"repair-plan","智能修复方案");
        var example=UserCase() with {Matched=true,Files=FileState.Present,Matches=[new(new(7897,"HTTPS_PROXY"),true,200,200)]};
        window.SetScan(example);window.UsageBox.SelectedIndex=(int)Usage.BrowserOnly;
        window.WithAccount.IsChecked=false;
        Modal(window.MainBtn,"smart-proxy","智能修复方案");
        window.UsageBox.SelectedIndex=(int)Usage.Works;
        Modal(window.Btn("works",()=>window.Preview(example)),"smart-keep","智能修复方案");
        window.UsageBox.SelectedIndex=0;
        var syntax=example with{Config=new("config.toml 第 1 行格式有误，可隔离",Change:new(Op.Syntax,"a","b","[0]"),Error:true)};
        window.SetScan(syntax); Modal(window.Btn("config",()=>window.Preview(syntax)),"smart-file","智能修复方案");
        Modal(window.Btn("confirm result",()=>window.AfterRepair([syntax.Config.Change!])),"after-repair","实际收发验证");
        window.SetScan(s);
        Modal((Button)window.QuickRows.Children[0],"auth","账户");
        Modal((Button)window.QuickRows.Children[1],"capacity","满载");
        Modal((Button)window.QuickRows.Children[2],"network","重新连接");
        Modal(window.PasteBtn,"paste","报错文字");
        Modal(window.RestoreBtn,"recovery","恢复中心");
        window.Width=884;window.Height=590;Save(window,"small-screen");
        Check(window.ActualWidth<=884,"WPF minimum window layout");
        if(args.Contains("--make-icon")) MakeIcon(Path.GetFullPath("src/art/rescue.ico"));
        window.Close();application.Shutdown();
        void Save(Window w,string label){
            w.UpdateLayout();var el=(FrameworkElement)w.Content;
            var bmp=new RenderTargetBitmap((int)Math.Ceiling(el.ActualWidth),(int)Math.Ceiling(el.ActualHeight),96,96,PixelFormats.Pbgra32);
            var visual=new DrawingVisual();
            using(var ctx=visual.RenderOpen()){
                var rect=new Rect(0,0,el.ActualWidth,el.ActualHeight);
                ctx.DrawRectangle(w.Background,null,rect);
                ctx.DrawRectangle(new VisualBrush(el){Stretch=Stretch.None,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top},null,rect);
            }
            bmp.Render(visual);
            using var f=File.Create(Path.Combine(output,label+".png"));var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bmp));encoder.Save(f);
        }
    }
    static void MakeIcon(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var visual=new DrawingVisual();
        using(var ctx=visual.RenderOpen()){
            ctx.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(0,126,113)),null,new Rect(4,4,248,248),67,67);
            var pen=new Pen(Brushes.White,18){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            ctx.DrawGeometry(null,pen,Geometry.Parse("M43,130 L81,130 L108,65 L150,194 L176,130 L213,130"));
        }
        int[] sizes=[16,24,32,48,64,128,256];var data=new List<byte[]>();
        foreach(int n in sizes){
            var bmp=new RenderTargetBitmap(n,n,96.0*n/256,96.0*n/256,PixelFormats.Pbgra32);bmp.Render(visual);
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using var ms=new MemoryStream();enc.Save(ms);data.Add(ms.ToArray());
        }
        using var bw=new BinaryWriter(File.Create(path));
        bw.Write((ushort)0);bw.Write((ushort)1);bw.Write((ushort)sizes.Length);int offset=6+16*sizes.Length;
        for(int i=0;i<sizes.Length;i++){
            bw.Write((byte)sizes[i]);bw.Write((byte)sizes[i]);bw.Write((ushort)0);bw.Write((ushort)1);bw.Write((ushort)32);
            bw.Write(data[i].Length);bw.Write(offset);offset+=data[i].Length;
        }
        foreach(var d in data)bw.Write(d);
    }
}
