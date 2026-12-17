param([Parameter(Mandatory)] [string] $PackageDirectory)

$ErrorActionPreference = 'Stop'

$source = (Resolve-Path $PackageDirectory).Path
$package = Get-ChildItem $source -Filter 'WpfLens.*.nupkg' | Select-Object -First 1
if (-not $package) { throw "no WpfLens package in $PackageDirectory" }

Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::OpenRead($package.FullName)
try { $entries = $archive.Entries.FullName } finally { $archive.Dispose() }

$expected = @(
    'agent/net462/WpfLens.Agent.dll',
    'agent/net8.0-windows/WpfLens.Agent.dll',
    'agent/net11.0-windows/WpfLens.Agent.dll',
    'boot/win-x64/WpfLens.Boot.dll',
    'boot/win-x86/WpfLens.Boot.dll',
    'boot/win-arm64/WpfLens.Boot.dll',
    'wpflens.dll'
)

foreach ($file in $expected) {
    if (-not ($entries | Where-Object { $_ -like "tools/*/any/$file" })) { throw "the package is missing $file" }
}

$version = $package.BaseName.Substring('WpfLens.'.Length)
$toolPath = Join-Path $env:RUNNER_TEMP 'wpflens-tool'

Push-Location $env:RUNNER_TEMP
try {
    dotnet tool install --tool-path $toolPath WpfLens --add-source $source --version $version
    if ($LASTEXITCODE -ne 0) { throw 'dotnet tool install failed' }
} finally {
    Pop-Location
}

$reported = & (Join-Path $toolPath 'wpflens.exe') --version
if ($reported -notlike "$version*") { throw "wpflens --version answered '$reported', expected $version" }

$doctor = & (Join-Path $toolPath 'wpflens.exe') doctor
$doctor
if ($doctor -match 'MISSING') { throw 'wpflens doctor found a missing payload file' }

"package $($package.Name) verified: $($expected.Count) payload files, version $reported"
