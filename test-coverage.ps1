param(
    # Minimum overall line coverage, as a percentage. Deliberately modest: the point is to stop
    # coverage falling, not to demand a number the suite cannot yet reach.
    [double]$Threshold = 50.0
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$results = Join-Path $root 'TestResults'

Write-Host 'Running tests with coverage...' -ForegroundColor Cyan

$collect = 'XPlat Code Coverage'
$settings = Join-Path $root 'coverlet.runsettings'

# Start-Process is used because the collector name contains a space, which PowerShell splits when
# passed as a plain argument to dotnet. -PassThru is required to read the exit code: $LASTEXITCODE
# is not set for a process started this way.
$process = Start-Process -FilePath 'dotnet' `
    -ArgumentList 'test', '--collect', "`"$collect`"", '--settings', "`"$settings`"",
                  '--results-directory', "`"$results`"" `
    -WorkingDirectory $root -NoNewWindow -Wait -PassThru

if ($process.ExitCode -ne 0) {
    Write-Host "Tests failed (exit code $($process.ExitCode)); coverage not evaluated." -ForegroundColor Red
    exit 1
}

$report = Get-ChildItem $results -Recurse -Filter 'coverage.cobertura.xml' |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1

if (-not $report) {
    Write-Host 'No coverage report produced.' -ForegroundColor Red
    exit 1
}

[xml]$coverage = Get-Content $report.FullName
$rate = [math]::Round([double]$coverage.coverage.'line-rate' * 100, 1)

Write-Host ''
Write-Host 'Coverage by assembly:' -ForegroundColor Cyan

foreach ($package in $coverage.coverage.packages.package) {
    $pct = [math]::Round([double]$package.'line-rate' * 100, 1)
    Write-Host ("  {0,-45} {1,6}%" -f $package.name, $pct)
}

Write-Host ''
Write-Host ("Overall line coverage: {0}%  (threshold {1}%)" -f $rate, $Threshold)

if ($rate -lt $Threshold) {
    Write-Host "FAIL: coverage is below the agreed threshold." -ForegroundColor Red
    exit 1
}

Write-Host 'PASS: coverage meets the agreed threshold.' -ForegroundColor Green
exit 0