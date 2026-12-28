#!/bin/sh
# Deja en "descargas" lo que busca la app para actualizarse: el .exe con su versión, el ZIP y ultima.txt.
# Uso: tools/preparar-version.sh ruta/FreedomISO.exe "Novedad 1" "Novedad 2"...
set -eu
exe=$1; shift
root=$(cd "$(dirname "$0")/.." && pwd); out=$root/descargas
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$root/src/FreedomISO.csproj")
mkdir -p "$out"
cp "$exe" "$out/FreedomISO-$version.exe"
rm -f "$out/FreedomISO.zip"; zip -qj "$out/FreedomISO.zip" "$exe"
{ echo "$version"; sha256sum "$out/FreedomISO-$version.exe" | cut -d' ' -f1; for line in "$@"; do echo "$line"; done; } > "$out/ultima.txt"
echo "Lista la versión $version"
