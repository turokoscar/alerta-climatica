import { ResultadoCapa } from '../core/consulta.models';
import { COLORES, resumir } from './resumen';

const capa = (tema: string, r: Partial<ResultadoCapa>): ResultadoCapa => ({
  tema, nombre: tema, tipo: 'aviso', fuente: 'SENAMHI', escala: null, estado: 'ok', motivo: null,
  niveles: [], lugares: [], fechaDato: '2026-12-28', vigenteHasta: '2026-12-29T11:00:00-05:00', vencido: false, obtenidoEn: null, completo: true, ...r,
});
const nivel = (codigo: number): Partial<ResultadoCapa> => ({ niveles: [{ codigo, etiqueta: '' }] });
const SIN_AVISO: Partial<ResultadoCapa> = { estado: 'sin_dato', motivo: 'sin_cruce' };
const CAIDA: Partial<ResultadoCapa> = { estado: 'no_disponible' };
const SIN_CLASIFICAR: Partial<ResultadoCapa> = { estado: 'sin_dato', motivo: 'sin_clasificar' };

const caso = (lluvia: Partial<ResultadoCapa>, huaicos: Partial<ResultadoCapa>) =>
  resumir([capa('lluvia_24h', lluvia), capa('activacion_quebradas', huaicos)]);

describe('resumir', () => {
  it('encabeza el aviso más grave y deja el otro debajo', () => {
    const a = caso(nivel(4), nivel(3));
    expect([a.tono, a.titulo, a.otros.map((o) => o.nombre)]).toEqual([4, 'Lluvia extrema', ['Huaicos']]);
    const b = caso(nivel(2), nivel(3));
    expect([b.tono, b.titulo, b.otros.map((o) => o.nombre)]).toEqual([3, 'Peligro fuerte de huaicos', ['Lluvia']]);
  });

  it('une los dos avisos si tienen el mismo nivel', () => {
    const r = caso(nivel(3), nivel(3));
    expect([r.tono, r.titulo, r.otros]).toEqual([3, 'Lluvia y huaicos: nivel fuerte', []]);
  });

  it('dice que no hay aviso solo si comprobó los dos', () => {
    expect(caso(SIN_AVISO, SIN_AVISO).titulo).toBe('Por ahora no hay aviso');
    for (const falla of [CAIDA, SIN_CLASIFICAR]) {
      expect(caso(SIN_AVISO, falla).tono).toBe('sin_comprobar');
      expect(caso(falla, SIN_AVISO).tono).toBe('sin_comprobar');
    }
    expect(resumir([]).tono).toBe('sin_comprobar');
  });

  it('una falla no oculta el aviso que sí llegó, ni al revés', () => {
    const r = caso(CAIDA, nivel(2));
    expect([r.tono, r.otros[0].comprobado]).toEqual([2, false]);
  });

  it('los colores cumplen el contraste de 4,5:1', () => {
    const luz = (hex: string) => {
      const [r, g, b] = [1, 3, 5]
        .map((i) => parseInt(hex.slice(i, i + 2), 16) / 255)
        .map((c) => (c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4));
      return 0.2126 * r + 0.7152 * g + 0.0722 * b;
    };
    for (const { fondo, texto } of Object.values(COLORES)) {
      const [a, b] = [luz(fondo), luz(texto)].sort((x, y) => y - x);
      expect((a + 0.05) / (b + 0.05)).toBeGreaterThanOrEqual(4.5);
    }
  });
});
