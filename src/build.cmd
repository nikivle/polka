@echo off
setlocal
cd /d "%~dp0"
findstr /x /c:"MIT License" ..\LICENSE >nul || exit /b 2
findstr /c:"Copyright (c) 2026 nikivle" ..\LICENSE >nul || exit /b 2
set "fx=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319"
set "refs=/r:System.Web.Extensions.dll /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll"
set "wpf=/r:%fx%\WPF\WindowsBase.dll /r:%fx%\WPF\PresentationCore.dll /r:%fx%\WPF\PresentationFramework.dll"
set "target=/target:winexe /out:Polka.exe /main:App"
if "%1"=="test" set "target=/target:exe /out:Test.exe /main:Test Test.cs"
"%fx%\csc.exe" /nologo /platform:anycpu /optimize+ /win32manifest:Polka.manifest /win32icon:Polka.ico %target% %refs% %wpf% /resource:..\LICENSE,LICENSE /resource:Main.xaml,Main.xaml /resource:Appearance.xaml,Appearance.xaml App.cs Theme.cs Update.cs Actions.cs Core.cs StartMenu.cs StartPanel.cs Shell.cs Watcher.cs Layout.cs Preview.cs Smart.cs Board.cs Frames.cs Editor.cs Overlay.cs
exit /b %errorlevel%