param([Parameter(Mandatory)][string]$Base)

# A change to production code must come with a change to the tests. The census tests then decide
# whether the RIGHT tests changed (a tool needs an E2E test, an agent command an integration test,
# a server type a unit test); this check only refuses a change that touched no test at all.
$changed = git diff --name-only "$Base...HEAD"

if ($LASTEXITCODE -ne 0) { throw "git diff against $Base failed" }

$production = @($changed | Where-Object { $_ -like 'src/*' -and $_ -match '\.(cs|xaml)$' })
$tests = @($changed | Where-Object { $_ -like 'tests/*' -and $_ -like '*.cs' })

if ($production.Count -gt 0 -and $tests.Count -eq 0) {
    Write-Error ("production code changed without a test change:`n  " + ($production -join "`n  ") + "`nadd or update the unit, integration and E2E tests that prove the change")
    exit 1
}

Write-Host "production files changed: $($production.Count), test files changed: $($tests.Count)"
