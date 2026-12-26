@echo off
rem Fabrique MyDrivers.exe avec le compilateur fourni avec Windows. "compiler.bat tests" fabrique aussi Tests.exe.
cd /d "%~dp0"
set F=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
set OPT=/nologo /codepage:65001 /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Management.dll /r:Microsoft.CSharp.dll /r:System.Web.Extensions.dll /r:System.Xml.dll /r:System.IO.Compression.dll
set SRC=Moteur.cs Fabricants.cs CarteMere.cs Retour.cs Langue.cs Veille.cs Sante.cs Epreuve.cs Logiciels.cs Confort.cs Fenetre.cs Bouton.cs Icones.cs Style.cs Reserve.cs Decor.cs Film.cs Video.cs Pluie.cs Musique.cs Reglages.cs Menage.cs Plantage.cs Inconnu.cs Nouveautes.cs Fiche.cs Course.cs
for %%P in (Barlow-Regular Barlow-Medium Barlow-SemiBold Yellowtail-Regular) do call set OPT=%%OPT%% /resource:polices\%%P.ttf,%%P.ttf
for %%P in (route.mp4 nuit.mjpg matin.mjpg) do call set OPT=%%OPT%% /resource:scene\%%P,%%P
set OPT=%OPT% /resource:noms\pci.ids,pci.ids /resource:noms\usb.ids,usb.ids
"%F%\csc.exe" %OPT% /optimize+ /target:winexe /win32icon:app.ico /win32manifest:app.manifest /out:MyDrivers.exe %SRC% || exit /b 1
if "%1"=="tests" (
  "%F%\csc.exe" %OPT% /target:exe /main:Tests /out:Tests.exe %SRC% Tests.cs || exit /b 1
) else pause
