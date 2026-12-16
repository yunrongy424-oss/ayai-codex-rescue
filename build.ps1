[CmdletBinding()]
param([switch]$Test, [switch]$Publish)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    if (-not [Environment]::Is64BitOperatingSystem) {throw 'Windows x64 required'}
    function Invoke-Build([string[]]$Items) {
        & dotnet @Items
        if ($LASTEXITCODE -ne 0) {throw "dotnet failed ($LASTEXITCODE): $Items"}
    }
    Invoke-Build @('restore','src','--locked-mode')
    Invoke-Build @('build','src','--no-restore','-c','Release','-v:q')
    if ($Test) {
        Invoke-Build @('run','--project','tests','-c','Release','--','--ui')
    }
    if ($Publish) {
        Invoke-Build @('publish','src','-c','Release','-r','win-x64','--self-contained','true','-p:PublishSingleFile=true','-p:IncludeNativeLibrariesForSelfExtract=true','-p:EnableCompressionInSingleFile=true','-p:DebugType=None','-p:RestoreLockedMode=true','-o','out\win-x64')
        $exe = Join-Path $PSScriptRoot 'out\win-x64\AYai-Codex-Rescue.exe'
        if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) {throw 'No application published'}
        Copy-Item -LiteralPath 'Rollback.cmd','LICENSE','NOTICES.txt' -Destination 'out\win-x64' -Force
        (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
    }
} finally { Pop-Location }
