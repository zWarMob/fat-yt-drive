@echo off
setlocal
"%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /warnaserror+ /optimize+ /target:winexe /reference:System.Web.Extensions.dll /out:"%~dp0..\..\Save YouTube Audio.exe" "%~dp0Program.cs" "%~dp0Audio.cs" "%~dp0AutoOpen.cs" "%~dp0UiText.cs" "%~dp0AppUpdate.cs"
exit /b %ERRORLEVEL%
