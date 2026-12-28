#!/usr/bin/env bash
# Desarrollo: levanta PostGIS, crea las tablas y carga el límite del Perú.
set -euo pipefail
cd "$(dirname "$0")/.."
docker compose up -d --wait db
./scripts/descargar-limite.sh
archivo="$PWD/datos/departamentos.geojson"
cd backend
dotnet run --project src/AlertaFen.Api -- preparar-bd "$archivo"
