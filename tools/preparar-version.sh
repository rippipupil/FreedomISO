#!/bin/sh
# Prepara lo que hay que subir a una versión nueva de GitHub: FreedomISO.exe, FreedomISO.zip y ultima.txt.
# Uso: tools/preparar-version.sh ruta/FreedomISO.exe carpeta "Novedad 1" "Novedad 2"...
set -eu
exe=$1; out=$2; shift 2
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$(dirname "$0")/../src/FreedomISO.csproj")
mkdir -p "$out"
cp "$exe" "$out/FreedomISO.exe"
(cd "$out" && rm -f FreedomISO.zip && zip -q FreedomISO.zip FreedomISO.exe)
{ echo "$version"; sha256sum "$out/FreedomISO.exe" | cut -d' ' -f1; for line in "$@"; do echo "$line"; done; } > "$out/ultima.txt"
echo "Listo para la versión v$version"
