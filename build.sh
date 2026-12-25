#!/bin/sh
# Fabrique MesPilotes.exe et Tests.exe sous Linux (paquets mono-complete et dotnet-sdk-8.0).
set -e
cd "$(dirname "$0")"
CSC="dotnet $(ls /usr/lib/dotnet/sdk/*/Roslyn/bincore/csc.dll | head -1)"
R=/usr/lib/mono/4.8-api
REF="-nostdlib -noconfig"
for d in mscorlib System System.Core System.Drawing System.Windows.Forms System.Management Microsoft.CSharp System.Web.Extensions System.Xml System.IO.Compression; do REF="$REF -r:$R/$d.dll"; done
# Version 5 du langage : celle du compilateur fourni avec Windows (compiler.bat).
OPT="-nologo -langversion:5 -utf8output -codepage:65001 $REF"
$CSC $OPT -optimize+ -target:winexe -platform:anycpu -win32icon:app.ico -win32manifest:app.manifest -out:MesPilotes.exe Moteur.cs Fabricants.cs Fenetre.cs
$CSC $OPT -target:exe -main:Tests -out:Tests.exe Moteur.cs Fabricants.cs Fenetre.cs Tests.cs
