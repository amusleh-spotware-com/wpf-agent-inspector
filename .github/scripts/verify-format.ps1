$ErrorActionPreference = 'Stop'

# dotnet format skips a project whose references did not load, prints one line and exits 0, so that
# message is a failure here. Both commands always run: a multi-line workflow step reports only the exit
# code of its last command.
$failures = @()

foreach ($rules in 'analyzers', 'style') {
    $output = @(dotnet format $rules WpfAgentInspector.slnx --verify-no-changes --severity info 2>&1 | ForEach-Object { "$_" })
    $code = $LASTEXITCODE
    $output

    if ($code -ne 0) { $failures += "dotnet format $rules exited with $code" }

    $failures += @($output | Where-Object { $_ -like '*Required references did not load*' } | ForEach-Object { "dotnet format $rules checked nothing: $_" })
}

if ($failures.Count -gt 0) { throw ($failures -join "`n") }

'formatting and analyzers verified: every project loaded'
