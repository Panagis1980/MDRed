# build.ps1 - build MDRed (Windows Forms, .NET 8)
#
#   src\          the source (MDREd.sln / MDREd.csproj)                tracked on GitHub
#   build\MDRed\  the Release build for development (MDREd.exe + files) local only
#   dist\         the release: ONE self-contained exe, MDRed-<version>.exe   local only
#   tools\        test harness (local only, see tools\README.md)
#   samples\      your .mdr / .mdv files for testing                   local only
#   test-out\     files written by the tests                           local only
#
# Usage:  .\build.ps1            build the development version into build\MDRed
#         .\build.ps1 -Package   make the single-file release: dist\MDRed-<version>.exe

param([switch]$Package)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$proj = Join-Path $root 'src\MDREd.csproj'
$out  = Join-Path $root 'build\MDRed'

Push-Location $root
try {
    if (-not $Package) {
        Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue
        & dotnet build $proj -c Release -o $out
        if ($LASTEXITCODE -ne 0) { throw 'build failed' }
        $exe = Join-Path $out 'MDREd.exe'
        if (-not (Test-Path $exe)) { throw "no $exe" }
        Write-Host "built $exe (file version $((Get-Item $exe).VersionInfo.FileVersion))"
        return
    }

    # the release: one exe that carries the .NET runtime, so nothing else needs installing
    [xml]$csproj = Get-Content $proj
    $version = $csproj.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
    if (-not $version) { throw 'set <Version> in src\MDREd.csproj first' }

    $publish = Join-Path $root 'build\publish'
    Remove-Item $publish -Recurse -Force -ErrorAction SilentlyContinue
    & dotnet publish $proj -c Release -r win-x64 --self-contained true `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true -p:DebugType=none -o $publish
    if ($LASTEXITCODE -ne 0) { throw 'publish failed' }

    New-Item -ItemType Directory -Force (Join-Path $root 'dist') | Out-Null
    $release = Join-Path $root "dist\MDRed-$version.exe"
    Copy-Item (Join-Path $publish 'MDREd.exe') $release -Force
    $mb = [math]::Round((Get-Item $release).Length / 1MB, 1)
    Write-Host "packaged $release ($mb MB, single file, no install needed)"
} finally {
    Pop-Location
}
