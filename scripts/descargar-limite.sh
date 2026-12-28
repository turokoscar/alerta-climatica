#!/usr/bin/env bash
# Descarga los departamentos y distritos oficiales, si aún no están en datos/.
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p datos

descargar() { # <archivo> <capa>
  local archivo="datos/$1"
  [ -s "$archivo" ] && return 0
  # SENAMHI descarta cerca de la mitad de las conexiones nuevas: conviene abandonar pronto y reintentar.
  curl -fsS --compressed --connect-timeout 5 --max-time 180 --retry 8 --retry-delay 1 --retry-all-errors \
    -G -o "$archivo.tmp" "https://idesep.senamhi.gob.pe/geoserver/g_00_02/ows" \
    -d service=WFS -d version=1.0.0 -d request=GetFeature -d "typeName=g_00_02:$2" \
    -d outputFormat=application/json -d srsName=EPSG:4326
  mv "$archivo.tmp" "$archivo"
}

descargar departamentos.geojson 00_02_002_03_000_000_0000_00_00
descargar distritos.geojson 00_02_004_03_000_000_0000_00_00
