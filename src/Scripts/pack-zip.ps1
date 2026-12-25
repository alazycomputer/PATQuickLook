$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root = Split-Path -Parent $PSScriptRoot
$release = Join-Path $root 'bin\Release'
$package = Join-Path $root 'QuickLook.Plugin.PATPreview.qlplugin'
$files = @('QuickLook.Common.dll','QuickLook.Plugin.Metadata.config','QuickLook.Plugin.PATPreview.dll')
foreach ($name in $files) {
    if (!(Test-Path -LiteralPath (Join-Path $release $name) -PathType Leaf)) { throw "Build Release first. Missing $name" }
}
[xml]$metadata = Get-Content -LiteralPath (Join-Path $release $files[1]) -Raw
$version = [Reflection.AssemblyName]::GetAssemblyName((Join-Path $release $files[2])).Version.ToString(3)
if ($version -ne $metadata.Metadata.Version) { throw 'Metadata and plugin versions differ.' }
$tmp = Join-Path $root ([IO.Path]::GetRandomFileName() + '.zip')
try {
    $archive = [IO.Compression.ZipFile]::Open($tmp, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($name in $files) {
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,(Join-Path $release $name),$name)
        }
    } finally { $archive.Dispose() }
    Copy-Item -LiteralPath $tmp -Destination $package -Force
} finally {
    if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp }
}
Write-Output "Built $package ($version)"
