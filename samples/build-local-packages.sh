#!/usr/bin/env bash
# Packs the libraries in src/ into artifacts/packages as <VersionPrefix>-local, which is the version the
# samples restore by default. Run it once before running a sample, and again after changing the libraries.
#   samples/build-local-packages.sh
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
prefix="$(sed -n 's:.*<VersionPrefix>\(.*\)</VersionPrefix>.*:\1:p' "$root/Directory.Build.props")"

dotnet pack "$root/FreePdf.sln" -c Release -o "$root/artifacts/packages" -p:Version="$prefix-local"

# Drop the previously restored copies so the samples pick up the packages just built.
rm -rf "$root"/artifacts/samples-nuget-cache/freepdf*
echo "Packed FreePdf $prefix-local into artifacts/packages."
