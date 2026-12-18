<#
.SYNOPSIS
    Runs the Assembly Mode test suites.

.DESCRIPTION
    Four suites, in the order they should fail in:

      unit        xUnit over the plain C# under src/AssemblyMode/Core, no Rhino needed
      smoke       the plugin loads at startup, registers, and its panel opens
      regression  the demo assembly end to end: components, mates, undo, save and reopen
      ui          the panel's tree, buttons and menus match the model and the commands

    The unit suite runs with dotnet test. The other three run inside Rhino,
    which opens a copy of a template and runs tests/rhino/run_in_rhino.py. That
    script writes tests/artifacts/rhino-report-<runtime>.json. Rhino's own exit
    code says nothing about the results, so this script reads that report.

    Rhino 8 can host .NET 8 and .NET 10. The in-Rhino suites run once per
    runtime, chosen per launch with Rhino's /netcore-8 and /netcore-10 switches,
    so the runtime set in Rhino's own options is left alone.

    This script starts its own Rhino and stops only that one, by its process
    id. Any other Rhino that is open is never touched.

.PARAMETER Suite
    all (default), unit, rhino, smoke, regression or ui. "rhino" means every suite
    that runs inside Rhino. Comma separated values are accepted, for example "unit,smoke".

.PARAMETER Runtime
    both (default), net8, net10 or default (whatever Rhino is set to).

.PARAMETER SkipBuild
    Skips rebuilding the plugin before the in-Rhino suites.

.PARAMETER Template
    The .3dm to start from. Rhino opens a copy of it in tests/artifacts, so the
    template itself is never opened or locked.

.EXAMPLE
    powershell -File tests\run-tests.ps1
    powershell -File tests\run-tests.ps1 -Suite unit
    powershell -File tests\run-tests.ps1 -Suite smoke -Runtime net8 -SkipBuild
#>
[CmdletBinding()]
param(
    [string] $Suite = "all",
    [string] $Runtime = "both",
    [switch] $SkipBuild,
    [string] $Template = "$env:APPDATA\McNeel\Rhinoceros\8.0\Localization\en-US\Template Files\Small Objects - Millimeters.3dm",
    [string] $RhinoExe = "C:\Program Files\Rhino 8\System\Rhino.exe",
    [int]    $TimeoutSeconds = 600
)

$ErrorActionPreference = "Stop"

$testsDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path -Parent $testsDir
$artifacts = Join-Path $testsDir "artifacts"
$project = Join-Path $root "src\AssemblyMode\AssemblyMode.csproj"
$unitProject = Join-Path $testsDir "AssemblyMode.Core.Tests\AssemblyMode.Core.Tests.csproj"
$binDir = Join-Path $root "src\AssemblyMode\bin\Release\net8.0"

# The suites that run inside Rhino, in the order they run.
$rhinoSuiteNames = @("smoke", "regression", "ui")

$requested = @()
foreach ($name in $Suite.Split(",")) { $requested += $name.Trim().ToLower() }

foreach ($name in $requested) {
    if (@("all", "unit", "rhino") + $rhinoSuiteNames -notcontains $name) {
        Write-Host ("Unknown -Suite '$name'. Use all, unit, rhino, " + ($rhinoSuiteNames -join ", ") + ".") -ForegroundColor Red
        exit 1
    }
}

function Wants([string] $name) {
    if ($requested -contains "all") { return $true }
    if ($requested -contains $name) { return $true }
    if ($requested -contains "rhino" -and $rhinoSuiteNames -contains $name) { return $true }
    return $false
}

$runtimeSwitches = [ordered]@{ "net8" = "/netcore-8"; "net10" = "/netcore-10"; "default" = "" }
switch ($Runtime.ToLower()) {
    "both"    { $runtimes = @("net8", "net10") }
    "net8"    { $runtimes = @("net8") }
    "net10"   { $runtimes = @("net10") }
    "default" { $runtimes = @("default") }
    default {
        Write-Host "Unknown -Runtime '$Runtime'. Use both, net8, net10 or default." -ForegroundColor Red
        exit 1
    }
}

if (-not (Test-Path $artifacts)) { New-Item -ItemType Directory -Path $artifacts | Out-Null }

$unitOk = $true
$rhinoOk = $true
$started = @()

# ---- unit -------------------------------------------------------------------

if (Wants "unit") {
    Write-Host ""
    Write-Host "== unit suite (dotnet test) ==" -ForegroundColor Cyan
    dotnet test $unitProject --nologo -v q
    if ($LASTEXITCODE -ne 0) { $unitOk = $false }
}

# ---- in-Rhino suites --------------------------------------------------------

$rhinoSuites = @()
foreach ($name in $rhinoSuiteNames) {
    if (Wants $name) { $rhinoSuites += $name }
}

