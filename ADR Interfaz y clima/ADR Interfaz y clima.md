# ADR: Interfaz y clima

28 dic 2026 · @Oscar Javier Pazos Mogollon

## Estado y contexto

**Estado: aceptado** en su línea visual y en el uso de Open-Meteo, el 28 dic 2026. Los puntos marcados **por confirmar** siguen abiertos.

La aplicación ya responde con datos reales, pero la interfaz es fría y no transmite la gravedad: un aviso rojo ocupa lo mismo que "No se pudo consultar". Este ADR define la nueva interfaz, agrega el clima del día y ordena el trabajo por fases. Amplía la etapa 4 del [ADR de la API](../ADR%20API%20de%20peligros%20e%20informaci%C3%B3n%20hidrometeorol%C3%B3gica/ADR%20API%20de%20peligros%20e%20informaci%C3%B3n%20hidrometeorol%C3%B3gica.md), cuyas reglas de vigencia, estados y privacidad siguen vigentes.

**Condición:** no se despliega hasta terminar las fases marcadas como necesarias.

Propuesta visual: [lienzo interactivo](https://claude.ai/artifact/RZubsxcUg9UTDJ3yoBXtqE) (privado del titular).

![Pantallas de celular: inicio, aviso rojo, aviso amarillo y sin aviso](images/celular.png)
![Versión de computadora](images/computadora.png)
![Colores e iconos](images/colores-e-iconos.png)

## Decisiones

1. **El peligro manda.** El aviso más grave ocupa la parte superior con su color oficial, un título grande y una ilustración. Lo demás baja de jerarquía.
2. **"Sin aviso" nunca va en verde.** El verde promete una seguridad que los datos no respaldan. Se usa un celeste neutro y el texto "Igual mantente atento".
3. **El color nunca va solo.** Cada nivel se distingue también por palabra, escala y cantidad de lluvia en el dibujo.
4. **Un botón principal:** "Ver mi zona ahora". Tocar el mapa, dibujar una zona y escribir coordenadas quedan como segunda opción.
5. **Todo resultado con aviso dice qué hacer,** solo con recomendaciones contrastadas con INDECI.
6. **Iconos e ilustraciones propios, en SVG dentro del código.** Sin librerías ni imágenes externas. Las escenas usan un solo componente que recibe el nivel.
7. **Tipografía Atkinson Hyperlegible Next,** diseñada para lectura con baja visión y servida desde nuestro servidor. Así no se avisa a terceros de cada visita ni se relaja la política de seguridad de la web.
8. **Clima de Open-Meteo, consultado por nuestra API** y en una petición aparte, para que nunca retrase ni bloquee un aviso.
9. **El clima va debajo de los avisos** y se rotula como pronóstico. Si ambos difieren, prevalece el aviso de SENAMHI.
10. **Avisos y terreno, en dos consultas a la vez** (`tipo`: `aviso` o `terreno`). Los avisos salen de nuestra base de datos y no esperan a INGEMMET. Medido el 28/12/2026 con INGEMMET sin responder: el aviso aparece en 1 segundo y el terreno se da por caído a los 18.
11. **Nombre del lugar desde los límites distritales de SENAMHI,** guardados en PostGIS. No se usa un buscador externo de direcciones.
12. **Nombre visible: "Alerta Climática"**, como el subdominio `alerta-climatica.oscar-pazos.com`. El proyecto conserva su nombre interno, Alerta FEN.
13. **Las imágenes de satélite van solo como enlace** a SENAMHI. Muestran nubes, no peligro. Si en la prueba con personas las piden, se usaría GOES-East de la NASA, que informa la hora de cada foto, tras confirmar cómo citarla.
14. **Capas sobre el mapa, como en el prototipo:** aviso de lluvia, aviso de huaicos, lugares críticos, inundación y derrumbes, con su leyenda. Empiezan apagadas.
    - Los avisos se pintan desde nuestra base de datos. Las imágenes de INGEMMET pasan por la API, que guarda copia (decisión 16), y aparecen desde el nivel de acercamiento 10: más lejos tardaban hasta 20 segundos.
    - Si una capa falla, se dice. Un mapa sin color nunca se presenta como falta de peligro.
    - Fondos: calles (OpenStreetMap), relieve (OpenTopoMap) y satélite (Sentinel-2 de EOX, CC BY-NC-SA, uso no comercial). No se usan los de Esri del prototipo porque sus condiciones para esta aplicación no están claras.
15. **Si falta un aviso de SENAMHI, el pronóstico de lluvia sube debajo de la cabecera.** Dice "Es un pronóstico, no un aviso oficial", no usa los colores de aviso y enlaza a SENAMHI.
    - **Si SENAMHI aún no publica el siguiente, se sigue usando el último** (lluvia y huaicos): mientras no haya otro, es el válido. La pantalla solo muestra su fecha, sin decir que venció. Se deja de usar 24 horas después de vencer.
    - **Los avisos rigen 24 horas, no el día calendario** (cambio del 29/12/2026). [SENAMHI](https://observatorio.senamhi.gob.pe/avisos/aviso-lluvias-intensas-24h) emite el de lluvia a las 11:00 e indica "24 horas desde la emisión": vence a las 11:00 del día siguiente. El de huaicos vence a las 12:00, según [un aviso de diciembre de 2024](https://andina.pe/agencia/noticia-urgente-alerta-lluvias-precipitaciones-sierra-lima-podrian-activar-quebradas-1011695.aspx); falta confirmarlo con SENAMHI. La capa solo trae la fecha: si SENAMHI cambia la hora, se ajusta en `Vigencia.cs`.
    - **Se suman los avisos meteorológicos de lluvia** (capa `g_aviso:view_aviso`), que traen un mapa por día y salen con anticipación. Para hoy rige el nivel más alto entre ambos; los días siguientes van en la tarjeta "Próximos días".
    - Esa capa no ofrece la lista: cada 15 minutos se prueban los números siguientes al último conocido. Son de lluvia los códigos de fenómeno 1 y 2. Los días con `pub = 5` fueron reemplazados por otro aviso y no se usan (visto en el 540, reemplazado por el 541; SENAMHI no lo documenta).
    - Quedan fuera por ahora viento y temperatura.
16. **Copia del terreno de INGEMMET, para cuando no responda** (el 29/12/2026 pidió autorización durante unos minutos).
    - Se guardan cuadros fijos del mapa de unos 5 km, con el día y sin la hora. No se guardan puntos ni zonas de las personas.
    - Se guardan solo los cuadros consultados o vistos; no se descarga el mapa completo, que tiene casi 7 millones de polígonos. Donde nadie consultó antes, sigue apareciendo "No se pudo consultar".
    - El nivel se lee del color del cuadro. Coincidió con la consulta oficial en 80 puntos, y en 9 consultas (5 puntos, 1 GPS con margen y 3 zonas) repetidas con INGEMMET desconectado.
    - Con copia se espera a INGEMMET 6 segundos como máximo. La copia se renueva a los 30 días y se muestra con su fecha.
    - Es una copia parcial de respaldo. Confirmar con INGEMMET que la autoriza; si pide retirarla, basta con vaciar la tabla `cuadro_terreno` y quitar `FuenteConCopia`.
17. **Carreteras afectadas, de Provías Nacional:** tarjeta con lo reportado a menos de 20 km y capa en el mapa.
    - Se usa la lista del visor público `wsgcv.proviasnac.gob.pe/emergenciavial`. Su servicio de mapas ArcGIS se descartó: el 29/12/2026 su dato más reciente era de septiembre.
    - **La pide el navegador del visitante, no nuestro servidor.** Provías rechaza las conexiones desde fuera del Perú y el VPS está en Canadá (comprobado el 29/12/2026: ninguno de 12 puntos en otros países pudo entrar). El visor permite leerla desde otras páginas (`Access-Control-Allow-Origin: *`).
    - Se descarga la lista completa del país y la distancia se calcula en el celular: Provías recibe la visita, como los mapas de fondo, pero no el lugar consultado. Quien use la página desde otro país verá "No pudimos consultar las carreteras".
    - Se omiten las obras de prevención y los puntos con paso normal. Las vías cerradas van primero.
    - Una lista vacía se trata como falla: así responde el visor cuando le falta un parámetro. Si no responde, se usa la copia de esa visita, con su hora.
    - No es una API documentada y puede cambiar sin aviso. Pendiente: pedir a Provías Nacional la confirmación de uso.
    - Solo cubre la red vial nacional; se dice en la tarjeta.
18. **Avisos de crecida de ríos, de la API con clave de SENAMHI:** tarjeta debajo de la cabecera, con los vigentes a menos de 20 km de la estación o de un poblado que podría afectarse.
    - **No cambian el título de la pantalla.** SENAMHI los emite por estación y no dibuja la zona inundable: solo se sabe que el río está cerca, y así se dice.
    - De cada río se muestra el aviso más grave y, si empatan, el más cercano. Siempre va la hora de la medición, que puede ser de varios días antes: el detalle no cambia después de emitido.
    - Los avisos por río muy bajo (`trend: descending`) no se muestran.
    - La lista se pide cada 15 minutos y el detalle de cada aviso, una sola vez: cerca de 100 a 150 consultas al día, de las 1000 permitidas. La copia va en memoria. Con más de 2 horas sin respuesta se dice "no pudimos comprobar".
    - La distancia se calcula en nuestro servidor: el lugar no se envía a SENAMHI. La clave no llega al navegador ni al repositorio.
    - La especificación OpenAPI de SENAMHI no se versiona. No declara la clave ni los errores 401, 403, 422, 429 y 500, que sí figuran en su guía.
    - Se descartó el aviso de lluvia a corto plazo de la misma API: el más reciente era de agosto y varios se publicaron horas o semanas después.
19. **Búsqueda por región, provincia y distrito,** con tres listas que dependen una de otra.
    - Se envía solo el ubigeo, en el cuerpo de la petición y no en la dirección, para que el lugar elegido no quede en los registros. El servidor usa el límite guardado, sin los topes de las zonas dibujadas: 463 de los 1850 distritos superan los 500 km².
    - Se muestra el nivel más alto dentro del distrito, y así se dice. El clima se calcula para un punto interior.
    - El límite se simplifica a unos 100 m, tanto para consultar como para dibujar.
    - La lista es la del archivo de SENAMHI: puede faltar algún distrito de creación reciente, y algunos nombres no llevan tilde.
20. **Casos de dengue y leptospirosis,** de la [sala situacional diaria del CDC-MINSA](https://app7.dge.gob.pe/maps2/shiny_sala_diaria_web/).
    - Son casos reportados, no un aviso: la tarjeta va después de los avisos y no usa colores de peligro. Muestra el total del año en el distrito y las últimas 4 semanas en la región, porque la página no da las semanas por distrito.
    - **No tiene API.** Es una página Shiny: el servidor abre una conexión al día y pide las mismas tablas que un visitante. Solo se guardan totales por distrito, sin datos de personas. Pendiente: pedir la confirmación de uso al Ministerio.
    - Antes de guardar se comprueban el título, el año y la fecha de corte. Si la página cambia, se conserva el último reporte, con su fecha, hasta 30 días.
    - La página no trae ubigeo: los distritos se reconocen por nombre. El 30/12/2026 coincidieron todos salvo 22 de los 659 de dengue y 25 de los 676 de leptospirosis, de creación reciente o ausentes de nuestro mapa. Si un distrito no figura, se dice "sin casos en el reporte", no "cero casos".
    - El conteo empieza de nuevo cada enero; por eso siempre se indica el año.
    - El mapa de calor de dengue se descartó: es semanal, más antiguo y no incluye leptospirosis.

### Qué aparece arriba

| Situación de lluvia y huaicos | Título | Color |
| --- | --- | --- |
| Uno o ambos con nivel | El de mayor nivel. El otro va en la tarjeta siguiente | El del nivel |
| Ambos con el mismo nivel | "Lluvia y huaicos: fuerte" | El del nivel |
| Ambos consultados, sin aviso | "Sin aviso de lluvia ni huaicos" | Celeste |
| Sin nivel, y al menos uno no disponible o sin clasificar | "No pudimos comprobar todos los avisos" | Gris, con "Volver a intentar" |
| Con nivel, pero la copia está desactualizada | El del nivel, con "La fuente no respondió; dato de las HH:MM" | El del nivel |

La cuarta fila evita el peor error posible: decir "no hay aviso" cuando en realidad no se pudo consultar.

## Clima: Open-Meteo

Probado el 28/12/2026 en Contumazá, Chosica y Lima: tres lugares en una petición, 0,8 segundos y sin clave.

| Tema | Definición |
| --- | --- |
| Datos | Máxima, mínima, lluvia total y horas siguientes con temperatura, lluvia e icono |
| Contrato | `POST /api/v1/clima` con la misma geometría que `/consultas`. Las coordenadas no viajan en la URL |
| Punto usado | El marcado. En una zona, un punto interior; se informa que es aproximado |
| Privacidad | Coordenadas redondeadas a 0,01° (cerca de 1 km). Open-Meteo guarda registros hasta 90 días |
| Copia temporal | En memoria, una hora por celda de 0,01° |
| Si falla | La tarjeta dice "No pudimos traer el clima". Los avisos no se afectan |
| Condiciones | Gratis para uso no comercial, sin publicidad ni suscripciones: menos de 10 000 consultas al día, 5 000 por hora y 600 por minuto |
| Atribución | Enlace visible a Open-Meteo.com junto al dato. Licencia CC BY 4.0 |

**Límite conocido:** es un modelo automático. En la sierra, la temperatura cambia mucho en pocos kilómetros, y el servicio no garantiza disponibilidad ni exactitud.

## Fases

Las fases 1, 2 y 0 son el mínimo para desplegar; la 4 también, porque fue pedida para esta versión. El orden permite detenerse al final de cualquiera con la aplicación funcionando.

| Fase | Depende de | Necesaria para desplegar |
| --- | --- | --- |
| 0. Contenido verificado | Nada; avanza en paralelo | Sí |
| 1. Resultado con impacto | Nada | Sí |
| 2. Inicio y mapa | 1 | Sí |
| 3. Nombre del lugar | Nada | No |
| 4. Clima del día | 1 | Sí |
| 5. Escuchar y compartir | 1 y 3 | No |
| 6. Prueba con personas | 0, 1, 2 y 4 | Sí |

### Fase 0. Contenido verificado (titular)

**Consejos contrastados el 28/12/2026** con la guía "¿Qué hacer ante inundaciones y huaicos?" de gob.pe, que entregó el titular. La mochila de emergencia no figura en ella: se cambió por seguir las rutas de evacuación y no regresar por las cosas. El resto de la guía va resumido en "Aprende a cuidarte". Queda **por confirmar** la cobertura del SAMU.

- Contrastar las recomendaciones con las guías de INDECI y anotar enlace y fecha de cada una.
- **Teléfonos, confirmados por el titular el 28/12/2026** con la lista nacional de emergencias: Bomberos 116, Defensa Civil 115, Policía 105 y SAMU 106. El 119, mensajería de voz en desastres, no se muestra todavía.
- **El SAMU no figura en todas las regiones.** La lista incluye Amazonas, Áncash, Ayacucho, Huancavelica, Huánuco, Junín, La Libertad, Lambayeque, Lima Región, Loreto, Madre de Dios, Pasco, Piura, Tacna, Tumbes y Ucayali. Como menciona COVID-19, puede ser antigua: **por confirmar** la cobertura actual, sobre todo en Lima Metropolitana, Arequipa, Cajamarca, Cusco y Puno. Mientras tanto, la pantalla lo advierte.

**Criterio de salida:** cada consejo y cada teléfono tienen una fuente oficial. Lo que no la tenga no se publica.

### Fase 1. Resultado con impacto

**Terminada el 28/12/2026.** Agrega unos 35 KB a la primera carga, casi todo por la tipografía.

- Colores, tipografía, iconos y componente de escena por nivel.
- Cabecera según la tabla "Qué aparece arriba", escala de niveles y tarjeta del segundo aviso.
- "Qué hacer ahora", teléfonos y lugares peligrosos con icono y distancia.
- Fallas agrupadas en una sola tarjeta con "Volver a intentar".

**Criterio de salida:** pruebas automáticas de las cinco filas de la tabla; contraste mínimo de 4,5:1; la lluvia no se anima si el celular pide menos movimiento.

### Fase 2. Inicio y mapa

**Terminada el 28/12/2026.** Decisiones tomadas al construirla:

- Un toque con el mapa muy alejado no marca: lo acerca. Con el país entero a la vista, unos milímetros son muchos kilómetros.
- El botón "atrás" del celular vuelve al inicio, no sale de la página.
- En celular, el mapa del resultado solo muestra el lugar; para elegir otro se usa "Cambiar".

- Pantalla de inicio, resultado con su mapa y botón "Cambiar".
- Punto, zona y coordenadas con los nuevos controles, sin perder el uso por teclado.
- Estados de espera, GPS negado y lugar fuera del Perú.
- Versión de computadora con mapa grande.

**Criterio de salida:** funciona a 360 px de ancho y en computadora; siguen pasando las pruebas actuales de punto, zona, coordenadas y teclado.

### Fase 3. Nombre del lugar

**Terminada el 28/12/2026.** Acierta en 22 de 22 lugares de control. Decisiones tomadas al construirla:

- El 106 se muestra siempre. Donde la lista no confirma el SAMU, lleva la advertencia y el 116 como alternativa: ocultar un número de emergencia por una lista quizá antigua es más riesgoso.
- Se restituyen las tildes de los departamentos y de palabras sin duda, como "Martín" o "Río". Otros nombres pueden salir sin tilde.
- Si no se puede saber el nombre, los avisos se muestran igual.

- Cargar los distritos de SENAMHI (`g_00_02:00_02_004_03_000_000_0000_00_00`) al preparar la base de datos.
- Agregar `lugar` a la respuesta de `/consultas`: distrito, provincia y departamento, o nulo.
- Con el departamento conocido, quitar la advertencia del SAMU donde la lista lo confirma.
- En una zona que toca varios distritos, mostrar el de mayor superficie y "y otros".

Probado el 28/12/2026: 1850 distritos, 12,8 MB comprimidos. Los nombres vienen en mayúsculas y sin tildes. **Por confirmar** si faltan distritos de creación reciente.

**Criterio de salida:** acierta en 20 lugares de control; sin nombre, la pantalla muestra "Lugar marcado".

### Fase 4. Clima del día

**Terminada el 28/12/2026.** Las próximas horas se muestran en tres tramos de tres horas, con la lluvia sumada de cada uno. La API se detiene antes de llegar al límite gratuito: 9 000 consultas al día y 500 por minuto.

- Interfaz `IFuenteClima` en Application, adaptador en Infrastructure y el nuevo punto de acceso.
- Copia temporal, tiempo máximo de espera y límite de consultas por visitante.
- Tarjeta de clima, con los códigos del servicio traducidos a palabras e iconos.

**Criterio de salida:** con Open-Meteo apagado, los avisos aparecen igual y en el mismo tiempo; una prueba comprueba que salen coordenadas redondeadas.

### Fase 5. Escuchar y compartir

- **Escuchar:** lectura con la voz en español del propio dispositivo. Si no hay una voz local, el botón no aparece.
- **Compartir:** menú del celular; en computadora, copiar el texto. El mensaje lleva el nombre del lugar, el nivel, la fuente y "Válido solo para hoy" con la fecha. No incluye coordenadas.

**Criterio de salida:** probado en un Android y un iPhone reales. Requiere HTTPS, así que esta prueba se hace tras desplegar.

### Fase 6. Prueba con personas

De 5 a 8 personas ajenas al proyecto, al menos dos mayores de 60 años, cada una con su celular. Tres tareas: ver el nivel de su zona, decir qué harían y consultar la casa de un familiar.

**Criterio de salida:** al menos 4 de cada 5 personas dicen bien el nivel en 10 segundos, y ninguna interpreta "sin aviso" como "no hay peligro". Si no se cumple, se corrige antes de abrir el piloto.

## Alternativas descartadas

| Alternativa | Motivo |
| --- | --- |
| Librería de iconos | No trae "huaico" ni "quebrada" y sumaría peso |
| Emojis | Cambian según el celular y restan seriedad a una alerta |
| Consultar Open-Meteo desde el navegador | Entregaría la IP y la ubicación exacta de cada persona a un tercero |
| Clima dentro de `/consultas` | Una demora del clima retrasaría el aviso |
| Pronóstico por ciudad de SENAMHI | Cubre ciudades, no cualquier punto. Se reevalúa cuando aprueben la cuenta |
| Modo oscuro | Duplica la revisión de contraste. Queda para después |

## Riesgos

| Riesgo | Respuesta |
| --- | --- |
| El rojo alarma más de lo debido | El nivel es siempre el oficial; se acompaña de acciones concretas |
| Pronóstico y aviso se contradicen | El aviso va primero y la tarjeta se rotula "Pronóstico" |
| Un mensaje compartido circula días después | Lleva fecha y "Válido solo para hoy" |
| Open-Meteo cambia sus condiciones | Está detrás de `IFuenteClima`; se puede sustituir o apagar |
| La nueva interfaz pesa más en redes lentas | Medir antes y después; máximo propuesto: 80 KB comprimidos adicionales |

## Fechas

Las fases caben en el plan de dos meses: deben cerrar antes del 8 feb 2027, inicio de la etapa de despliegue y piloto. **Si falta tiempo, se recorta en este orden:** fase 5, fase 3 y versión de computadora. No se recortan la fase 0, la tabla "Qué aparece arriba" ni la prueba con personas.
