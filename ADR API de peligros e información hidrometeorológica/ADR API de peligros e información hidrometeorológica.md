# ADR: API de peligros e información hidrometeorológica

28 dic 2026 · @Oscar Javier Pazos Mogollon

## Estado y contexto

**Estado: propuesto.** Se construirá una API en .NET que reúna datos de peligros, lluvia, ríos y sismos de entidades peruanas, con un cliente web en Angular.

**Revisión del 28 dic 2026:** incorpora el análisis de los dos prototipos y nuevas pruebas de los servicios de INGEMMET, IGP, ANA y SENAMHI. Cambian el modo de acceso por fuente, la semántica de los estados y el contrato.

Punto de partida: dos prototipos HTML, uno con consultas reales a INGEMMET y otro con la interfaz ciudadana y datos simulados. Cada fuente publica con protocolos, formatos y disponibilidad distintos. La API debe ofrecer un solo contrato y decir siempre de dónde sale cada dato y de cuándo es.

**Titular:** proyecto personal universitario, sin fines de lucro. No representa a ninguna entidad del Estado, y la aplicación debe decirlo de forma visible. No usa logotipos oficiales sin permiso.

**Usuarios y alcance:** aplicación pública y gratuita, sin registro, para cualquier poblador del Perú. La persona marca un punto, dibuja un polígono o usa su GPS, y ve si hay avisos de lluvia o huaicos en la zona y qué tan propenso es el terreno a inundaciones y derrumbes, con su nivel. Solo se consultan lugares dentro del Perú.

**Fuera de alcance:** emitir alertas propias, sustituir los avisos oficiales o consultar lugares de otros países.

**Interfaz y clima:** la etapa 4 se detalla en el [ADR de interfaz y clima](../ADR%20Interfaz%20y%20clima/ADR%20Interfaz%20y%20clima.md).

## Qué aportan los prototipos

El prototipo A demuestra la consulta real; el B define la experiencia ciudadana. El producto toma la lógica de A y la interfaz de B. El análisis se hizo leyendo el código.

| Aspecto | A. `consulta_peligros_peru.html` | B. GeoAlerta Perú (Stitch) |
| --- | --- | --- |
| Datos | Reales, dos capas de INGEMMET | Simulados, tres escenarios fijos |
| Mapa | Leaflet, seis mapas base, capas y leyenda oficiales | Dibujo SVG sin georreferencia; el zoom no funciona |
| Consulta | Punto, polígono, coordenadas y GPS | El resultado depende del escenario, no de la geometría |
| Fuentes | INGEMMET | INGEMMET, ANA, SENAMHI, IGP y CENEPRED |
| Se conserva | Arrastrar punto, deshacer vértice, transparencia, copiar resultado, aviso de resultado incompleto | Reporte por fuente, etiquetas de estado, advertencia visible, estado de fuentes, detalle de punto crítico |

**No debe pasar al producto:**

- **JSONP (A).** Es el respaldo ante CORS y ejecuta código remoto en la página. Lo reemplaza la API.
- **Búsqueda con destino por defecto (B).** Todo texto no reconocido abre Chosica, incluso "Rímac" o unas coordenadas. Si no hay coincidencia, se debe decir.
- **Fecha de consulta mostrada como fecha del dato (B).** Son dos campos distintos.
- **Mensajes que mezclan casos (B).** "Sin sismos recientes o servicio no disponible" oculta una caída de la fuente.
- **Estados contradictorios (B).** En Piura el reporte marca IGP como `no_disponible` y la pestaña de estado lo muestra `ok`.
- **Área inventada (B).** Se calcula como número de vértices × 0,42 km².
- **Avisos fuera de su pestaña (B).** "Avisos y sismos" no muestra los avisos de SENAMHI.
- **Datos simulados con apariencia oficial (B).** Códigos ANA, resoluciones, población expuesta y números de aviso necesitan el rótulo "Datos simulados" en toda demostración.

Los niveles simulados de INGEMMET en B no coinciden con el servicio real en ninguno de los tres puntos:

