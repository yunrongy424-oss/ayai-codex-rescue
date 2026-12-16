global using System.IO;
global using System.Net.Http;
global using System.Text;
global using System.Text.Json;
global using System.Text.RegularExpressions;
namespace AYai;

internal static class Entry
{
    [STAThread] static int Main(string[] args)
    {
        try {
            if(args.Length==2 && args[0]=="--verify-rollback") return RecoveryCheck.Run(args[1]);
            if(args.Length is 2 or 3 && args[0] is "--report" or "--smart-report") {
                if(!args[1].EndsWith(".txt",StringComparison.OrdinalIgnoreCase) ||
                    (args.Length==3 && args[2]!="--without-account"))return 2;
                var path=Path.GetFullPath(args[1]);
                if(!Settings.SafePath(path)||File.Exists(path)) return 3;
                var result=Scan.Run(args.Length==2,args[0]=="--smart-report").GetAwaiter().GetResult();
                using var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
                file.Write(Encoding.UTF8.GetBytes(result.Report()));return 0;
            }
            if(args.Length!=0 && !args.SequenceEqual(new[]{"--restore"}))return 2;
            using var gate=new Mutex(true,@"Local\AYai-Codex-Rescue-0.1",out bool first);
            if(!first) {
                System.Windows.MessageBox.Show("急救箱已经打开，请切换到原窗口。","AYai Codex 急救箱"); return 4;
            }
            var application=new System.Windows.Application();
            var main=new MainWindow();
            if(args.Length>0) main.Loaded+=(_,_)=>main.Dispatcher.InvokeAsync(main.Recovery);
            int code=application.Run(main);
            gate.ReleaseMutex();return code;
        } catch {
            if(args.Length==0)System.Windows.MessageBox.Show("启动失败。请确认系统为 Windows x64，并将工具放在本地可用目录。","AYai Codex 急救箱");
            return 1;
        }
    }
}
