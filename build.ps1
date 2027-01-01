[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') { throw 'The WPF tests need Windows. Run the Windows build workflow on GitHub.' }
Push-Location $PSScriptRoot
try {
    $name = 'QuickLook.Plugin.PATPreview'
    $project = Join-Path $PSScriptRoot "src\$name.csproj"
    dotnet restore $project --locked-mode
    if ($LASTEXITCODE) { throw 'NuGet restore failed.' }
    dotnet build $project -c Release --no-restore
    if ($LASTEXITCODE) { throw 'Release build failed.' }
    & .\src\Scripts\pack-zip.ps1

    # Exercise exactly the payload that will ship, even when a previous build exists.
    $package = Join-Path $PSScriptRoot "src\$name.qlplugin"
    $work = Join-Path $PSScriptRoot 'artifacts'
    $payload = Join-Path $work 'package'
    [void][IO.Directory]::CreateDirectory($payload)
    $expected = @('QuickLook.Common.dll', 'QuickLook.Plugin.Metadata.config', "$name.dll")
    $archive = [IO.Compression.ZipFile]::OpenRead($package)
    try {
        if (Compare-Object $expected @($archive.Entries.FullName) -CaseSensitive) {
            throw 'Unexpected files in the plugin archive.'
        }
        foreach ($entry in $archive.Entries) {
            $dest = Join-Path $payload $entry.Name
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $dest, $true)
            $source = Join-Path "$PSScriptRoot\src\bin\Release" $entry.Name
            if ((Get-FileHash -LiteralPath $dest).Hash -ne (Get-FileHash -LiteralPath $source).Hash) {
                throw "Package mismatch for $($entry.Name)"
            }
        }
    } finally { $archive.Dispose() }

    & .\tools\previews.ps1 -PluginDirectory $payload -OutputFolder "$work\previews" -Verify
    Write-Host "Verified $package"
    Write-Host "SHA-256 $((Get-FileHash -LiteralPath $package).Hash)"
} finally { Pop-Location }
