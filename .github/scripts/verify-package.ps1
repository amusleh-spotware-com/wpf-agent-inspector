param([Parameter(Mandatory)] [string] $PackageDirectory)

$ErrorActionPreference = 'Stop'

$source = (Resolve-Path $PackageDirectory).Path
$package = Get-ChildItem $source -Filter 'WpfAgentInspector.*.nupkg' | Select-Object -First 1
if (-not $package) { throw "no WpfAgentInspector package in $PackageDirectory" }

Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::OpenRead($package.FullName)
try { $entries = $archive.Entries.FullName } finally { $archive.Dispose() }

$expected = @(
    'agent/net462/WpfAgentInspector.Agent.dll',
    'agent/net8.0-windows/WpfAgentInspector.Agent.dll',
    'agent/net11.0-windows/WpfAgentInspector.Agent.dll',
    'boot/win-x64/WpfAgentInspector.Boot.dll',
    'boot/win-x86/WpfAgentInspector.Boot.dll',
    'boot/win-arm64/WpfAgentInspector.Boot.dll',
    'wpf-agent-inspector.dll'
)

foreach ($file in $expected) {
    if (-not ($entries | Where-Object { $_ -like "tools/*/any/$file" })) { throw "the package is missing $file" }
}

$version = $package.BaseName.Substring('WpfAgentInspector.'.Length)
$toolPath = Join-Path $env:RUNNER_TEMP 'wpf-agent-inspector-tool'

Push-Location $env:RUNNER_TEMP
try {
    dotnet tool install --tool-path $toolPath WpfAgentInspector --add-source $source --version $version
    if ($LASTEXITCODE -ne 0) { throw 'dotnet tool install failed' }
} finally {
    Pop-Location
}

$reported = & (Join-Path $toolPath 'wpf-agent-inspector.exe') --version
if ($reported -notlike "$version*") { throw "wpf-agent-inspector --version answered '$reported', expected $version" }

$doctor = & (Join-Path $toolPath 'wpf-agent-inspector.exe') doctor
$doctor
if ($doctor -match 'MISSING') { throw 'wpf-agent-inspector doctor found a missing payload file' }

"package $($package.Name) verified: $($expected.Count) payload files, version $reported"
