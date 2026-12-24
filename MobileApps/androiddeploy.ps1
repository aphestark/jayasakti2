# ============================================================================
#  androiddeploy.ps1 - Build & sign Android app (.NET MAUI)
#
#  Keystore  : srikuning38.keystore
#  Alias     : srikuning38
#  Password  : srikuning38
#
#  Cara pakai:
#    .\androiddeploy.ps1                    # build signed APK (Release)
#    .\androiddeploy.ps1 -Install           # build + install ke device via adb
#    .\androiddeploy.ps1 -Format aab        # hasil berupa .aab (Google Play)
#    .\androiddeploy.ps1 -OutputDir D:\apk  # tentukan folder output
# ============================================================================

[CmdletBinding()]
param(
	# Release / Debug
	[string]$Configuration = "Release",

	# Target framework Android (sesuaikan dgn TargetFrameworks di csproj)
	[string]$TargetFramework = "net10.0-android",

	# apk (default) atau aab
	[ValidateSet("apk", "aab")]
	[string]$Format = "apk",

	# Folder output hasil build (default: <project>\bin\deploy)
	[string]$OutputDir = "",

	# Install ke device/emulator yang terhubung setelah build (via adb)
	[switch]$Install
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

# --- Lokasi script & project -------------------------------------------------
$ScriptDir    = Split-Path -Parent $MyInvocation.MyCommand.Path
$ProjectFile  = Join-Path $ScriptDir "MobileApps.csproj"
$KeystorePath = Join-Path $ScriptDir "srikuning38.keystore"
$KeyAlias     = "srikuning38"
$KeyPass      = "srikuning38"
$StorePass    = "srikuning38"

if (-not (Test-Path $ProjectFile)) {
	Write-Error "Project file tidak ditemukan: $ProjectFile"
	exit 1
}

if (-not (Test-Path $KeystorePath)) {
	Write-Error "Keystore tidak ditemukan: $KeystorePath"
	exit 1
}

if ([string]::IsNullOrWhiteSpace($OutputDir)) {
	$OutputDir = Join-Path $ScriptDir "bin\deploy"
}
New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null

Write-Host ""
Write-Host "==============================================" -ForegroundColor Cyan
Write-Host "  Android Build & Sign - .NET MAUI"           -ForegroundColor Cyan
Write-Host "  Project    : $ProjectFile"                  -ForegroundColor Cyan
Write-Host "  TFM        : $TargetFramework"              -ForegroundColor Cyan
Write-Host "  Config     : $Configuration"                -ForegroundColor Cyan
Write-Host "  Format     : $Format"                       -ForegroundColor Cyan
Write-Host "  Keystore   : $KeystorePath"                 -ForegroundColor Cyan
Write-Host "  Output     : $OutputDir"                    -ForegroundColor Cyan
Write-Host "==============================================" -ForegroundColor Cyan
Write-Host ""

# --- Pastikan dotnet tersedia ------------------------------------------------
$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if (-not $dotnet) {
	Write-Error "dotnet CLI tidak ditemukan. Pastikan .NET SDK sudah terinstall."
	exit 1
}

# --- Publish + sign APK/AAB --------------------------------------------------
Write-Host ">>> Publishing $TargetFramework ($Configuration)..." -ForegroundColor Green

$args = @(
	"publish",
	"`"$ProjectFile`"",
	"-f", $TargetFramework,
	"-c", $Configuration,
	"-p:AndroidKeyStore=true",
	"-p:AndroidSigningKeyStore=`"$KeystorePath`"",
	"-p:AndroidSigningKeyAlias=$KeyAlias",
	"-p:AndroidSigningKeyPass=$KeyPass",
	"-p:AndroidSigningStorePass=$StorePass",
	"-p:AndroidPackageFormats=$Format",
	"--nologo"
)

& $dotnet @args
if ($LASTEXITCODE -ne 0) {
	Write-Error "Build gagal (exit code $LASTEXITCODE)."
	exit $LASTEXITCODE
}

# --- Salin hasil APK/AAB ke folder output ------------------------------------
Write-Host ""
Write-Host ">>> Mencari hasil build..." -ForegroundColor Green

$publishDir = Join-Path $ScriptDir "bin\$Configuration\$TargetFramework\publish"
if (-not (Test-Path $publishDir)) {
	$publishDir = Join-Path $ScriptDir "bin\$Configuration\$TargetFramework"
}

$pattern = if ($Format -eq "aab") { "*.aab" } else { "*.apk" }
$artifacts = Get-ChildItem -Path $publishDir -Filter $pattern -Recurse -File -ErrorAction SilentlyContinue |
	Where-Object { $_.Name -notmatch "unsigned|unaligned" } |
	Sort-Object LastWriteTime -Descending

if (-not $artifacts) {
	Write-Error "Tidak ditemukan file $pattern hasil build di: $publishDir"
	exit 1
}

$timestamp = Get-Date -Format "yyyyMMdd_HHmm"
$destFile = Join-Path $OutputDir "MobileApps-$Configuration-$timestamp.$Format"

Copy-Item -Path $artifacts[0].FullName -Destination $destFile -Force

Write-Host ""
Write-Host ">>> Berhasil!" -ForegroundColor Green
Write-Host "    Artifact : $($artifacts[0].FullName)" -ForegroundColor White
Write-Host "    Disalin  : $destFile" -ForegroundColor White

# --- Opsional: install ke device via adb -------------------------------------
if ($Install) {
	$adb = Get-Command adb -ErrorAction SilentlyContinue
	if (-not $adb) {
		Write-Warning "adb tidak ditemukan di PATH. Install via Android SDK platform-tools."
	}
	else {
		Write-Host ""
		Write-Host ">>> Menginstall ke device..." -ForegroundColor Green
		& adb install -r $destFile
		if ($LASTEXITCODE -ne 0) {
			Write-Warning "adb install gagal (exit code $LASTEXITCODE)."
		}
		else {
			Write-Host ">>> Aplikasi berhasil diinstall." -ForegroundColor Green
		}
	}
}

Write-Host ""
Write-Host "Selesai." -ForegroundColor Cyan
