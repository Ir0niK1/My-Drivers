#!/bin/sh
# Fabrique MyDrivers.exe et Tests.exe sous Linux (paquets mono-complete et dotnet-sdk-8.0).
set -e
cd "$(dirname "$0")"
CSC="dotnet $(ls /usr/lib/dotnet/sdk/*/Roslyn/bincore/csc.dll | head -1)"
R=/usr/lib/mono/4.8-api
REF="-nostdlib -noconfig"
for d in mscorlib System System.Core System.Drawing System.Windows.Forms System.Management Microsoft.CSharp System.Web.Extensions System.Xml System.IO.Compression; do REF="$REF -r:$R/$d.dll"; done
# Version 5 du langage : celle du compilateur fourni avec Windows (compiler.bat).
OPT="-nologo -langversion:5 -utf8output -codepage:65001 $REF"
SRC="Moteur.cs Fabricants.cs CarteMere.cs Retour.cs Langue.cs Veille.cs Sante.cs Epreuve.cs Logiciels.cs Confort.cs Fenetre.cs Bouton.cs Icones.cs Style.cs Reserve.cs Decor.cs Film.cs Video.cs Pluie.cs Musique.cs Reglages.cs Menage.cs Plantage.cs Inconnu.cs Nouveautes.cs Fiche.cs Course.cs"
for f in Barlow-Regular Barlow-Medium Barlow-SemiBold Yellowtail-Regular; do OPT="$OPT -resource:polices/$f.ttf,$f.ttf"; done
for f in route.mp4 nuit.mjpg matin.mjpg; do OPT="$OPT -resource:scene/$f,$f"; done
OPT="$OPT -resource:noms/pci.ids,pci.ids -resource:noms/usb.ids,usb.ids"
$CSC $OPT -optimize+ -target:winexe -platform:anycpu -win32icon:app.ico -win32manifest:app.manifest -out:MyDrivers.exe $SRC
$CSC $OPT -target:exe -main:Tests -out:Tests.exe $SRC Tests.cs
# L'application contrôle cette empreinte avant de se remplacer.
sha256sum MyDrivers.exe | cut -d" " -f1 > empreinte.txt
