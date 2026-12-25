@echo off
rem Fabrique MesPilotes.exe avec le compilateur fourni avec Windows. "compiler.bat tests" fabrique aussi Tests.exe.
cd /d "%~dp0"
set F=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
set OPT=/nologo /codepage:65001 /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Management.dll /r:Microsoft.CSharp.dll /r:System.Web.Extensions.dll /r:System.Xml.dll /r:System.IO.Compression.dll
"%F%\csc.exe" %OPT% /optimize+ /target:winexe /win32icon:app.ico /win32manifest:app.manifest /out:MesPilotes.exe Moteur.cs Fabricants.cs Fenetre.cs || exit /b 1
if "%1"=="tests" (
  "%F%\csc.exe" %OPT% /target:exe /main:Tests /out:Tests.exe Moteur.cs Fabricants.cs Fenetre.cs Tests.cs || exit /b 1
) else pause
