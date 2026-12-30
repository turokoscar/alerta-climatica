# Despliegue en el VPS

Dirección pública: **https://alerta-climatica.oscar-pazos.com**

Mismo esquema que los demás proyectos del servidor: Nginx Proxy Manager recibe el tráfico y pone el HTTPS, y el código se envía con `rsync` y se construye en el VPS.

```
Navegador ─HTTPS→ Nginx Proxy Manager ─infra_app-net→ alerta-fen-ui ─interna→ alerta-fen-api ─interna→ alerta-fen-db
```

- Todo vive en `~/deploy/alerta-fen`, con su propio compose. No modifica `~/deploy/apps` ni usa el SQL Server.
- Ningún contenedor publica puertos. La API y la base de datos no son visibles para las otras aplicaciones.
- Límites de memoria: base de datos 512 MB, API 768 MB, web 64 MB. Al construir se usa más memoria por unos minutos, y cargar los distritos ocupa unos 560 MB por unos segundos.

## Primera vez

1. Crear el registro DNS de `alerta-climatica.oscar-pazos.com` (tipo A) apuntando a la IP del VPS.
2. Preparar la configuración. Este archivo no se versiona:
   ```bash
   cp despliegue/alerta-fen.env.example despliegue/alerta-fen.env
   chmod 600 despliegue/alerta-fen.env     # y completar los valores
   ```
3. Desplegar: `./despliegue/deploy_alerta_fen.sh`
4. En Nginx Proxy Manager, crear un **Proxy Host**:
   - Dominio: `alerta-climatica.oscar-pazos.com`. Scheme `http`, host `alerta-fen-ui`, puerto `80`.
   - Activar *Block Common Exploits*. No activar *Cache Assets*: la web ya define su caché.
   - En SSL: certificado nuevo y *Force SSL*. Sin HTTPS, el navegador no entrega la ubicación GPS.

## Actualizar

Hacer commit y ejecutar otra vez `./despliegue/deploy_alerta_fen.sh`. Corre las pruebas, publica el último commit y aplica las migraciones. La versión anterior atiende mientras se construye; el reemplazo la interrumpe unos segundos.

## Operación, dentro del VPS

```bash
cd ~/deploy/alerta-fen/despliegue
sudo docker compose --env-file alerta-fen.env ps
sudo docker logs --tail 50 alerta-fen-api      # "zonas guardadas" confirma la descarga de SENAMHI; "Ríos: N avisos", la API con clave
```

- **Si dice "Falló la lista de avisos de ríos":** 401 es clave incorrecta; 403, que SENAMHI no autoriza la IP del servidor; 429, límite de consultas superado.
- **Volver a una versión anterior:** `git switch --detach <commit>` y desplegar. Si ese commit es previo a una migración, revisar antes la base de datos.
- **Copias de seguridad:** no hacen falta. La base solo guarda datos públicos que se descargan de nuevo.
- **Privacidad:** la web y la API no registran IP ni coordenadas. Nginx Proxy Manager sí registra las IP en sus propios archivos, pero no las coordenadas, que viajan en el cuerpo de la petición.
