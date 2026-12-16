# This test only inspects windows owned by the EXE it starts. It never clicks Apply.
[CmdletBinding()]
param([string]$Exe = (Join-Path $PSScriptRoot '..\out\win-x64\AYai-Codex-Rescue.exe'))
$ErrorActionPreference='Stop'
$Exe=(Resolve-Path -LiteralPath $Exe).Path
if ([IO.Path]::GetFileName($Exe) -ne 'AYai-Codex-Rescue.exe') { throw 'Unexpected exe name' }
Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class OwnWindows {
  private delegate bool Visitor(IntPtr w, IntPtr state);
  [DllImport("user32.dll")] private static extern bool EnumWindows(Visitor visit,IntPtr state);
  [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr w,out int id);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] private static extern int GetWindowText(IntPtr w,StringBuilder s,int len);
  [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr w,uint m,IntPtr a,IntPtr b);
  public static bool Check(int id,string title,bool close) {
      bool seen=false;
      EnumWindows(delegate(IntPtr w,IntPtr state){
          int proc;GetWindowThreadProcessId(w,out proc);
          if(proc!=id)return true;
          var text=new StringBuilder(512);
          GetWindowText(w,text,text.Capacity);
          if(text.ToString()==title){seen=true;if(close)PostMessage(w,0x0010,IntPtr.Zero,IntPtr.Zero);}
          return true;
      },IntPtr.Zero);
      return seen;
  }
}
'@
$title = 'AYai Codex ' + [char]0x6025 + [char]0x6551 + [char]0x7BB1
$restore = [string][char]0x6062 + [char]0x590D + [char]0x4E2D + [char]0x5FC3
foreach($mode in 'normal','restore') {
    $options=@{FilePath=$Exe;WindowStyle='Hidden';PassThru=$true}
    if($mode -eq 'restore'){$options['ArgumentList']='--restore'}
    $p=Start-Process @options
    $expected=if($mode -eq 'normal'){$title}else{$restore}
    $seen=$false
    for($i=0;$i -lt 90 -and -not $p.HasExited;$i++){
        if([OwnWindows]::Check($p.Id,$expected,$false)){$seen=$true;break}
        Start-Sleep -Milliseconds 200
    }
    if($mode -eq 'restore'){[void][OwnWindows]::Check($p.Id,$restore,$true);Start-Sleep -Milliseconds 400}
    [void][OwnWindows]::Check($p.Id,$title,$true)
    if(-not $p.WaitForExit(8000)){throw "Close timeout: $mode"}
    "Published GUI: $mode observed=$seen exit=$($p.ExitCode)"
    if(-not $seen -or $p.ExitCode -ne 0){throw "Unexpected GUI: $mode"}
}
