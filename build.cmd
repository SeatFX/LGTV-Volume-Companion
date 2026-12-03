@echo off
setlocal
pushd "%~dp0"
"%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /r:System.Web.Extensions.dll /r:System.Security.dll /win32icon:Volume.ico /resource:Volume.ico,Volume.ico "/out:LGTV Volume Companion.exe" Audio.cs Bridge.cs Data.cs Product.cs Startup.cs Window.cs WebOs.cs PairDialog.cs
set "result=%errorlevel%"
popd
exit /b %result%
