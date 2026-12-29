import * as L from 'leaflet';
import { EmergenciaVial } from '../core/consulta.models';
import { emergenciaSencilla, nombrePropio, peligroSencillo } from './lenguaje';
import { COLORES } from './resumen';
import { PASO } from './vias';

export type IdFondo = 'calles' | 'satelite' | 'relieve';

export interface CapaMapa {
  id: string;
  grupo: 'Hoy' | 'Cómo es el terreno';
  nombre: string;
  leyenda: readonly { color: string; texto: string }[];
  /** Más lejos que esto no se pinta: la fuente tarda demasiado o no se distingue nada. */
  zoomMinimo: number;
  crear: (alFallar: () => void) => L.Layer;
}

const OSM = '© <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>';

/** Con zIndex 0 el fondo queda debajo de las capas aunque se cambie después. */
export const FONDOS: readonly { id: IdFondo; nombre: string; crear: () => L.Layer }[] = [
  {
    id: 'calles',
    nombre: 'Calles',
    crear: () => L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', { zIndex: 0, maxZoom: 19, attribution: OSM }),
  },
  {
    id: 'satelite',
    nombre: 'Satélite',
    crear: () => {
      const eox = (capa: string, tipo: string, extra: L.TileLayerOptions) =>
        L.tileLayer(`https://tiles.maps.eox.at/wmts/1.0.0/${capa}_3857/default/g/{z}/{y}/{x}.${tipo}`, { zIndex: 0, maxZoom: 19, ...extra });
      return L.layerGroup([
        eox('s2cloudless-2024', 'jpg', {
          maxNativeZoom: 15,
          attribution:
            '<a href="https://cloudless.eox.at">EOxCloudless</a> por EOX (contiene datos Copernicus Sentinel 2024 modificados), <a href="https://creativecommons.org/licenses/by-nc-sa/4.0/">CC BY-NC-SA</a>',
        }),
        eox('overlay_bright', 'png', { maxNativeZoom: 16, attribution: `Nombres: ${OSM}, EOX` }),
      ]);
    },
  },
  {
    id: 'relieve',
    nombre: 'Relieve',
    crear: () =>
      L.tileLayer('https://tile.opentopomap.org/{z}/{x}/{y}.png', {
        zIndex: 0,
        maxZoom: 19,
        maxNativeZoom: 17,
        attribution: `${OSM}, SRTM, estilo © <a href="https://opentopomap.org">OpenTopoMap</a> (CC BY-SA)`,
      }),
  },
];

const TRANSPARENCIA = 0.6;
const PERU = L.latLngBounds([-18.5, -81.5], [0.1, -68.5]);
const COLOR_CRITICO = '#7a1fa2';
const COLOR_VIA = { cerrada: '#1b1f23', abierta: '#1479c9' };

const AVISO = [
  { color: COLORES[2].fondo, texto: 'Moderado' },
  { color: COLORES[3].fondo, texto: 'Fuerte' },
  { color: COLORES[4].fondo, texto: 'Extremo' },
];

/** Pinta los avisos guardados en nuestra base de datos. Cada cuadro llega como contornos SVG de 1024 × 1024. */
class CapaAviso extends L.GridLayer {
  constructor(
    private readonly capaId: string,
    minZoom: number,
  ) {
    super({ minZoom, maxZoom: 19, maxNativeZoom: 12, opacity: TRANSPARENCIA, bounds: PERU, attribution: 'Avisos: SENAMHI' });
  }

  protected override createTile({ x, y, z }: L.Coords, listo: L.DoneCallback): HTMLElement {
    const cuadro = document.createElement('canvas');
    cuadro.width = cuadro.height = 512;
    // El día en la dirección evita que el navegador muestre el aviso de ayer.
    const dia = new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Lima' }).format(new Date());
    fetch(`/api/v1/mapa/avisos/${this.capaId}/${z}/${x}/${y}?dia=${dia}`)
      .then((r) => (r.ok ? r.json() : Promise.reject(new Error(String(r.status)))))
      .then((formas: { nivel: 2 | 3 | 4; trazo: string }[]) => {
        const lapiz = cuadro.getContext('2d')!;
        lapiz.scale(0.5, 0.5);
        for (const f of formas) {
          const trazo = new Path2D(f.trazo);
          // El borde hace visibles las quebradas más angostas.
          lapiz.fillStyle = lapiz.strokeStyle = COLORES[f.nivel].fondo;
          lapiz.lineWidth = 2;
          lapiz.fill(trazo);
          lapiz.stroke(trazo);
        }
        listo(undefined, cuadro);
      })
      .catch((e: Error) => listo(e, cuadro));
    return cuadro;
  }
}

function aviso(capaId: string, zoomMinimo: number): CapaMapa['crear'] {
  return (alFallar) => new CapaAviso(capaId, zoomMinimo).on('tileerror', alFallar);
}

function ingemmet(capaId: string): CapaMapa['crear'] {
  return (alFallar) =>
    L.tileLayer(`/api/v1/mapa/terreno/${capaId}/{z}/{x}/{y}.png`, {
      minZoom: 10,
      maxZoom: 19,
      maxNativeZoom: 13,
      opacity: TRANSPARENCIA,
      bounds: PERU,
      attribution: 'Terreno: INGEMMET',
    }).on('tileerror', alFallar);
}

