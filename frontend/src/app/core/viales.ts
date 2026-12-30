import { EmergenciaVial, Geometria, Paso, Vias } from './consulta.models';

/**
 * Lista del visor público de Provías Nacional, que permite leerla desde otras páginas.
 * La pide el navegador y no nuestro servidor, porque Provías rechaza las conexiones desde fuera del Perú.
 * Sin los tipos de administración, el visor responde con éxito y sin datos.
 */
const URL_LISTA =
  'https://wsgcv.proviasnac.gob.pe/emergenciavial/EmergenciaVial/PanelGetEmergenciaList' +
  '?fecha=&idDepartamento=&idZonal=&searchValue=&histo=false&idTipoAdministracion=1_2_3_4_5_6_7';

/** Las carreteras importan más lejos que otros peligros: por ellas se llega o se sale. */
const RADIO_KM = 20;
const VIGENCIA_MS = 15 * 60_000;
const ESPERA_MS = 15_000;
const METROS_POR_GRADO = 111_320;

/** Obras preventivas: figuran en la misma lista, pero no son un daño. */
const PREVENCION = /^\s*(otros trabajos de prev|protecci|encau[sz]amiento|correcci|acondicionamiento|reparaci)/i;
const PASOS: Record<string, Paso> = { '02': 'restringido', '03': 'interrumpido' };

export type ViaEnMapa = EmergenciaVial & { lat: number; lon: number };

interface Copia {
  lista: ViaEnMapa[];
  obtenidoEn: string;
  desactualizado: boolean;
}

interface Elemento {
  CodigoCondicionTransito: string;
  Latitud: number;
  Longitud: number;
  Ruta: string | null;
  Sector: string | null;
  TipoEmergencia: string | null;
  Fecha: string | null;
}

export class Viales {
  private copia?: Copia;
  private enCurso?: Promise<Copia>;

  /** Todas las del país: la ubicación de la persona no se envía. */
  pais(): Promise<Copia> {
    if (this.copia && Date.now() - Date.parse(this.copia.obtenidoEn) < VIGENCIA_MS) return Promise.resolve(this.copia);
    this.enCurso ??= this.descargar()
      .catch((e: unknown) => {
        if (this.copia) return { ...this.copia, desactualizado: true };
        throw e;
      })
      .finally(() => (this.enCurso = undefined));
    return this.enCurso;
  }

  async cercanas(g: Geometria): Promise<Vias> {
    const { lista, obtenidoEn, desactualizado } = await this.pais();
    const emergencias = lista
      .map((e) => ({ ...e, distanciaMetros: Math.round(metros(g, e.lon, e.lat)) }))
      .filter((e) => e.distanciaMetros <= RADIO_KM * 1000)
      // Primero las cerradas: no deben quedar ocultas entre las demás.
      .sort((a, b) => +(b.paso === 'interrumpido') - +(a.paso === 'interrumpido') || a.distanciaMetros - b.distanciaMetros);
    return { radioKm: RADIO_KM, obtenidoEn, desactualizado, emergencias };
  }

  private async descargar(): Promise<Copia> {
    const r = await fetch(URL_LISTA, { credentials: 'omit', referrerPolicy: 'no-referrer', signal: AbortSignal.timeout(ESPERA_MS) });
    if (!r.ok) throw new Error(String(r.status));
    const { success, data } = (await r.json()) as { success: boolean; data: Elemento[] | null };
    // En el país siempre hay emergencias activas: una lista vacía es una falla, no una buena noticia.
    if (!success || !data?.length) throw new Error('Lista vacía');
    const lista = data
      .filter((e) => e.Latitud && e.Longitud && e.CodigoCondicionTransito !== '01') // 01: paso normal.
      .filter((e) => e.CodigoCondicionTransito === '03' || !PREVENCION.test(e.TipoEmergencia ?? ''))
      .map((e) => ({
        lat: e.Latitud,
        lon: e.Longitud,
        paso: PASOS[e.CodigoCondicionTransito] ?? 'por_confirmar',
        tipo: e.TipoEmergencia?.trim() || 'Emergencia vial',
        ruta: e.Ruta?.trim() || 'sin código',
        sector: e.Sector?.trim() || null,
        fecha: /^\d\d\/\d\d\/\d{4}$/.test(e.Fecha ?? '') ? e.Fecha!.split('/').reverse().join('-') : null,
      }));
    this.copia = { lista, obtenidoEn: new Date().toISOString(), desactualizado: false };
    return this.copia;
  }
}

/** Una sola copia para la tarjeta y el mapa. */
export const viales = new Viales();

/** Distancia en línea recta; 0 si el punto está dentro de la zona. Válida para distancias cortas. */
export function metros(g: Geometria, lon: number, lat: number): number {
  const escala = Math.cos((lat * Math.PI) / 180);
  // Coordenadas en metros con el punto como origen.
  const plano = ([x, y]: [number, number]) => [(x - lon) * METROS_POR_GRADO * escala, (y - lat) * METROS_POR_GRADO];
  if (g.type === 'Point') return Math.hypot(...plano(g.coordinates));

  if (g.type === 'MultiPolygon') {
    return Math.min(...g.coordinates.map((coordinates) => metros({ type: 'Polygon', coordinates }, lon, lat)));
  }

  const anillo = g.coordinates[0].map(plano);
  let dentro = false;
  let menor = Infinity;
  for (let i = 1; i < anillo.length; i++) {
    const [ax, ay] = anillo[i - 1];
    const [bx, by] = anillo[i];
    const [dx, dy] = [bx - ax, by - ay];
    const t = Math.max(0, Math.min(1, -(ax * dx + ay * dy) / (dx * dx + dy * dy || 1)));
    menor = Math.min(menor, Math.hypot(ax + t * dx, ay + t * dy));
    if (ay > 0 !== by > 0 && ax - (ay * dx) / dy > 0) dentro = !dentro;
  }
  return dentro ? 0 : menor;
}
