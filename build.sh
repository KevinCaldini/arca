#!/usr/bin/env bash
# Gera publish/Arca.exe e installer/Arca-Instalador-X.Y.Z.exe
# Requer: .NET SDK 10 e NSIS (makensis).
# Uso: ./build.sh            -> Arca-Instalador-X.Y.Z.exe
#      ./build.sh teste      -> Arca-Instalador-X.Y.Z-teste.exe
set -euo pipefail
cd "$(dirname "$0")"
VERSION=$(grep -oP '(?<=<Version>)[^<]+' src/Arca/Arca.csproj)
OUT="Arca-Instalador-$VERSION${1:+-$1}.exe"
rm -rf publish
dotnet publish src/Arca/Arca.csproj -c Release -o publish
(cd installer && makensis -V2 -DVERSION="$VERSION" -DOUTNAME="$OUT" arca.nsi)
echo "Pronto: installer/$OUT"
