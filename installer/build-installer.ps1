<#
.SYNOPSIS
    Builds the Release single-file publish and wraps it in a TeinteLab setup.

.DESCRIPTION
    The version is read from src\TeinteLab.App\TeinteLab.App.csproj, so the
    setup always matches the published executable. The result lands in
    dist\TeinteLab-Setup-<version>.exe and upgrades any previous installation
    in place (stable AppId), preserving all user data, which lives outside
    the install directory.

    Run from a local (non-UNC) checkout: the Windows App SDK manifest step
    fails on UNC paths. Requires Inno Setup 6 (ISCC.exe) on PATH or under
    "C:\Program Files (x86)\Inno Setup 6".
#>

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$csproj = Join-Path $root 'src\TeinteLab.App\TeinteLab.App.csproj'
$version = (Select-String -Path $csproj -Pattern '<Version>([^<]+)</Version>').Matches[0].Groups[1].Value
if ([string]::IsNullOrWhiteSpace($version)) {
    throw "Could not read <Version> from $csproj"
}

$publishDir = Join-Path $root 'src\TeinteLab.App\bin\Release\net8.0-windows10.0.22621.0\win-x64\publish'

Write-Host "Publishing TeinteLab $version ..."
dotnet publish $csproj -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed" }

$iscc = Get-Command ISCC.exe -ErrorAction SilentlyContinue
if ($iscc) {
    $isccPath = $iscc.Source
} elseif (Test-Path 'C:\Program Files (x86)\Inno Setup 6\ISCC.exe') {
    $isccPath = 'C:\Program Files (x86)\Inno Setup 6\ISCC.exe'
} else {
    throw 'ISCC.exe (Inno Setup 6) not found. Install Inno Setup 6 first.'
}

Write-Host "Building TeinteLab-Setup-$version.exe ..."
& $isccPath "/DMyAppVersion=$version" "/DSourceDir=$publishDir" (Join-Path $PSScriptRoot 'TeinteLab.iss')
if ($LASTEXITCODE -ne 0) { throw 'ISCC failed' }

Write-Host "Done: dist\TeinteLab-Setup-$version.exe"
