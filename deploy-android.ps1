<#
.SYNOPSIS
    Build, install, and launch EssApp on a connected Android device.
.EXAMPLE
    .\deploy-android.ps1
    .\deploy-android.ps1 -CleanInstall
    .\deploy-android.ps1 -Device 2450b99b -Configuration Release
    .\deploy-android.ps1 -SkipBuild
#>
[CmdletBinding()]
param(
    [string]$Device,
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug",
    [int]$ReversePort = 5080,
    [switch]$CleanInstall,
    [switch]$SkipBuild,
    [switch]$NoLaunch
)

$ErrorActionPreference = "Stop"

$PackageId = "com.perusahaan.essapp"
$RepoRoot = $PSScriptRoot
$Csproj = Join-Path $RepoRoot "EssApp\EssApp.csproj"

function Find-Adb {
    $cmd = Get-Command adb -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }

    $candidates = @(
        "$env:LOCALAPPDATA\Android\Sdk\platform-tools\adb.exe",
        "C:\Program Files (x86)\Android\android-sdk\platform-tools\adb.exe",
        "C:\Android\Sdk\platform-tools\adb.exe"
    )
    foreach ($path in $candidates) {
        if (Test-Path $path) { return $path }
    }
    throw "adb.exe not found. Add Android SDK platform-tools to PATH or install Android SDK."
}

$adb = Find-Adb
Write-Host "Using adb: $adb" -ForegroundColor DarkGray

# Ensure adb daemon is running and find target device
$rawDevices = & $adb devices
$connected = @(
    $rawDevices |
        Select-String -Pattern '^(\S+)\s+device$' |
        ForEach-Object { $_.Matches[0].Groups[1].Value }
)

if (-not $Device) {
    if ($connected.Count -eq 0) {
        throw "No Android device connected. Enable USB debugging and connect your phone."
    }
    if ($connected.Count -gt 1) {
        throw "Multiple devices connected ($($connected -join ', ')). Specify one with -Device <serial>."
    }
    $Device = $connected[0]
}
elseif ($connected -notcontains $Device) {
    throw "Device '$Device' is not connected/ready. Connected: $($connected -join ', ')"
}

Write-Host "Target device: $Device" -ForegroundColor Cyan

if (-not $SkipBuild) {
    Write-Host "`n[1/4] Building EssApp ($Configuration | net10.0-android)..." -ForegroundColor Cyan
    & dotnet build $Csproj -c $Configuration -f net10.0-android -p:EmbedAssembliesIntoApk=true
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet build failed with exit code $LASTEXITCODE."
    }
}

$apkDir = Join-Path $RepoRoot "EssApp\bin\$Configuration\net10.0-android"
$apk = Get-ChildItem -Path $apkDir -Filter "*-Signed.apk" -Recurse -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTime -Descending |
    Select-Object -First 1

if (-not $apk) {
    throw "Signed APK not found under '$apkDir'. Run without -SkipBuild first."
}

if ($CleanInstall) {
    Write-Host "`n[2/4] Uninstalling previous $PackageId..." -ForegroundColor Cyan
    & $adb -s $Device uninstall $PackageId | Out-Null
}

Write-Host "`n[3/4] Installing $($apk.Name)..." -ForegroundColor Cyan
& $adb -s $Device install -r $apk.FullName
if ($LASTEXITCODE -ne 0) {
    throw "adb install failed with exit code $LASTEXITCODE."
}

if ($ReversePort -gt 0) {
    Write-Host "Forwarding tcp:$ReversePort -> tcp:$ReversePort..." -ForegroundColor DarkGray
    & $adb -s $Device reverse "tcp:$ReversePort" "tcp:$ReversePort" | Out-Null
}

if (-not $NoLaunch) {
    Write-Host "`n[4/4] Launching $PackageId..." -ForegroundColor Cyan
    & $adb -s $Device shell monkey -p $PackageId -c android.intent.category.LAUNCHER 1 | Out-Null
    if ($LASTEXITCODE -ne 0) {
        throw "Failed to launch $PackageId."
    }
}

Write-Host "`nDone!" -ForegroundColor Green
