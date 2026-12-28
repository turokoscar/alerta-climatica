#!/usr/bin/env bash
# Descarga los departamentos oficiales, si aún no están en datos/.
set -euo pipefail
cd "$(dirname "$0")/.."
archivo=datos/departamentos.geojson
[ -s "$archivo" ] && exit 0
mkdir -p datos
curl -fsS --max-time 120 --retry 2 -G -o "$archivo.tmp" "https://idesep.senamhi.gob.pe/geoserver/g_00_02/ows" \
  -d service=WFS -d version=1.0.0 -d request=GetFeature \
  -d typeName=g_00_02:00_02_002_03_000_000_0000_00_00 \
  -d outputFormat=application/json -d srsName=EPSG:4326
mv "$archivo.tmp" "$archivo"
