# Fabrique Multi-Enceintes.exe avec le compilateur C# deja present dans Windows.
$ErrorActionPreference = "Stop"
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /codepage:65001 /target:winexe /optimize+ /platform:x64 `
    "/out:$PSScriptRoot\Multi-Enceintes.exe" "/win32icon:$PSScriptRoot\icone.ico" `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll `
    "$PSScriptRoot\src\Audio.cs" "$PSScriptRoot\src\Controles.cs" "$PSScriptRoot\src\Fenetre.cs"
if ($LASTEXITCODE -ne 0) { throw "La compilation a echoue." }
"Multi-Enceintes.exe est pret."
