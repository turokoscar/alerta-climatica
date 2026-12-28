#!/usr/bin/env bash
# Desarrollo: levanta PostGIS, crea las tablas y carga el límite del Perú y los distritos.
set -euo pipefail
cd "$(dirname "$0")/.."
docker compose up -d --wait db
./scripts/descargar-limite.sh
datos="$PWD/datos"
cd backend
dotnet run --project src/AlertaFen.Api -- preparar-bd "$datos/departamentos.geojson" "$datos/distritos.geojson"
