param([string]$OutputName="SignalLab.exe")
$ErrorActionPreference="Stop"
Push-Location -LiteralPath $PSScriptRoot
try {
    $output = New-Item -ItemType Directory -Force -Path ../SignalLab
    $sources = Get-ChildItem -LiteralPath . -File -Filter '*.cs' | Where-Object Name -NotLike '*Tests.cs' | Sort-Object Name | Select-Object -ExpandProperty Name
    & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /win32manifest:SignalLab.manifest /platform:x64 /resource:函数库.txt,functions /optimize+ /codepage:65001 "/out:../SignalLab/$OutputName" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Xml.Linq.dll /r:Microsoft.VisualBasic.dll /r:System.Web.Extensions.dll /r:System.Net.Http.dll /r:System.IO.Compression.dll @sources
    if ($LASTEXITCODE) { throw 'SignalLab build failed' }
    Get-ChildItem -LiteralPath ./Resources -File | ForEach-Object {
        Copy-Item -LiteralPath $_.FullName -Destination $output.FullName -Force
    }
} finally {
    Pop-Location
}
