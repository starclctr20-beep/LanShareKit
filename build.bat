@echo off
setlocal EnableExtensions
chcp 65001 >nul

rem ────────────────────────────────────────────────────────────────
rem  LanShareKit 构建脚本（Windows 7 SP1 / 10 / 11 通用）
rem  要求 .NET Framework 4.0 编译器（csc v4.0.30319）。
rem  源码统一用 C# 4 语法 + .NET 4.0 API，3.5 编译器编不过，不再回退。
rem  产物：dist\LanShareKit.exe
rem
rem  源文件按 src\*.cs 自动收集（写进 dist\sources.rsp 再交给 csc），
rem  以后新增 .cs 不需要再改这个脚本。
rem ────────────────────────────────────────────────────────────────

set "ROOT=%~dp0"
set "SRC=%ROOT%src"
set "OUT=%ROOT%dist"
set "CSC="

if not exist "%OUT%" mkdir "%OUT%"

set "FW64=C:\Windows\Microsoft.NET\Framework64"
set "FW32=C:\Windows\Microsoft.NET\Framework"

if exist "%FW64%\v4.0.30319\csc.exe" set "CSC=%FW64%\v4.0.30319\csc.exe"
if not defined CSC if exist "%FW32%\v4.0.30319\csc.exe" set "CSC=%FW32%\v4.0.30319\csc.exe"

if not defined CSC (
    echo [错误] 找不到 csc.exe（v4.0.30319）。请安装 .NET Framework 4.x（Win7 需 SP1）。
    exit /b 1
)

echo 编译器：%CSC%
echo 源目录：%SRC%
echo 输出：  %OUT%\LanShareKit.exe
echo.

rem 收集源文件（绝对路径，一行一个，供 csc 的 @响应文件 使用）
pushd "%SRC%"
> "%OUT%\sources.rsp" (for %%f in (*.cs) do @echo "%%~ff")
popd

set /a N=0
for /f %%c in ('find /c /v "" ^< "%OUT%\sources.rsp"') do set /a N=%%c
if "%N%"=="0" (
    echo [错误] src 目录下没有 .cs 文件。
    exit /b 1
)
echo 源文件：%N% 个

"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 ^
    /win32manifest:"%SRC%\app.manifest" /win32icon:"%SRC%\app.ico" ^
    /out:"%OUT%\LanShareKit.exe" ^
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll ^
    /r:System.Windows.Forms.dll /r:System.Management.dll /r:System.Xml.dll ^
    @"%OUT%\sources.rsp"

if errorlevel 1 (
    echo.
    echo [失败] 编译没通过，看上面的错误行。
    exit /b 1
)

echo.
echo [完成] %OUT%\LanShareKit.exe
exit /b 0