interface LugarCritico {
  lat: number;
  lon: number;
  nombre: string;
  peligro: string;
  distrito: string | null;
}

function lugaresCriticos(alFallar: () => void): L.Layer {
  const capa = L.layerGroup([], { attribution: 'Lugares críticos: INGEMMET' });
  // La tolerancia facilita acertar con el dedo.
  const renderer = L.canvas({ tolerance: 8 });
  fetch('/api/v1/mapa/lugares-criticos')
    .then((r) => (r.ok ? r.json() : Promise.reject(new Error(String(r.status)))))
    .then((lugares: LugarCritico[]) => {
      for (const l of lugares) {
        L.circleMarker([l.lat, l.lon], { renderer, radius: 7, color: '#fff', weight: 2, fillColor: COLOR_CRITICO, fillOpacity: 1 })
          .bindPopup(() => ficha(peligroSencillo(l.peligro), l.distrito ? `${l.nombre}, ${l.distrito}` : l.nombre))
          .addTo(capa);
      }
    })
    .catch(alFallar);
  return capa;
}

/** Con nodos y textContent: los nombres vienen de una fuente externa. */
function ficha(titulo: string, ...lineas: string[]): HTMLElement {
  const caja = document.createElement('div');
  const fuerte = document.createElement('strong');
  fuerte.textContent = titulo;
  caja.append(fuerte);
  for (const texto of lineas) {
    const linea = document.createElement('div');
    linea.textContent = texto;
    caja.append(linea);
  }
  return caja;
}

function carreteras(alFallar: () => void): L.Layer {
  const capa = L.layerGroup([], { attribution: 'Carreteras: Provías Nacional' });
  const renderer = L.canvas({ tolerance: 8 });
  fetch('/api/v1/vias')
    .then((r) => (r.ok ? r.json() : Promise.reject(new Error(String(r.status)))))
    .then(({ lista }: { lista: (EmergenciaVial & { lat: number; lon: number })[] }) => {
      // Las cerradas se pintan al final para que queden encima.
      for (const e of [...lista].sort((a, b) => +(a.paso === 'interrumpido') - +(b.paso === 'interrumpido'))) {
        const color = e.paso === 'interrumpido' ? COLOR_VIA.cerrada : COLOR_VIA.abierta;
        const lugar = e.sector ? `${nombrePropio(e.sector)}, carretera ${e.ruta}` : `Carretera ${e.ruta}`;
        const desde = e.fecha ? ` desde el ${e.fecha.split('-').reverse().join('/')}` : '';
        L.circleMarker([e.lat, e.lon], { renderer, radius: 8, color: '#fff', weight: 2, fillColor: color, fillOpacity: 1 })
          .bindPopup(() => ficha(emergenciaSencilla(e.tipo), lugar, PASO[e.paso] + desde))
          .addTo(capa);
      }
    })
    .catch(alFallar);
  return capa;
}

/** Los colores del terreno son los de la leyenda oficial de INGEMMET. */
export const CAPAS: readonly CapaMapa[] = [
  { id: 'lluvia', grupo: 'Hoy', nombre: 'Aviso de lluvia', leyenda: AVISO, zoomMinimo: 4, crear: aviso('lluvia_24h', 4) },
  { id: 'huaicos', grupo: 'Hoy', nombre: 'Aviso de huaicos', leyenda: AVISO, zoomMinimo: 7, crear: aviso('activacion_quebradas', 7) },
  {
    id: 'carreteras',
    grupo: 'Hoy',
    nombre: 'Carreteras afectadas',
    leyenda: [
      { color: COLOR_VIA.cerrada, texto: 'No hay paso' },
      { color: COLOR_VIA.abierta, texto: 'Paso restringido o por confirmar' },
    ],
    zoomMinimo: 0,
    crear: carreteras,
  },
  {
    id: 'criticos',
    grupo: 'Cómo es el terreno',
    nombre: 'Lugares peligrosos, ante El Niño',
    leyenda: [{ color: COLOR_CRITICO, texto: 'Toca un punto para ver qué peligro tiene' }],
    zoomMinimo: 0,
    crear: lugaresCriticos,
  },
  {
    id: 'inundacion',
    grupo: 'Cómo es el terreno',
    nombre: 'Inundación por crecida de ríos',
    leyenda: [
      { color: '#c6e2b2', texto: 'Bajo' },
      { color: '#feffdc', texto: 'Medio' },
      { color: '#ff7f7f', texto: 'Alto' },
    ],
    zoomMinimo: 10,
    crear: ingemmet('inundacion_fluvial'),
  },
  {
    id: 'derrumbes',
    grupo: 'Cómo es el terreno',
    nombre: 'Derrumbes y huaicos',
    leyenda: [
      { color: '#006000', texto: 'Muy baja' },
      { color: '#7baa00', texto: 'Baja' },
      { color: '#ffff00', texto: 'Media' },
      { color: '#ff9a00', texto: 'Alta' },
      { color: '#ff2400', texto: 'Muy alta' },
    ],
    zoomMinimo: 10,
    crear: ingemmet('movimientos_masa'),
  },
];
