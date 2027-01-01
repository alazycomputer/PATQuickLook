[CmdletBinding()]
param(
    [string]$InputFolder = "$PSScriptRoot\..\examples",
    [string]$OutputFolder = "$PSScriptRoot\..\artifacts\previews",
    [string]$PluginDirectory = "$PSScriptRoot\..\src\bin\Release",
    [string]$CommonDll,
    [switch]$Verify
)
$ErrorActionPreference = 'Stop'
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
if (!(Test-Path -LiteralPath "$fw\csc.exe")) { throw 'The 64-bit .NET Framework compiler is required.' }
$runner = "$PSScriptRoot\..\artifacts\runner"
[void][IO.Directory]::CreateDirectory($runner)
if (!$CommonDll) { $CommonDll = Join-Path $PluginDirectory 'QuickLook.Common.dll' }
# Stage copies so the viewer's install folder stays untouched.
Copy-Item -LiteralPath $CommonDll -Destination "$runner\QuickLook.Common.dll" -Force
Copy-Item -LiteralPath (Join-Path $PluginDirectory 'QuickLook.Plugin.PATPreview.dll') -Destination $runner -Force
$files = @("$PSScriptRoot\Preview.cs")
$entry = 'Preview'
$arguments = @([IO.Path]::GetFullPath($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($InputFolder)),
               $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputFolder))
if ($Verify) {
    $files += "$PSScriptRoot\..\tests\Regression.cs"
    $entry = 'Regression'
    $arguments += "$PSScriptRoot\..\docs\previews"
}
& "$fw\csc.exe" /nologo /optimize+ /out:"$runner\Preview.exe" /main:$entry `
    /r:"$fw\WPF\PresentationCore.dll" /r:"$fw\WPF\PresentationFramework.dll" `
    /r:"$fw\WPF\WindowsBase.dll" /r:System.Xaml.dll `
    /r:"$runner\QuickLook.Common.dll" /r:"$runner\QuickLook.Plugin.PATPreview.dll" @files
if ($LASTEXITCODE) { throw 'Could not compile the preview tool.' }
& "$runner\Preview.exe" @arguments
if ($LASTEXITCODE) { throw 'One or more preview checks failed.' }
