@echo off
setlocal
if not exist "%~dp0AYai-Codex-Rescue.exe" exit /b 2
if /i "%~1"=="--verify" goto verify
start "" /wait "%~dp0AYai-Codex-Rescue.exe" --restore
exit /b %ERRORLEVEL%
:verify
set "proof=%TEMP%\AYai-recovery-%RANDOM%-%RANDOM%.txt"
start "" /wait "%~dp0AYai-Codex-Rescue.exe" --verify-rollback "%proof%"
if errorlevel 1 exit /b 1
type "%proof%"
echo Test record: "%proof%"
exit /b 0
