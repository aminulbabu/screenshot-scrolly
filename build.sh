#!/bin/sh
# Builds out/ScreenshotScrolly.exe for .NET Framework 4.8 (included in Windows 10 and 11).
# Needs: mono-mcs, and REF pointing to the .NET Framework 4.8 reference assemblies
# (NuGet package Microsoft.NETFramework.ReferenceAssemblies.net48, folder build/.NETFramework/v4.8).
set -e
: "${REF:?Set REF to the .NET Framework 4.8 reference assemblies folder}"
mkdir -p out
mcs -noconfig -nostdlib -sdk:"$REF" -target:winexe -platform:anycpu -optimize+ -win32icon:src/app.ico -out:out/ScreenshotScrolly.exe \
 -r:"$REF/mscorlib.dll" -r:"$REF/System.dll" -r:"$REF/System.Core.dll" -r:"$REF/System.Drawing.dll" -r:"$REF/System.Windows.Forms.dll" src/*.cs
