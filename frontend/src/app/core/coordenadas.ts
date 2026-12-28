import { Coordenada } from './consulta.models';

// Rectángulo que contiene al Perú. Solo filtra errores de escritura: el límite exacto lo valida la API.
const LAT = { min: -18.5, max: 0.1 };
const LON = { min: -81.5, max: -68.5 };

const NUMERO = /[+-]?\d+(?:[.,]\d+)?/g;
const GRADOS = /(\d+)\s*°\s*(\d+)\s*['’′]\s*(\d+(?:[.,]\d+)?)\s*(?:"|”|″|'')\s*([NSEOW])/gi;

/**
 * Lee "latitud, longitud" como se copia de un mapa: decimales (con punto o coma)
 * o grados, minutos y segundos. Lanza un Error con un mensaje para el usuario.
 */
export function leerCoordenadas(texto: string): Coordenada {
  const [a, b] = extraer(texto);
  const enLat = (n: number) => n >= LAT.min && n <= LAT.max;
  const enLon = (n: number) => n >= LON.min && n <= LON.max;

  if (enLat(a) && enLon(b)) return { lat: a, lon: b };
  // En el Perú los rangos no se superponen, así que el orden invertido no es ambiguo.
  if (enLat(b) && enLon(a)) return { lat: b, lon: a };
  if (a > 0 && b > 0 && ((enLat(-a) && enLon(-b)) || (enLat(-b) && enLon(-a)))) {
    throw new Error('En el Perú los dos números llevan signo menos. Ejemplo: -12.0464, -77.0428');
  }
  throw new Error('Esas coordenadas no están en el Perú.');
}

function extraer(texto: string): [number, number] {
  const grados = [...texto.matchAll(GRADOS)];
  if (grados.length === 2 && !texto.replace(GRADOS, '').replace(/[\s,;]/g, '')) {
    return grados.map(([, g, m, s, rumbo]) => {
      const valor = Number(g) + Number(m) / 60 + Number(s.replace(',', '.')) / 3600;
      return /[SOW]/i.test(rumbo) ? -valor : valor;
    }) as [number, number];
  }
  const numeros = texto.match(NUMERO) ?? [];
  const sobra = texto.replace(NUMERO, '').replace(/[\s,;()°]/g, '');
  if (numeros.length !== 2 || sobra) {
    throw new Error('Escribe latitud y longitud. Ejemplo: -12.0464, -77.0428');
  }
  return numeros.map((n) => Number(n.replace(',', '.'))) as [number, number];
}
