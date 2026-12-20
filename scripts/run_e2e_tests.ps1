[CmdletBinding()]
param(
    [ValidateSet("All", "Tier1", "Tier2", "Tier3", "Tier4")]
    [string]$Tier = "All",
    [string]$Configuration = "Debug"
)

$ErrorActionPreference = "Stop"
$sw = [System.Diagnostics.Stopwatch]::StartNew()

Write-Host "=================================================================" -ForegroundColor Cyan
Write-Host "  Ledge E2E Test Suite Runner" -ForegroundColor Cyan
Write-Host "  Target: net8.0-windows10.0.19041.0 | Tier: $Tier | Config: $Configuration" -ForegroundColor Cyan
Write-Host "=================================================================" -ForegroundColor Cyan

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = Split-Path -Parent $scriptDir
$projectPath = Join-Path $repoRoot "tests\Ledge.E2ETests\Ledge.E2ETests.csproj"
$resultsDir = Join-Path $repoRoot "TestResults"

if (-not (Test-Path $projectPath)) {
    Write-Error "Test project not found at: $projectPath"
    exit 1
}

if (-not (Test-Path $resultsDir)) {
    New-Item -ItemType Directory -Path $resultsDir | Out-Null
}

$trxFile = Join-Path $resultsDir "e2e_results.trx"
if (Test-Path $trxFile) {
    Remove-Item $trxFile -Force
}

$filterArg = ""
switch ($Tier) {
    "Tier1" { $filterArg = "--filter FullyQualifiedName~Tier1_FeatureCoverage" }
    "Tier2" { $filterArg = "--filter FullyQualifiedName~Tier2_BoundaryAndCorner" }
    "Tier3" { $filterArg = "--filter FullyQualifiedName~Tier3_PairwiseCombinations" }
    "Tier4" { $filterArg = "--filter FullyQualifiedName~Tier4_RealWorldScenarios" }
    "All"   { $filterArg = "" }
}

$testCommand = "dotnet test `"$projectPath`" -c $Configuration --logger `"trx;LogFileName=$trxFile`" --logger `"console;verbosity=normal`" $filterArg"

Write-Host "`nExecuting: $testCommand`n" -ForegroundColor DarkGray

$exitCode = 0
try {
    Invoke-Expression $testCommand
    $exitCode = $LASTEXITCODE
}
catch {
    Write-Host "Execution error: $_" -ForegroundColor Red
    $exitCode = 1
}

$sw.Stop()
$elapsedSec = [math]::Round($sw.Elapsed.TotalSeconds, 2)

Write-Host "`n=================================================================" -ForegroundColor Cyan
Write-Host "  E2E Test Execution Summary" -ForegroundColor Cyan
Write-Host "=================================================================" -ForegroundColor Cyan

if (Test-Path $trxFile) {
    [xml]$trx = Get-Content $trxFile
    $counters = $trx.TestRun.ResultSummary.Counters
    $total = [int]$counters.total
    $passed = [int]$counters.passed
    $failed = [int]$counters.failed
    $skipped = [int]$counters.skipped

    Write-Host "Total Tests Run : $total" -ForegroundColor White
    Write-Host "Passed          : $passed" -ForegroundColor Green
    if ($failed -gt 0) {
        Write-Host "Failed          : $failed" -ForegroundColor Red
    } else {
        Write-Host "Failed          : 0" -ForegroundColor White
    }
    if ($skipped -gt 0) {
        Write-Host "Skipped         : $skipped" -ForegroundColor Yellow
    }
    Write-Host "Duration        : $elapsedSec seconds" -ForegroundColor White
} else {
    Write-Host "Warning: No TRX file generated. Exit code: $exitCode" -ForegroundColor Yellow
}

Write-Host "=================================================================" -ForegroundColor Cyan

if ($exitCode -eq 0) {
    Write-Host "Result: SUCCESS (All selected tests passed)`n" -ForegroundColor Green
    exit 0
} else {
    Write-Host "Result: FAILED (Exit code: $exitCode)`n" -ForegroundColor Red
    exit $exitCode
}
