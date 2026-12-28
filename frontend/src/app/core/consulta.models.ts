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
  fechaDato: string | null;
  obtenidoEn: string | null;
  completo: boolean;
}

export interface ConsultaRespuesta {
  consultadoEn: string;
  advertencia: string;
  resultados: ResultadoCapa[];
}
