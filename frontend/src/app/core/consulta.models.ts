export type EstadoDato = 'ok' | 'desactualizado' | 'sin_dato' | 'no_disponible';

export interface Coordenada {
  lat: number;
  lon: number;
}

export interface Punto extends Coordenada {
  /** Radio de error del GPS; ausente si el punto se marcó en el mapa. */
  precisionMetros?: number;
  /** El lugar no se eligió tocando el mapa: hay que acercar la vista. */
  acercar?: boolean;
}

/** GeoJSON, en longitud y latitud. */
export type Geometria =
  | { type: 'Point'; coordinates: [number, number] }
  | { type: 'Polygon'; coordinates: [number, number][][] }
  | LimiteDistrito;

/** Distrito completo. A la API se envía solo su código; el límite sirve para el mapa y las carreteras. */
export interface LimiteDistrito {
  type: 'MultiPolygon';
  coordinates: [number, number][][][];
  ubigeo: string;
}

export interface DistritoEnLista {
  ubigeo: string;
  nombre: string;
  provincia: string;
  departamento: string;
}

export type Cielo = 'despejado' | 'parcial' | 'nublado' | 'niebla' | 'llovizna' | 'lluvia' | 'nieve' | 'tormenta';

export interface Clima {
  fecha: string;
  maxima: number;
  minima: number;
  lluviaMm: number;
  cielo: Cielo;
  /** Horas del Perú, de 0 a 23. */
  tramos: { desde: number; hasta: number; temperatura: number; lluviaMm: number; cielo: Cielo }[];
}

export interface SitioCercano {
  nombre: string;
  distanciaMetros: number;
}

export interface RioCercano {
  rio: string;
  /** 2 moderado, 3 fuerte, 4 extremo. */
  nivel: number;
  fin: string;
  medidoEn: string | null;
  estacion: SitioCercano;
  /** El más cercano de los que podrían afectarse, si hay uno cerca. */
  poblado: SitioCercano | null;
}

export interface Rios {
  radioKm: number;
  obtenidoEn: string;
  avisos: RioCercano[];
}

export interface Enfermedad {
  enfermedad: 'dengue' | 'leptospirosis';
  anio: number;
  corte: string;
  /** Del año; nulo si el distrito no figura en el reporte. */
  casosDistrito: number | null;
  /** De todo el departamento, en las últimas `semanas`. */
  casosRecientes: number;
  semanas: number;
}

export interface Salud {
  lugar: Lugar;
  enfermedades: Enfermedad[];
}

export type Paso = 'interrumpido' | 'restringido' | 'por_confirmar';

export interface EmergenciaVial {
  paso: Paso;
  /** Tal como lo publica Provías Nacional. */
  tipo: string;
  ruta: string;
  sector: string | null;
  fecha: string | null;
}

export type ViaCercana = EmergenciaVial & { distanciaMetros: number };

export interface Vias {
  radioKm: number;
  obtenidoEn: string;
  /** La fuente no respondió y se muestra la última copia. */
  desactualizado: boolean;
  emergencias: ViaCercana[];
}

export interface ResultadoCapa {
  tema: string;
  nombre: string;
  tipo: 'aviso' | 'terreno';
  fuente: string;
  escala: string | null;
  estado: EstadoDato;
  motivo: string | null;
  niveles: { codigo: number; etiqueta: string }[];
  lugares: { nombre: string; peligro: string; distrito: string | null; distanciaMetros: number }[];
  /** Días siguientes con aviso ya publicado. */
  proximos?: { fecha: string; nivel: number }[];
  fechaDato: string | null;
  obtenidoEn: string | null;
  completo: boolean;
}

/** El terreno se pide aparte porque sus fuentes pueden tardar. */
export type Terreno = readonly ResultadoCapa[] | 'cargando' | 'error';

export interface Lugar {
  distrito: string;
  provincia: string;
  departamento: string;
  /** La zona toca más distritos. */
  otros: boolean;
}

export interface ConsultaRespuesta {
  consultadoEn: string;
  advertencia: string;
  /** Nulo si no se pudo saber el nombre. */
  lugar: Lugar | null;
  resultados: ResultadoCapa[];
}
