# Packs the libraries in src/ into artifacts/packages as <VersionPrefix>-local, which is the version the
# samples restore by default. Run it once before running a sample, and again after changing the libraries.
#   .\samples\build-local-packages.ps1
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$prefix = ([xml](Get-Content (Join-Path $root 'Directory.Build.props'))).Project.PropertyGroup.VersionPrefix | Where-Object { $_ } | Select-Object -First 1

dotnet pack (Join-Path $root 'FreePdf.sln') -c Release -o (Join-Path $root 'artifacts/packages') -p:Version="$prefix-local"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

# Drop the previously restored copies so the samples pick up the packages just built.
Get-ChildItem (Join-Path $root 'artifacts/samples-nuget-cache') -Directory -Filter 'freepdf*' -ErrorAction SilentlyContinue | Remove-Item -Recurse -Force
Write-Host "Packed FreePdf $prefix-local into artifacts/packages."