| Punto de B | Inundación: B → real | Movimientos en masa: B → real |
| --- | --- | --- |
| Chosica (-11.9365, -76.6978) | Medio → **Bajo** | Alto → **Media** |
| Lima Centro (-12.0432, -77.0282) | Medio → **Alto** | Bajo → **Muy baja** |
| Catacaos (-5.2683, -80.6744) | Muy Alto → **Alto** | No mostrado → **Baja** |

La capa de inundación solo tiene Bajo, Medio y Alto: "Muy Alto" no existe en ella.

## Fuentes de datos

INGEMMET, IGP y las capas WFS de SENAMHI responden consultas reales. La API REST de SENAMHI espera la aprobación de la cuenta. ANA está detenido y CENEPRED requiere validación.

| Entidad | Datos | Acceso | Situación al 28/12/2026 |
| --- | --- | --- | --- |
| [SENAMHI](https://observatorio.senamhi.gob.pe/investigadores/interoperabilidad) | Avisos, estaciones, hidrología, clima | WMS, WFS y API REST | **WMS y WFS:** libres, sin cuenta. El WFS está probado y no envía cabeceras CORS; el servidor fue inestable en las pruebas. **[API REST](https://observatorio.senamhi.gob.pe/investigadores/interoperabilidad/apis):** requiere cuenta aprobada y API key. Solicitud enviada, en revisión |
| [INGEMMET](https://geocatmin.ingemmet.gob.pe/arcgis/rest/services) | Susceptibilidad a inundación y movimientos en masa | ArcGIS REST | Consultas probadas por punto (ambas capas) y polígono (inundación). Inundación: 2 293 120 polígonos; movimientos en masa: 4 685 479. No declaran fecha del dato. Sin cabeceras CORS en la prueba. El servidor no envía su certificado intermedio; .NET 10 en Linux completó la cadena sin cambios. El 28/12/2026 por la tarde respondió errores 502 y 504 |
| [ANA](https://geosnirh.ana.gob.pe/server/rest/services/Inundaciones/Informacion_ANA/MapServer) | Puntos críticos, fajas marginales | ArcGIS REST | **Detenido:** responde error 500, "not started", y su carpeta no lista servicios. En la revisión anterior no declaraba la operación Query. Hay que ubicar otro servicio o pedir los datos |
| [IGP](https://ide.igp.gob.pe/arcgis/rest/services/monitoreocensis/Sismicidad/MapServer/0) | Sismos reportados | ArcGIS REST | Consulta JSON probada: 899 registros, el último del 28/12/2026. Dos registros no tienen fecha ni coordenadas. Falta confirmar si la hora es UTC o de Perú |
| [CENEPRED](https://www.idep.gob.pe/wms/wms_cenepred.html) | Escenarios de riesgo, evaluaciones | WMS y ArcGIS REST | **[SIGRID](https://sigrid.cenepred.gob.pe/sigridv3/mapa):** tiene servicios ArcGIS REST, pero su `robots.txt` excluye `/arcgis/` del acceso automatizado. No se consulta desde la aplicación hasta tener autorización escrita de CENEPRED |
| INDECI | Emergencias | Por confirmar | No revisado |

### INGEMMET: "Perú en Alerta 2026"

[Aplicación pública de INGEMMET](https://experience.arcgis.com/experience/a7e51d8de498487b9e58ca31582c5e09) sobre peligros geológicos y zonas críticas. Capas revisadas el 28/12/2026:

| Capa | Contenido | Uso |
| --- | --- | --- |
| `ZonaCriticaNiño2026` (ArcGIS Online) | 1571 zonas críticas ante El Niño 2026-2027: lugar, tipo de peligro, distrito y recomendación | **Integrada:** zonas a menos de 1 km del lugar consultado |
| `Zonas_criticas_INGEMMET_2026` (ArcGIS Online) | 2186 zonas críticas a nivel nacional | Trabajo futuro |
| `SERV_PERU_ALERTA_V/MapServer/1` (GEOCATMIN) | 30 zonas críticas en alerta por lluvias | Por evaluar: podría servir como aviso del día |

- `ZonaCriticaNiño2026` está en un servidor distinto de GEOCATMIN y respondió mientras este fallaba.
- El radio de 1 km es una elección del proyecto, no de INGEMMET. Conviene validarlo con el asesor o con la entidad.
- La ubicación consultada se envía a servidores de Esri, sin datos de la persona. Con permiso para copiar la capa, la consulta sería local.

### SENAMHI: qué se puede usar ya

Capas WFS en `https://idesep.senamhi.gob.pe/geoserver/{espacio}/ows`, probadas el 28/12/2026:

| Capa | Contenido | Resultado de la prueba |
| --- | --- | --- |
| `g_prono_pp_24h:view_aviso24h` | Peligro por lluvia, 24 horas | 15 polígonos con fecha del día. La consulta por punto funciona |
| `g_acti_quebrada:view_av_activ_qdra` | Posible activación de quebradas (huaicos) por distrito | 11 964 polígonos con fecha del día. La consulta por punto funciona |
| `dhi-seh-sonics:SONICS` | Aviso de inundación fluvial | 3 polígonos con fecha 25/12, aunque se declara diaria |
| `g_aviso:view_aviso` | Avisos meteorológicos, con inicio y fin de vigencia | Exige número de aviso, mapa y año: `viewparams=qry:544_1_2026`. En uso desde el 29/12/2026 (decisión 15 del ADR de interfaz y clima) |

Reglas que salen de estas pruebas:

- **Los niveles no son comparables entre capas.** En SONICS, Nivel 3 es rojo; en quebradas, el rojo es Nivel 4. Se guardan el nivel y el color de cada producto.
- **Colores de lluvia y quebradas**, según la leyenda oficial: Nivel 1 blanco (sin aviso), Nivel 2 amarillo (moderado), Nivel 3 naranja (fuerte) y Nivel 4 rojo (extremo).
- **No se muestran los textos de la capa de lluvia.** El 28/12/2026 traía la misma descripción y recomendación en los cuatro niveles, y hablaban de quebradas.
- **La vigencia viene en UTC.** Un aviso que rige desde la medianoche de Perú aparece como 05:00Z. Se convierte a hora de Perú solo al mostrarlo.
- **El servidor es inestable.** Varias peticiones superaron los 25 segundos y otras respondieron en menos de uno. Las consultas del usuario leen la copia local, no el WFS.
- **Se compara la `fecha` de cada capa con el día actual.** SONICS habría aparecido como vigente con datos de tres días antes.

La API REST usa la base `https://servicios.senamhi.gob.pe/api`, la cabecera `apikey` y límites por día y por minuto asignados a cada cuenta. Sirve para listar avisos y, por confirmar en su documentación, para series de estaciones. El catálogo de endpoints no se ha revisado. No se usarán los servicios internos del portal para eludir la aprobación.

**Campos que B muestra y ninguna fuente ha confirmado:** prioridad, población expuesta, resolución de faja marginal y última inspección (ANA), y nivel de riesgo por distrito (CENEPRED). No entran al contrato hasta verificarlos.

⚠️ No se encontraron términos de uso en las páginas revisadas. Antes de producción, pedir autorización escrita a cada entidad mediante solicitud del autor, de preferencia con carta de respaldo de la universidad. No se cuenta con la Plataforma de Interoperabilidad del Estado (PIDE), orientada a entidades públicas. Revisar también las condiciones de los mapas base (Esri y OpenTopoMap en el prototipo A).

## Qué puede responder la aplicación

| Pregunta del poblador | ¿Hay aviso para hoy? | ¿El terreno es propenso? |
| --- | --- | --- |
| Lluvia fuerte | Sí, SENAMHI 24 horas | No aplica |
| Huaico | Sí, SENAMHI quebradas, por distrito | Sí, INGEMMET movimientos en masa y zonas críticas cercanas |
| Derrumbe o deslizamiento | **No se encontró fuente de avisos** | Sí, INGEMMET movimientos en masa y zonas críticas cercanas |
| Inundación por río | SONICS, como trabajo futuro | Sí, INGEMMET inundación fluvial |

El resultado separa siempre dos bloques: **"Avisos para hoy"** y **"Peligro del terreno"**. No se combinan en un puntaje propio. Para derrumbes se indica que solo se conoce la propensión del terreno, no si ocurrirá hoy.

## Decisión de arquitectura

Se adopta una **API monolítica con arquitectura en capas en .NET 10 (LTS)**, Angular 22, PostgreSQL con PostGIS y un adaptador independiente por fuente.

| Capa | Responsabilidad |
| --- | --- |
| Domain | Capas de peligro, estados y sus reglas |
| Application | Casos de uso, validaciones e interfaces |
| Infrastructure | PostGIS y adaptadores de las fuentes |
| Api | Controladores, errores y límite de peticiones |

Domain y Application no dependen de Infrastructure: esta implementa las interfaces que define Application.

```mermaid
flowchart TD
    W["Angular 22 + Leaflet<br/>mapa, punto o polígono, reporte"] --> A["API .NET 10 (en capas)<br/>contrato único, seguridad, fuente, fecha y estado"]
    A -->|lee| D[("PostgreSQL + PostGIS<br/>réplicas, caché, historial")]
    A -->|modo en línea| P["Adaptadores<br/>uno por fuente"]
    I["Worker de ingesta"] -->|guarda| D
    I --> P
    P -->|WFS, ArcGIS REST| F["Fuentes del Estado<br/>SENAMHI, INGEMMET, ANA, IGP, CENEPRED"]
```

1. **Sin llamadas directas del navegador a las fuentes.** Permite caché, control de errores y evita el bloqueo CORS y el JSONP del prototipo A. Las imágenes de capas también pasan por la API.
2. **Modo de acceso por fuente, configurable:** `replicada`, `en_linea` o `excluida`.

   | Fuente | Modo inicial | Motivo |
   | --- | --- | --- |
   | INGEMMET | `en_linea`, con caché si se autoriza | Son casi 7 millones de polígonos y el servicio entrega 1000 o 2000 por petición. Para replicar, pedir el archivo completo a la entidad |
   | SENAMHI WFS | `replicada` con worker | Cambia cada día y no requiere cuenta |
   | IGP | `excluida` | Trabajo futuro; servicio ya probado |
   | SENAMHI API REST | `excluida` | Hasta recibir la API key; luego `replicada`, dentro de los límites de la cuenta |
   | ANA, CENEPRED | `excluida` | Hasta validar servicio y autorización |

3. **Puertos y adaptadores.** Cada fuente implementa una interfaz común; cambiar una no afecta a las demás.
4. **Tolerancia a fallos.** Reintentos, tiempos límite y corte de circuito con `Microsoft.Extensions.Http.Resilience`. Si una fuente cae, se entrega el último dato marcado como `desactualizado`; si no hay copia para esa geometría, `no_disponible`.
5. **Geometrías con NetTopologySuite** y EF Core, almacenadas en EPSG:4326. Las áreas se calculan con tipo `geography` o una proyección métrica, nunca en grados.
6. **Niveles originales por capa.** Inundación usa tres niveles y movimientos en masa cinco. Se muestran la etiqueta y la leyenda de la entidad, sin unificarlas. Un código desconocido, como el `GRIDCODE` 0 hallado en movimientos en masa, se informa como `sin_clasificar`.
7. **TLS siempre validado.** Si el entorno de despliegue no completa la cadena de INGEMMET, se agrega el certificado intermedio al almacén de confianza. No se desactiva la validación.
8. **Un solo despliegue.** El worker corre como `BackgroundService` dentro de la API, para reducir costo y operación. El código de ingesta queda en Infrastructure, separado de los controladores. Se publica en un VPS con Docker detrás de Nginx Proxy Manager, que pone el HTTPS. La API y la base de datos quedan en una red privada.
9. **API key de SENAMHI solo en el servidor.** Se guarda en un gestor de secretos, nunca en Angular ni en el repositorio. El worker controla el consumo para no superar los límites.
10. **Acceso anónimo.** No hay cuentas ni inicio de sesión. La protección es límite de peticiones, tamaño máximo de polígono, y caché para la web y las teselas; un CDN solo si el uso crece. El límite por IP debe ser holgado, porque muchos celulares comparten la misma IP del operador.
11. **Solo territorio peruano.** La API valida la geometría contra el límite nacional oficial, no contra un rectángulo, que incluye zonas de países vecinos. Fuera del Perú responde con un error claro. No se bloquea por la IP del usuario: fallaría con VPN o roaming.
12. **Ubicación privada.** Las coordenadas viajan en el cuerpo de la petición, nunca en la URL, y no se guardan en registros ni en analítica. Hay que revisar las obligaciones de la Ley N.° 29733.

## Contrato de la API

Una consulta recibe una geometría GeoJSON y devuelve un resultado por cada capa, aunque alguna fuente falle.

| Método y ruta | Devuelve | Alcance |
| --- | --- | --- |
| `POST /api/v1/consultas` | Avisos vigentes y peligro del terreno en un punto o polígono. Acepta la precisión del GPS en metros | 2 meses |
| `GET /api/v1/avisos?ubigeo=` | Avisos vigentes por departamento, provincia o distrito. En el MVP: lluvia en 24 horas y quebradas | 2 meses |
| `GET /api/v1/estaciones?bbox=` | Estaciones en un área | Futuro |
| `GET /api/v1/estaciones/{id}/series` | Lluvia o caudal por periodo | Futuro |
| `GET /api/v1/sismos?desde=&bbox=` | Sismos reportados | Futuro |
| `GET /api/v1/puntos-criticos?bbox=` | Puntos críticos de ANA, cuando se valide la fuente | Futuro |
| `GET /api/v1/lugares?q=` | Lugares que coinciden con el texto; lista vacía si no hay | Futuro |
| `GET /api/v1/capas` | Capas, escala, leyenda y atribución | 2 meses |
| `GET /api/v1/capas/{id}/teselas/{z}/{x}/{y}.png` | Imagen de la capa para el mapa | 2 meses |
| `POST /api/v1/reportes` | Reporte PDF o Excel de una consulta | Futuro |
| `GET /api/v1/fuentes/estado` | Disponibilidad y última actualización | 2 meses |

```json
{
  "consultadoEn": "2026-12-28T13:00:00-05:00",
  "advertencia": "Resultado referencial. No reemplaza una evaluación técnica del predio ni los avisos oficiales.",
  "resultados": [
    {
      "tema": "inundacion_fluvial",
      "nombre": "Inundación por crecida de ríos",
      "tipo": "terreno",
      "fuente": "INGEMMET",
      "escala": "1:1000000",
      "estado": "ok",
      "motivo": null,
      "niveles": [{ "codigo": 4, "etiqueta": "Alto" }],
      "lugares": [],
      "fechaDato": null,
      "obtenidoEn": "2026-12-28T13:00:00-05:00",
      "completo": true
    }
  ]
}
```

- **Tipo:** `aviso` rige hoy; `terreno` es permanente. La interfaz los muestra en bloques separados.
- **Lugares:** solo en `zonas_criticas`: nombre, peligro, distrito y distancia en metros de hasta 10 lugares, del más cercano al más lejano.
- **Fechas:** `consultadoEn` es la hora de la consulta; `obtenidoEn`, cuándo la API obtuvo el dato; `fechaDato`, la fecha declarada por la entidad. Si es `null`, se muestra "Fecha no informada por la entidad".
- **Precisión del GPS:** si el círculo de precisión toca varios niveles, se devuelven todos y se avisa que la ubicación es aproximada.
- **Resultado incompleto:** `completo` es `false` si la fuente recortó la respuesta. Para polígonos se piden valores distintos de nivel, no todos los elementos. El porcentaje de área por nivel requiere réplica.

| `estado` | Significado | Texto para el ciudadano |
| --- | --- | --- |
| `ok` | La fuente respondió y hay dato vigente | El nivel o elemento encontrado |
| `desactualizado` | Se entrega la última copia | "Dato del [fecha]; la fuente no respondió" |
| `sin_dato` | La fuente respondió, sin información para el lugar | "Sin información. No significa que no haya peligro" |
| `no_disponible` | La fuente falló y no hay copia | "No se pudo consultar" |

`sin_dato` exige un `motivo`: `fuera_de_cobertura`, `sin_cruce` o `sin_clasificar`. Si la fuente no permite distinguirlos, se usa `no_determinado`. La interfaz nunca muestra los códigos internos.

**Listas (avisos, estaciones, sismos, puntos críticos):** incluyen siempre `fuente`, `estado`, `obtenidoEn` y `elementos`. Una lista vacía solo equivale a "sin avisos vigentes" cuando `estado` es `ok`.

**Avisos:** cada uno lleva inicio y fin de vigencia. Si la capa solo trae `fecha`, como lluvia y quebradas, la regla para calcular la vigencia se confirma con SENAMHI; mientras tanto se usan 24 horas, como indica su web (ver la decisión 15 del ADR de interfaz y clima). Uno vencido no se presenta como vigente, aunque sea la última copia. Los avisos se guardan en PostGIS así:

- La API revisa cada 15 minutos si falta el aviso de hoy. Primero consulta solo la fecha y descarga la capa cuando ya es la de hoy. Con el aviso guardado, lo refresca cada 3 horas.
- SENAMHI descarta cerca de la mitad de las conexiones nuevas (medido el 28/12/2026). Se abandona cada intento a los 5 segundos y se reintenta.
- Una respuesta vacía, recortada o con error se descarta y se conserva la copia anterior.
- Pasadas 7 horas sin comprobar la copia, un aviso existente se muestra como `desactualizado`. Si la copia no tiene aviso para el lugar, se responde `no_disponible`, porque pudo salir uno nuevo.
- Entre la medianoche y la publicación del día se responde `no_disponible`, con el texto "Aún no tenemos el aviso de hoy".

`GET /fuentes/estado` y los resultados usan el mismo registro de estado, para que no se contradigan. Los errores siguen el formato Problem Details.

## Requisitos del cliente web

- Diseño primero para celular, con botón principal "Usar mi ubicación". Requiere HTTPS. Si se niega el permiso, se puede marcar el punto en el mapa.
- Lenguaje sencillo, sin siglas ni términos técnicos: "huaico", "derrumbe", "crecida del río". La web traduce los términos de INGEMMET; la API conserva los oficiales. Un término no reconocido se muestra tal cual.
- Carga ligera para conexiones lentas. Sin conexión no se muestra un aviso antiguo como vigente.
- Números de emergencia y canales oficiales siempre visibles, verificados antes de publicar.
- Mapa Leaflet georreferenciado con las capas y leyendas oficiales; cada tema se activa por separado.
- Consulta por punto, polígono, coordenadas y GPS, con deshacer vértice. La búsqueda por nombre de lugar es trabajo futuro; hasta entonces, el buscador no se muestra.
- Al cambiar la geometría, el reporte anterior se borra o se marca como pendiente.
- Advertencia y escala visibles junto al resultado, no solo en el reporte descargable.
- Avisos vigentes primero, con enlace a los canales oficiales de SENAMHI e INDECI.
- Uso completo con teclado y lector de pantalla; el nivel no se comunica solo con color.
- Coordenada inicial neutra, sin ubicaciones personales. La posición GPS no se guarda.
- Tailwind compilado en el proyecto, sin el CDN del prototipo B.

## Alternativas, consecuencias y riesgos

| Alternativa | Por qué se descarta |
| --- | --- |
| Angular consulta las fuentes directamente | Bloqueo CORS, sin caché ni historial, acoplado a cada formato |
| Microservicios desde el inicio | Más operación de la que justifica el tamaño inicial |
| Solo proxy, sin base de datos | Sin historial ni último dato cuando cae la fuente |
| Replicar INGEMMET por paginación | Miles de peticiones a un servicio público; se prefiere pedir el archivo |
| Evolucionar el código del prototipo B | Mapa y resultados simulados; se reutiliza su diseño, no su lógica |
| SQL Server espacial | Sin ventaja para este proyecto; se prefiere PostGIS por sus funciones espaciales y sin licencia |

**Consecuencias:** un solo contrato y resultados trazables. A cambio, hay que operar una base de datos y un worker, y mantener cada adaptador cuando su fuente cambie.

| Riesgo | Mitigación |
| --- | --- |
| La fuente cambia o deja de responder | Pruebas de contrato diarias y último dato en caché |
| No se autoriza la réplica o la caché | Modo `en_linea` sin copia; se acepta que la consulta falle si cae la fuente |
| No se autoriza el uso | Modo `excluida` |
| SENAMHI rechaza o demora la cuenta | Avisos de lluvia, quebradas e inundación por WFS. Estaciones, series y lista de avisos quedan pendientes |
| La API key es personal, ligada a quien la solicitó | Antes de producción, confirmar con SENAMHI que la cuenta puede alimentar una aplicación pública y el permiso para redistribuir |
| La aplicación parece un servicio oficial | Texto "Proyecto universitario, no oficial" y enlace a cada fuente |
| El proyecto se abandona tras el curso y muestra datos viejos | Regla de vigencia automática; si nadie lo mantiene, se cierra la aplicación |
| El costo de alojamiento supera el presupuesto | Un solo servidor, teselas en caché, tope de gasto y alerta de consumo |
| El certificado de INGEMMET vence el 5 feb 2027 | Vigilar la renovación y probar la cadena en el entorno de despliegue |
| Datos simulados tomados por oficiales | Rótulo permanente en demostraciones; ningún dato simulado en producción |
| El usuario lee el resultado como evaluación de su predio | Mostrar escala, fecha y advertencia en cada reporte |
| Uso abusivo de la API | Límite de peticiones, tamaño máximo de polígono y CDN |
| Pico de visitas durante lluvias intensas | Avisos desde la copia local, CDN y pruebas de carga antes de abrir al público |
| Cada consulta pública llega a INGEMMET y lo sobrecarga | Gestionar primero el permiso de caché o el archivo completo; sin él, limitar las consultas simultáneas |
| El poblador interpreta "sin aviso" como "estoy a salvo" | Texto fijo: la falta de aviso no significa que no haya peligro |

## Plan de desarrollo: 2 meses

**Del 28 dic 2026 al 28 feb 2027:** ocho semanas de trabajo y una de margen, con una persona. Supone unas 20 horas semanales, dato **por confirmar**. Reemplaza el plan anterior de 14 semanas.

| Etapa | Fechas | Entregables | Criterio de salida |
| --- | --- | --- | --- |
| 1. Base | 28 dic – 3 ene | Cartas enviadas, repositorio, API .NET, Angular, PostGIS en Docker, límite nacional cargado, contrato OpenAPI | La API responde en local y rechaza un punto fuera del Perú |
| 2. Peligro del terreno | 4 – 17 ene | Adaptador INGEMMET, consulta por punto y polígono, mapa básico | Resultados iguales a los del servicio oficial en 20 puntos de control |
| 3. Avisos para hoy | 18 – 31 ene | Ingesta de lluvia y quebradas, copia local, reglas de vigencia | Con SENAMHI apagado, la API responde y ningún aviso de otro día aparece como vigente |
| 4. Experiencia en celular | 1 – 7 feb | GPS, dibujo de polígono, textos sencillos, advertencias, accesibilidad | Una persona ajena al proyecto consulta su zona sin ayuda |
| 5. Despliegue y piloto | 8 – 14 feb | Servidor con HTTPS, límite de peticiones, revisión de seguridad, prueba de carga básica, piloto con 5 a 10 personas | Sin fallos críticos abiertos |
| 6. Cierre | 15 – 21 feb | Correcciones, informe, manual y presentación | Demostración completa ensayada |
| Margen | 22 – 28 feb | Imprevistos | Entrega |

**Si falta tiempo, se recorta en este orden:** capas de color sobre el mapa, consulta por polígono, prueba con lector de pantalla. No se recortan las reglas de vigencia, las advertencias ni la validación de territorio.

**Trabajo futuro, fuera de los 2 meses:** SONICS, sismos (IGP), API REST de SENAMHI y series de estaciones, búsqueda por nombre de lugar, ANA, CENEPRED, reportes PDF y Excel, historial, notificaciones y lenguas originarias.

**Apertura al público:** la entrega es un piloto con un grupo reducido. Abrirla a todo el país requiere el permiso de SENAMHI e INGEMMET. Si las respuestas no llegan antes del 8 feb, se presenta como demostración con acceso restringido.

**Por definir:**

- Horas semanales disponibles y fecha exacta de entrega.
- Si la universidad dará carta de respaldo, alojamiento o asesor.
- Presupuesto mensual de alojamiento y quién mantendrá la aplicación después del curso.
- Meta de tiempo de respuesta y frecuencia de actualización de los avisos.
