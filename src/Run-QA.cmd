@echo off
setlocal
cd /d "%~dp0"
set "fx=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%fx%\csc.exe" set "fx=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319"
set "refs=/r:System.Web.Extensions.dll /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll"
set "wpf=/r:%fx%\WPF\WindowsBase.dll /r:%fx%\WPF\PresentationCore.dll /r:%fx%\WPF\PresentationFramework.dll"
set "src=App.cs Theme.cs Update.cs Actions.cs Core.cs StartMenu.cs StartPanel.cs Watcher.cs Layout.cs Preview.cs Smart.cs Board.cs Frames.cs Editor.cs Overlay.cs"
if /i "%~1"=="ci" (
 call :compile UpdateTests Shell.cs
 if not errorlevel 0 exit /b 2
 if errorlevel 1 exit /b 2
 UpdateTests.exe
 if not errorlevel 0 exit /b 1
 if errorlevel 1 exit /b 1
 call :compile Extra Shell.cs
 if not errorlevel 0 exit /b 2
 if errorlevel 1 exit /b 2
 call :compile Sim
 if not errorlevel 0 exit /b 2
 if errorlevel 1 exit /b 2
 Extra.exe
 if not errorlevel 0 exit /b 1
 if errorlevel 1 exit /b 1
 Sim.exe
 if not errorlevel 0 exit /b 1
 if errorlevel 1 exit /b 1
 exit /b 0
)
for %%i in (Baseline Test UpdateTests Extra Stress Labels) do (
 call :compile %%i Shell.cs
 if not errorlevel 0 exit /b 2
 if errorlevel 1 exit /b 2
)
call :compile Sim
if not errorlevel 0 exit /b 2
if errorlevel 1 exit /b 2
set "rc=0"
for %%i in (Baseline Test UpdateTests Extra Sim Stress Labels) do (
 echo === %%i ===
 ".\%%i.exe"
 if not errorlevel 0 set "rc=1"
 if errorlevel 1 set "rc=1"
)
".\Baseline.exe" verify
if not errorlevel 0 set "rc=1"
if errorlevel 1 set "rc=1"
echo Check summary lines and FAIL entries. Exit code %rc%.
exit /b %rc%
:compile
"%fx%\csc.exe" /nologo /win32manifest:Polka.manifest %refs% %wpf% /resource:..\LICENSE,LICENSE /resource:Main.xaml,Main.xaml /resource:Appearance.xaml,Appearance.xaml /target:exe /main:%1 /out:%1.exe %1.cs %src% %2
exit /b %errorlevel%