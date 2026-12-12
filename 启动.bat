@echo off
setlocal EnableExtensions
cd /d "%~dp0"

rem ============================================================
rem  LanShareKit 启动器
rem  作用：先确认本机有 .NET Framework 4.x；没有就用随包的
rem        离线安装程序装上（不联网），装完再启动主程序。
rem  适用：Win7 SP1 / Win8 / 8.1 / 10 / 11
rem ============================================================

set "SETUP=组件\dotNetFx40_Full_x86_x64.exe"
set "APP=dist\LanShareKit.exe"
if not exist "%APP%" set "APP=LanShareKit.exe"

call :hasnet
if not errorlevel 1 goto run

echo.
echo   本机没有 .NET Framework 4.x，主程序需要它才能运行。
echo.
if not exist "%SETUP%" goto nosetup

echo   正在用随包的离线安装包安装（不需要联网，约 1-3 分钟）...
echo.
"%SETUP%" /q /norestart /log "%TEMP%\lsk-dotnet40.log"
set "RC=%errorlevel%"
if "%RC%"=="0" goto verify
if "%RC%"=="3010" goto verify
if "%RC%"=="5100" goto verify
if "%RC%"=="1602" goto cancelled
echo   安装程序返回 %RC%，详见 %TEMP%\lsk-dotnet40.log
goto fail

:verify
call :hasnet
if not errorlevel 1 goto run
echo   安装结束了，但注册表里仍读不到 .NET 4.x。
echo   可能还没重启生效，重启这台电脑后再双击本文件。
goto fail

:cancelled
echo   安装被取消，主程序无法启动。
goto fail

:nosetup
echo   找不到：%SETUP%
echo   请把 组件 文件夹和本文件放在一起，或单独安装 .NET Framework 4.0。
goto fail

:run
if not exist "%APP%" (
    echo   找不到主程序：%APP%
    goto fail
)
start "" "%APP%"
exit /b 0

:fail
echo.
pause
exit /b 1

rem ── 检查 .NET 4.x Full 是否已装：有 v4\Full\Release 且 >= 378389 ──
:hasnet
set "REL="
for /f "tokens=2,*" %%A in ('reg query "HKLM\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" /v Release 2^>nul') do set "REL=%%B"
if not defined REL exit /b 1
set /a REL=%REL% 2>nul
if not defined REL exit /b 1
if %REL% GEQ 378389 exit /b 0
exit /b 1