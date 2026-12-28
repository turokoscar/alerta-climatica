#!/usr/bin/env bash
# =====================================================================
# Despliegue de Alerta FEN (UI, API y PostGIS) al VPS
#
# - Publica el último commit de la rama actual (git archive).
# - Requiere despliegue/alerta-fen.env (copiar de alerta-fen.env.example).
# - SALTAR_PRUEBAS=1 omite las pruebas.
# =====================================================================
set -euo pipefail
cd "$(dirname "$0")/.."

env_file=despliegue/alerta-fen.env
[ -f "$env_file" ] || { echo "Falta $env_file (copiar de $env_file.example y completar)." >&2; exit 1; }
if grep -q '=.*CAMBIAR' "$env_file"; then echo "$env_file todavía tiene valores CAMBIAR." >&2; exit 1; fi
if [ -n "$(git status --porcelain)" ]; then echo "Hay cambios sin commit: guárdalos antes de desplegar." >&2; exit 1; fi

leer() { sed -n "s/^$1=//p" "$env_file"; }
vps=$(leer VPS)
clave_ssh=$(leer SSH_KEY); clave_ssh=${clave_ssh/#\~/$HOME}
destino=deploy/alerta-fen
compose="sudo docker compose --env-file alerta-fen.env"

if [ "${SALTAR_PRUEBAS:-0}" != 1 ]; then
  echo "=== 1. Pruebas ==="
  (cd backend && dotnet test)
  (cd frontend && npm test -- --watch=false)
fi

echo "=== 2. Preparando $(git log -1 --format='%h %s') ==="
./scripts/descargar-limite.sh
paquete=$(mktemp -d)
trap 'rm -rf "$paquete"' EXIT
git archive HEAD backend frontend despliegue | tar -x -C "$paquete"
cp -r datos "$paquete/"
install -m 600 "$env_file" "$paquete/despliegue/alerta-fen.env"

echo "=== 3. Enviando al VPS ==="
ssh -i "$clave_ssh" "$vps" "mkdir -p ~/$destino"
rsync -az --delete -e "ssh -i $clave_ssh" "$paquete/" "$vps:$destino/"

echo "=== 4. Construyendo (la versión anterior sigue atendiendo) y reemplazando ==="
ssh -i "$clave_ssh" "$vps" "cd ~/$destino/despliegue && $compose build && $compose up -d --wait --wait-timeout 180 alerta-fen-ui"

echo "=== 5. Comprobando ==="
ssh -i "$clave_ssh" "$vps" "sudo docker exec alerta-fen-ui wget -qO- http://127.0.0.1/api/v1/capas >/dev/null && echo 'Web y API responden.'; cd ~/$destino/despliegue && $compose ps"
echo "La primera vez: crear el Proxy Host en Nginx Proxy Manager (ver despliegue/README.md)."
echo "Dirección pública: https://alerta-climatica.oscar-pazos.com"
