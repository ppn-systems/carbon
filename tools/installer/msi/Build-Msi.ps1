param(
    [Parameter(Mandatory = $true)]
    [string]$Version,

    [Parameter(Mandatory = $false)]
    [string]$InstallerExePath = "",

    [Parameter(Mandatory = $true)]
    [string]$OutputMsi
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..\..")).Path
$iconPath = Join-Path $repoRoot "resources\ui\app_icon.ico"
$licenseRtfPath = Join-Path $PSScriptRoot "Eula.rtf"
$wxsPath = Join-Path $PSScriptRoot "Package.wxs"

if (-not (Test-Path $iconPath)) {
    throw "Carbon icon not found at $iconPath"
}

if (-not (Test-Path $licenseRtfPath)) {
    throw "EULA RTF not found at $licenseRtfPath"
}

if ([string]::IsNullOrWhiteSpace($InstallerExePath)) {
    $csproj = Join-Path $repoRoot "tools\installer\Carbon.Installer\Carbon.Installer.csproj"
    $publishDir = Join-Path $repoRoot "artifacts\publish\Carbon.Installer\release_win-x64"

    if (-not (Get-Command cl.exe -ErrorAction SilentlyContinue)) {
        $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
        if (Test-Path $vswhere) {
            $vsPath = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
            if (-not [string]::IsNullOrWhiteSpace($vsPath)) {
                $vcvars = Join-Path $vsPath "VC\Auxiliary\Build\vcvars64.bat"
                if (Test-Path $vcvars) {
                    $envDump = cmd.exe /c "`"$vcvars`" >nul && set"
                    foreach ($line in $envDump) {
                        if ($line -match '^([^=]+)=(.*)$') {
                            [Environment]::SetEnvironmentVariable($matches[1], $matches[2], 'Process')
                        }
                    }
                }
            }
        }
    }

    dotnet publish $csproj -c Release -r win-x64 -p:PublishAot=true -p:Version="$Version"
    $InstallerExePath = Join-Path $publishDir "Installer.exe"
}

$resolvedInstaller = (Resolve-Path $InstallerExePath).Path
if (-not (Test-Path $resolvedInstaller)) {
    throw "Installer executable not found at $resolvedInstaller"
}

# Verify Windows GUI PE subsystem (2) so launching Installer.exe never flashes a console window.
$bytes = [System.IO.File]::ReadAllBytes($resolvedInstaller)
$peOffset = [BitConverter]::ToInt32($bytes, 60)
$subsystem = [BitConverter]::ToUInt16($bytes, $peOffset + 92)
if ($subsystem -ne 2) {
    throw "$resolvedInstaller has PE subsystem $subsystem, expected 2 (Windows GUI)"
}

$cleanVersion = $Version.Trim().TrimStart('v', 'V')
$numericPart = ($cleanVersion -split '[-+]')[0]
$parts = $numericPart -split '\.'
while ($parts.Count -lt 3) { $parts += "0" }
$msiVersion = "$($parts[0]).$($parts[1]).$($parts[2])"
if ($parts.Count -ge 4 -and [int]$parts[3] -gt 0) {
    $msiVersion = "$msiVersion.$($parts[3])"
}

# Deterministic UpgradeCode GUID so MSI upgrades cleanly replace prior bootstrapper packages.
$seedBytes = [System.Text.Encoding]::UTF8.GetBytes("ppn-systems.carbon.installer.msi")
$hash = [System.Security.Cryptography.SHA256]::HashData($seedBytes)
$guidBytes = New-Object byte[] 16
[Array]::Copy($hash, 0, $guidBytes, 0, 16)
$guidBytes[6] = ($guidBytes[6] -band 0x0F) -bor 0x40
$guidBytes[8] = ($guidBytes[8] -band 0x3F) -bor 0x80
$upgradeCode = ([Guid]::new($guidBytes)).ToString("D").ToUpperInvariant()

$outputParent = Split-Path -Parent $OutputMsi
if (-not [string]::IsNullOrWhiteSpace($outputParent)) {
    $null = New-Item -ItemType Directory -Path $outputParent -Force
}

wix build $wxsPath -arch x64 `
    -ext WixToolset.UI.wixext `
    -d MsiVersion="$msiVersion" `
    -d UpgradeCode="$upgradeCode" `
    -d IconPath="$iconPath" `
    -d LicenseRtfPath="$licenseRtfPath" `
    -d InstallerExePath="$resolvedInstaller" `
    -o $OutputMsi

if (-not (Test-Path $OutputMsi) -or (Get-Item $OutputMsi).Length -le 0) {
    throw "WiX build did not produce a valid MSI at $OutputMsi"
}

Write-Host "Built Carbon Bootstrapper MSI: $OutputMsi (UpgradeCode=$upgradeCode, Version=$msiVersion)"
