param(
    [string]$InputFolder = "$PSScriptRoot\..\examples",
    [string]$OutputFolder = "$PSScriptRoot\..\docs\previews"
)
$ErrorActionPreference = 'Stop'
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$release = "$PSScriptRoot\..\src\bin\Release"
if (!(Test-Path -LiteralPath "$release\QuickLook.Plugin.PATPreview.dll")) {
    throw 'Build the plugin in Release mode first.'
}
& "$fw\csc.exe" /nologo /optimize+ /out:"$release\Preview.exe" `
    /r:"$fw\WPF\PresentationCore.dll" /r:"$fw\WPF\PresentationFramework.dll" `
    /r:"$fw\WPF\WindowsBase.dll" /r:System.Xaml.dll `
    /r:"$release\QuickLook.Common.dll" /r:"$release\QuickLook.Plugin.PATPreview.dll" `
    "$PSScriptRoot\Preview.cs"
if ($LASTEXITCODE) { throw 'Could not compile the preview tool.' }
& "$release\Preview.exe" $InputFolder $OutputFolder
if ($LASTEXITCODE) { throw 'One or more previews failed.' }
