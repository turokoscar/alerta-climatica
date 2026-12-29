import { ResultadoCapa } from '../core/consulta.models';
import { TipoPeligro } from './iconos';

export type Nivel = 2 | 3 | 4;
export type Tono = Nivel | 'sin_aviso' | 'sin_comprobar';

/** Fondo y texto de cada tono. Contraste mínimo de 4,5:1, comprobado en las pruebas. */
export const COLORES: Record<Tono, { fondo: string; texto: string }> = {
  4: { fondo: '#b3121d', texto: '#ffffff' },
  3: { fondo: '#ff8a1f', texto: '#241200' },
  2: { fondo: '#ffd21f', texto: '#241c00' },
  // Nunca verde: no haber aviso no garantiza seguridad.
  sin_aviso: { fondo: '#d3e4ea', texto: '#10262b' },
  sin_comprobar: { fondo: '#e3e6e7', texto: '#10262b' },
};

export const COLOR_NIVEL: Record<Nivel, string> = { 2: 'amarillo', 3: 'naranja', 4: 'rojo' };
const FEMENINO: Record<Nivel, string> = { 2: 'moderada', 3: 'fuerte', 4: 'extrema' };
const MASCULINO: Record<Nivel, string> = { 2: 'moderado', 3: 'fuerte', 4: 'extremo' };

export interface Aviso {
  capa: ResultadoCapa;
  icono: TipoPeligro;
  nombre: string;
  /** Nivel más grave dentro del lugar; null si no tiene. */
  nivel: Nivel | null;
  palabra: string;
  /** Falso si no se pudo saber si hay aviso. */
  comprobado: boolean;
}

export interface Resumen {
  tono: Tono;
  titulo: string;
  /** Aviso que encabeza la pantalla. */
  principal: Aviso | null;
  /** Lo que se muestra debajo de la cabecera. */
  otros: Aviso[];
}

function leer(capa: ResultadoCapa): Aviso {
  const lluvia = capa.tema === 'lluvia_24h';
  const codigo = Math.max(0, ...capa.niveles.map((n) => n.codigo));
  const nivel = codigo === 2 || codigo === 3 || codigo === 4 ? codigo : null;
  return {
    capa,
    icono: lluvia ? 'lluvia' : 'huaico',
    nombre: lluvia ? 'Lluvia' : 'Huaicos',
    nivel,
    palabra: nivel ? (lluvia ? FEMENINO : MASCULINO)[nivel] : '',
    comprobado: nivel !== null || (capa.estado === 'sin_dato' && capa.motivo === 'sin_cruce'),
  };
}

/** Decide qué encabeza la pantalla. Reglas en "Qué aparece arriba" del ADR de interfaz y clima. */
export function resumir(resultados: readonly ResultadoCapa[]): Resumen {
  const avisos = resultados
    .filter((r) => r.tipo === 'aviso')
    .map(leer)
    .sort((a, b) => (b.nivel ?? 0) - (a.nivel ?? 0) || +a.capa.vencido - +b.capa.vencido);
  const [primero, segundo] = avisos;

  if (primero?.nivel) {
    if (segundo?.nivel === primero.nivel && segundo.capa.vencido === primero.capa.vencido) {
      const titulo = `Lluvia y huaicos: nivel ${MASCULINO[primero.nivel]}`;
      return { tono: primero.nivel, titulo, principal: primero, otros: [] };
    }
    const titulo = primero.icono === 'lluvia' ? `Lluvia ${primero.palabra}` : `Peligro ${primero.palabra} de huaicos`;
    return { tono: primero.nivel, titulo, principal: primero, otros: avisos.slice(1) };
  }
  if (avisos.length && avisos.every((a) => a.comprobado)) {
    const titulo = avisos.some((a) => a.capa.vencido) ? 'Sin aviso en el último reporte' : 'Por ahora no hay aviso';
    return { tono: 'sin_aviso', titulo, principal: null, otros: [] };
  }
  return { tono: 'sin_comprobar', titulo: 'No pudimos comprobar todos los avisos', principal: null, otros: avisos };
}
