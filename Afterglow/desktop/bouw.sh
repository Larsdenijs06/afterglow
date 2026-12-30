#!/usr/bin/env bash
# Bouwt Afterglow.exe en "Afterglow installeren.exe" met de C#-compiler die in Windows zit.
set -e; cd "$(dirname "$0")"; CSC=/c/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe; FW=C:/Windows/Microsoft.NET/Framework64/v4.0.30319; OUT=build; rm -rf $OUT; mkdir -p $OUT/files
$CSC -nologo -target:winexe -platform:x64 -optimize -codepage:65001 -win32icon:icon.ico -out:$OUT/files/Afterglow.exe -r:System.Core.dll -r:lib/Microsoft.Web.WebView2.Core.dll -r:lib/Microsoft.Web.WebView2.WinForms.dll -r:System.Web.Extensions.dll -r:$FW/System.Runtime.dll -r:$FW/System.Runtime.WindowsRuntime.dll -r:$FW/System.Runtime.InteropServices.WindowsRuntime.dll -r:$FW/System.Threading.Tasks.dll "-r:C:/Program Files (x86)/Windows Kits/10/UnionMetadata/10.0.26100.0/Windows.winmd" Afterglow.cs Lokaal.cs Spook.cs Cli.cs Hoes.cs Discord.cs Geluid.cs Afstand.cs Extra.cs Muur.cs
cp lib/*.dll $OUT/files/; cp icon.ico "$OUT/files/afterglow-$(md5sum icon.ico | cut -c1-8).ico"; cp -r ../app $OUT/files/app
python -I -c "import shutil;shutil.make_archive('$OUT/payload','zip','$OUT/files')"
$CSC -nologo -target:winexe -platform:x64 -optimize -codepage:65001 -win32icon:icon.ico "-out:../../Afterglow installeren.exe" -resource:$OUT/payload.zip,payload.zip -r:System.IO.Compression.dll -r:System.IO.Compression.FileSystem.dll -r:Microsoft.CSharp.dll -r:System.Core.dll Setup.cs
ls -la "../../Afterglow installeren.exe"