if ($rhinoSuites.Count -gt 0) {
    if (-not (Test-Path $RhinoExe)) {
        Write-Host "Rhino was not found at $RhinoExe" -ForegroundColor Red
        exit 1
    }
    if (-not (Test-Path $Template)) {
        Write-Host "Template document not found: $Template" -ForegroundColor Red
        Write-Host "Pass -Template with the path of any Rhino template." -ForegroundColor Red
        exit 1
    }

    $entry = Join-Path $testsDir "rhino\run_in_rhino.py"
    if ($entry.Contains(" ")) {
        # Rhino reads the /runscript macro word by word, so a space would cut the path short.
        Write-Host "The repository's path holds a space: $entry" -ForegroundColor Red
        Write-Host "The in-Rhino suites need a path without spaces." -ForegroundColor Red
        exit 1
    }

    if (-not $SkipBuild) {
        Write-Host ""
        Write-Host "== building the plugin (Release) ==" -ForegroundColor Cyan
        dotnet build $project -c Release --nologo -v q
        if ($LASTEXITCODE -ne 0) {
            Write-Host "The plugin did not build; the in-Rhino suites cannot run." -ForegroundColor Red
            exit 1
        }
    }

    # Results from an earlier run must not be mistaken for this one's.
    Get-ChildItem -Path $artifacts -File |
        Where-Object { @(".png", ".json", ".log", ".3dm", ".3dmbak", ".rhl", ".csv") -contains $_.Extension } |
        Remove-Item -Force -Confirm:$false -ErrorAction SilentlyContinue

    foreach ($rt in $runtimes) {
        Write-Host ""
        Write-Host ("== in-Rhino suites on " + $rt + ": " + ($rhinoSuites -join ", ") + " ==") -ForegroundColor Cyan

        $report = Join-Path $artifacts "rhino-report-$rt.json"
        $log = Join-Path $artifacts "rhino-tests-$rt.log"
        $model = Join-Path $artifacts "test-model-$rt.3dm"
        Copy-Item -LiteralPath $Template -Destination $model -Force

        # RHINO_PACKAGE_DIRS makes Rhino load the freshly built plugin with no install step.
        $env:RHINO_PACKAGE_DIRS = $binDir + "\"
        $env:_ASM_TESTS_DIR = $testsDir
        $env:_ASM_RHP = Join-Path $binDir "AssemblyMode.rhp"
        $env:_ASM_SUITES = ($rhinoSuites -join ",")
        $env:_ASM_RUNTIME = $rt

        $rhinoArgs = "`"$model`" /nosplash " + $runtimeSwitches[$rt] + " /runscript=`"-_RunPythonScript $entry`""
        $process = Start-Process -FilePath $RhinoExe -ArgumentList $rhinoArgs -PassThru
        $started += $process
        Write-Host ("Rhino started (pid " + $process.Id + "); waiting up to $TimeoutSeconds s")

        # Wait for Rhino to close. Once the report is written the suites are over, so a
        # Rhino still open a minute later is stuck at exit and is stopped.
        $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
        $reportSeen = $null
        while (-not $process.HasExited) {
            if ((Get-Date) -gt $deadline) { break }
            if ($null -eq $reportSeen -and (Test-Path $report)) { $reportSeen = Get-Date }
            if ($null -ne $reportSeen -and ((Get-Date) - $reportSeen).TotalSeconds -gt 60) { break }
            Start-Sleep -Milliseconds 500
        }
        if (-not $process.HasExited) {
            # Stopped through the process object this script holds, never by name, so no
            # other Rhino can be hit.
            Write-Host ("Rhino did not close on its own; stopping pid " + $process.Id + ".") -ForegroundColor Yellow
            $process.Kill()
        }

        foreach ($name in @("RHINO_PACKAGE_DIRS", "_ASM_TESTS_DIR", "_ASM_RHP", "_ASM_SUITES", "_ASM_RUNTIME")) {
            Remove-Item ("Env:" + $name) -ErrorAction SilentlyContinue
        }

        if (Test-Path $log) { Get-Content $log }

        if (-not (Test-Path $report)) {
            Write-Host ""
            Write-Host "No report was written on $rt. Rhino never reached the end of the suites." -ForegroundColor Red
            $rhinoOk = $false
        }
        else {
            $data = Get-Content $report -Raw | ConvertFrom-Json
            Write-Host ""
            Write-Host ("in-Rhino on " + $rt + ": " + $data.counts.passed + " passed, " +
                        $data.counts.failed + " failed, " + $data.counts.error + " errored")
            if (-not $data.ok) { $rhinoOk = $false }
        }
    }

    # Every Rhino this run started must be gone before the run is called done.
    $left = @()
    foreach ($process in $started) {
        if (-not $process.HasExited) { $process.WaitForExit(30000) | Out-Null }
        if (-not $process.HasExited) {
            Write-Host ("Rhino pid " + $process.Id + " was still running; stopping it.") -ForegroundColor Yellow
            $process.Kill()
            $process.WaitForExit(15000) | Out-Null
        }
        if (-not $process.HasExited) { $left += $process.Id }
    }
    $ids = ($started | ForEach-Object { $_.Id }) -join ", "
    Write-Host ""
    if ($left.Count -eq 0) {
        Write-Host "Every Rhino this run started has exited (pid $ids)."
    }
    else {
        Write-Host ("A Rhino this run started is still running: pid " + ($left -join ", ")) -ForegroundColor Red
        $rhinoOk = $false
    }
}

# ---- summary ----------------------------------------------------------------

Write-Host ""
if ($unitOk -and $rhinoOk) {
    Write-Host "All requested suites passed." -ForegroundColor Green
    exit 0
}
Write-Host "Some suites failed." -ForegroundColor Red
exit 1
