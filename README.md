# Alerta FEN

Aplicación web para que cualquier poblador del Perú consulte si hay avisos de lluvia o huaicos en su zona y qué tan peligroso es el terreno. **Proyecto universitario, no oficial.**

Las decisiones y el plan están en dos ADR: el de la API (`ADR API de peligros e información hidrometeorológica/`) y el de interfaz y clima (`ADR Interfaz y clima/`).

## Requisitos

.NET SDK 10, Node 24.15 o superior (`nvm use` dentro de `frontend/`) y Docker.

## Puesta en marcha

```bash
./scripts/preparar-bd.sh                                  # PostGIS, tablas, límite del Perú y distritos (repetir si hay migraciones nuevas)
cd backend && dotnet run --project src/AlertaFen.Api      # http://localhost:5080
cd frontend && npm install && npm start                   # http://localhost:4200
```

En la primera carga, EF Core muestra un `fail` sobre `__EFMigrationsHistory`: la tabla aún no existe y es normal.

## Backend: arquitectura en capas

| Capa | Contiene | Depende de |
| --- | --- | --- |
| `AlertaFen.Domain` | Capas de peligro, estados y sus reglas | Solo NetTopologySuite |
| `AlertaFen.Application` | Casos de uso, validaciones e interfaces | Domain |
| `AlertaFen.Infrastructure` | EF Core, PostGIS y adaptadores de las fuentes | Application |
| `AlertaFen.Api` | Controladores, errores, límite de peticiones, configuración | Application e Infrastructure |

Para añadir una fuente: implementar `IFuenteCapa` en Infrastructure y registrarla en su `DependencyInjection.cs`. Mientras una capa no tenga adaptador, la API la devuelve como `no_disponible`.

**INGEMMET** (inundación, movimientos en masa y zonas críticas ante El Niño) ya está conectado y se consulta en línea. Dirección, rutas y tiempos se cambian en la sección `Ingemmet` de la configuración.

**Provías Nacional** (carreteras afectadas): la lista la pide el navegador del visitante (`frontend/src/app/core/viales.ts`), porque Provías rechaza las conexiones desde fuera del Perú. Su dirección está permitida en `frontend/nginx.conf`.

**SENAMHI** (lluvia y huaicos de 24 horas, y avisos meteorológicos de lluvia): la propia API descarga los avisos en segundo plano y los guarda en PostGIS. Los tiempos se cambian en la sección `Avisos`; con `Avisos__IngestaActiva=false` se desactiva.

**Dengue y leptospirosis** (sala diaria del CDC-MINSA): se lee una vez al día y se guarda en la tabla `reporte_salud`. El registro dice "Salud: reporte con corte al…" cuando se guarda.

**Ríos** (API de SENAMHI, con clave): se pasa en la variable `Senamhi__ApiKey`. Sin ella, la app funciona y dice que no pudo comprobar los ríos.

## Frontend

- `src/app/core`: modelos, cliente de la API y GPS.
- `src/app/consulta`: página, mapa (punto o zona, tocando o escribiendo coordenadas), resultado y lenguaje sencillo. `resumen.ts` decide qué aviso encabeza la pantalla; `escena.ts` e `iconos.ts` contienen los dibujos.

## Pruebas

```bash
cd backend && dotnet test
cd frontend && npm test -- --watch=false
```

## Despliegue

Ver [despliegue/README.md](despliegue/README.md). La contraseña de `docker-compose.yml` es solo para desarrollo local.
