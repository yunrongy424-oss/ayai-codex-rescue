using System.Diagnostics;
using System.Security.Principal;
namespace AYai;

internal sealed record Package
{
    internal const string Family="OpenAI.Codex_2p2nqsd0c76g0";
    public string FullName {get;init;}="";
    public string DirectoryPath {get;init;}="";
    public string Version {get;init;}="";
    public string Root {get;init;}="";
    public bool CanMove {get;init;}
    public bool Ready {get;init;}
    public bool Error {get;init;}
    public bool Running {get;init;}
    public bool OtherVersion {get;init;}
    public bool Installed=>FullName.Length>0;
    public string Bundled => Path.Combine(DirectoryPath,"app","resources","codex.exe");
    public Step? Migration => CanMove && Regex.IsMatch(Root,@"^[D-Z]:$") && ValidName(FullName) ?new(Op.Move,Root,"C:",FullName):null;
    private static bool ValidName(string name)=> Regex.IsMatch(name,@"\AOpenAI\.Codex_[0-9.]+_(x64|arm64|x86|neutral)__2p2nqsd0c76g0\z",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
    private static string PowerShell => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),@"WindowsPowerShell\v1.0\powershell.exe");
    private const string Header="""
        $ErrorActionPreference='Stop'; $ProgressPreference='SilentlyContinue'
        [Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
        Import-Module ($PSHOME+'\Modules\Appx\Appx.psd1') -ErrorAction Stop
        $items=@(Get-AppxPackage -Name 'OpenAI.Codex' | Where-Object { $_.PackageFamilyName -eq 'OpenAI.Codex_2p2nqsd0c76g0' -and !$_.IsDevelopmentMode })
        if($items.Count -eq 0){'{}';exit 0}
        if($items.Count -ne 1){exit 24}
        $p=$items[0]
        $disk=[IO.Path]::GetPathRoot($p.InstallLocation).Substring(0,2).ToUpperInvariant()
        $vols=@()
        try {$vols=@(Get-AppxVolume | Where-Object { !$_.IsOffline })} catch {}
        """;
    private const string Query="""
        $can=($env:SystemDrive -eq 'C:' -and @($vols | Where-Object { $_.IsSystemVolume -and $_.PackageStorePath -like 'C:\*' }).Count -eq 1 -and @($vols | Where-Object { $_.PackageStorePath -like ($disk+'\*') }).Count -eq 1)
        $related=@(Get-Process -Name 'Codex','ChatGPT' -ErrorAction SilentlyContinue | Where-Object { $_.Path -like '*\WindowsApps\OpenAI.Codex_*__2p2nqsd0c76g0\app\*' })
        $old=@($related | Where-Object { !$_.Path.StartsWith($p.InstallLocation+'\',[StringComparison]::OrdinalIgnoreCase) })
        [PSCustomObject]@{FullName=$p.PackageFullName;DirectoryPath=$p.InstallLocation;Version=$p.Version.ToString();Root=$disk;CanMove=[bool]$can;Ready=[bool]($p.Status.ToString() -eq 'Ok' -and !$p.IsPartiallyStaged);Running=[bool]$related.Count;OtherVersion=[bool]$old.Count}|ConvertTo-Json -Compress
        """;
    static ProcessStartInfo Shell(string body,bool admin) {
        var psi=new ProcessStartInfo(PowerShell) {
            UseShellExecute=admin,CreateNoWindow=!admin, WindowStyle=ProcessWindowStyle.Hidden,
            WorkingDirectory=Environment.GetFolderPath(Environment.SpecialFolder.System)
        };
        if(admin) psi.Verb="runas";
        else {psi.RedirectStandardOutput=true;psi.RedirectStandardError=true;psi.StandardOutputEncoding=Encoding.UTF8;}
        foreach(var a in new[]{"-NoLogo","-NoProfile","-NonInteractive","-WindowStyle","Hidden","-Command",Header+"\n"+body}) psi.ArgumentList.Add(a);
        return psi;
    }
    internal static async Task<Package> Inspect()
    {
        try {
            using var proc=Process.Start(Shell(Query,false))!;
            Task<string> result=proc.StandardOutput.ReadToEndAsync();
            var errors=proc.StandardError.ReadToEndAsync();
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(12));
            try {await proc.WaitForExitAsync(timeout.Token);}
            catch(OperationCanceledException) {try{proc.Kill();}catch{}return new(){Error=true};}
            await errors;
            if(proc.ExitCode!=0) return new(){Error=true};
            var p=JsonSerializer.Deserialize<Package>(await result)!;
            if(p.Installed && (!ValidName(p.FullName)||!Regex.IsMatch(p.Root,"^[A-Z]:$") ||
               !Path.GetFileName(p.DirectoryPath).Equals(p.FullName,StringComparison.OrdinalIgnoreCase) ||
               !Path.GetPathRoot(p.DirectoryPath)!.StartsWith(p.Root,StringComparison.OrdinalIgnoreCase))) return new(){Error=true};
            return p;
        } catch {return new(){Error=true};}
    }
    internal static void Move(string name,string from,string to)
    {
        var sid=WindowsIdentity.GetCurrent().User?.Value??"";
        if(!ValidName(name)||!Regex.IsMatch(from,@"\A[C-Z]:\z")||!Regex.IsMatch(to,@"\A[C-Z]:\z")||
           !Regex.IsMatch(sid,@"\AS-[0-9-]+\z")||((from=="C:")== (to=="C:"))) throw new Stop("迁移目标无效。");
        // Only fixed app identity and validated drive letters reach this privileged operation.
        var body=$$"""
            if([Security.Principal.WindowsIdentity]::GetCurrent().User.Value -ne '{{sid}}'){exit 25}
            if($p.PackageFullName -ne '{{name}}' -or $disk -ne '{{from}}' -or $env:SystemDrive -ne 'C:'){exit 26}
            $dest=@($vols | Where-Object { $_.PackageStorePath -like '{{to}}\*' })
            if($dest.Count -ne 1 -or $dest[0].IsSystemVolume -ne ('{{to}}' -eq 'C:')){exit 27}
            if(@(Get-Process -Name 'Codex','ChatGPT' -ErrorAction SilentlyContinue | Where-Object { $_.Path -like '*\WindowsApps\OpenAI.Codex_*__2p2nqsd0c76g0\app\*' }).Count){exit 28}
            if([IO.DriveInfo]::new('{{to}}\').AvailableFreeSpace -lt 2GB){exit 29}
            try { Move-AppxPackage -Package $p.PackageFullName -Volume $dest[0] -Confirm:$false -ErrorAction Stop; exit 0 } catch { exit 30 }
            """;
        using var proc=Process.Start(Shell(body,true))!;
        // Never terminate an in-progress Windows deployment.
        proc.WaitForExit();
        if(proc.ExitCode!=0) throw new Stop(proc.ExitCode switch {
            25=>"请使用同一个 Windows 账户授权。",26=>"包版本或位置发生了变化。",
            27=>"目标不是已挂载的应用卷。",28=>"请先正常退出 Codex。",29=>"目标盘可用空间不足 2 GB。",
            _=>"Windows 未完成迁移。请使用系统设置里的应用修复选项。"});
    }
}
