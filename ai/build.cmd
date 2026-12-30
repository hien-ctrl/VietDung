@echo off
setlocal
cd /d "%~dp0"
set "NET=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%NET%\csc.exe" set "NET=%WINDIR%\Microsoft.NET\Framework\v4.0.30319"
set "ARGS=/nologo /optimize+ /codepage:65001 /platform:anycpu /lib:%NET%\WPF /r:PresentationCore.dll,WindowsBase.dll,PresentationFramework.dll,System.Xaml.dll,System.Windows.Forms.dll,System.Drawing.dll,UIAutomationClient.dll,UIAutomationTypes.dll,Microsoft.CSharp.dll,System.Net.Http.dll,System.Web.Extensions.dll,System.Security.dll /resource:Rules.tsv,rules /resource:Extra.tsv,extra"
set "SRC=Engine.cs Profile.cs History.cs Live.cs Native.cs AiCore.cs LiveAi.cs"
set "GUI=/win32icon:VietDung.ico /resource:VietDung.ico,logo /resource:Main.xaml,view Main.cs AiUi.cs"
if /i "%~1"=="test" (
 "%NET%\csc.exe" %ARGS% /out:Test.exe %SRC% Test.cs AiTests.cs
) else if /i "%~1"=="preview" (
 "%NET%\csc.exe" %ARGS% /define:PREVIEW /out:Preview.exe %SRC% %GUI% AiTests.cs
) else (
 "%NET%\csc.exe" %ARGS% /target:winexe /out:VietDung-AI-2.0.1.exe %SRC% %GUI%
)
exit /b %errorlevel%
