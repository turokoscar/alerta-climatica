import { Geometria } from './consulta.models';
import { Viales, metros } from './viales';

const e = (CodigoCondicionTransito: string, Latitud: number, TipoEmergencia: string, Sector: string) => ({
  CodigoCondicionTransito, Latitud, Longitud: Latitud ? -80 : 0, Ruta: 'PE-1NL', Sector, TipoEmergencia, Fecha: '08/12/2026',
});
const DATOS = [
  e('02', -4.51, 'DERRUMBE\r\n', 'CERCA'), e('03', -4.6, 'COLAPSO DE PUENTE', 'PUENTE QUIROZ'), e('09', -4.55, 'HUAICO', 'RARO'),
  e('03', -5.5, 'HUAICO', 'LEJOS'), e('01', -4.5, 'HUAICO', 'NORMAL'), e('02', -4.5, 'OTROS TRABAJOS DE PREVENCIÓN', 'OBRA'),
  e('02', -4.5, 'ENCAUSAMIENTO DE CURSOS DE AGUAS', 'OBRA'), e('02', 0, 'HUAICO', 'SIN PUNTO'),
];
const PUNTO: Geometria = { type: 'Point', coordinates: [-80, -4.5] };
const responder = (cuerpo: unknown) => vi.fn((_: string) => Promise.resolve(new Response(JSON.stringify(cuerpo))));

describe('Viales', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
    vi.useRealTimers();
  });

  it('pone primero las cerradas y omite lejanas, obras preventivas y paso normal', async () => {
    vi.stubGlobal('fetch', responder({ success: true, data: DATOS }));
    const { emergencias } = await new Viales().cercanas(PUNTO);
    expect(emergencias.map((v) => [v.sector, v.paso])).toEqual([
      ['PUENTE QUIROZ', 'interrumpido'], ['CERCA', 'restringido'], ['RARO', 'por_confirmar'],
    ]);
    expect(emergencias[0]).toMatchObject({ fecha: '2026-12-08', distanciaMetros: 11132 });
    expect(emergencias[1].tipo).toBe('DERRUMBE');
  });

  it('descarga una sola vez y no envía la ubicación', async () => {
    const f = responder({ success: true, data: DATOS });
    vi.stubGlobal('fetch', f);
    const v = new Viales();
    await Promise.all([v.cercanas(PUNTO), v.pais()]);
    await v.pais();
    expect(f).toHaveBeenCalledTimes(1);
    expect(f.mock.calls[0][0]).not.toMatch(/-80|-4\.5/);
  });

  it.each([{ success: true, data: [] }, { success: false, data: null }])('trata una lista vacía como falla: %o', async (cuerpo) => {
    vi.stubGlobal('fetch', responder(cuerpo));
    await expect(new Viales().pais()).rejects.toThrow();
  });

  it('si la fuente cae, usa la copia y lo indica', async () => {
    vi.useFakeTimers({ now: new Date('2026-12-29T15:00:00Z') });
    vi.stubGlobal('fetch', responder({ success: true, data: DATOS }));
    const v = new Viales();
    await v.pais();
    vi.stubGlobal('fetch', vi.fn(() => Promise.reject(new TypeError('red'))));
    vi.setSystemTime(new Date('2026-12-29T16:00:00Z'));
    expect(await v.cercanas(PUNTO)).toMatchObject({ desactualizado: true, obtenidoEn: '2026-12-29T15:00:00.000Z' });
  });

  it('mide hasta el borde de una zona y da cero dentro', () => {
    const zona: Geometria = { type: 'Polygon', coordinates: [[[-80.1, -4.6], [-79.9, -4.6], [-79.9, -4.4], [-80.1, -4.4], [-80.1, -4.6]]] };
    expect(metros(zona, -80, -4.5)).toBe(0);
    const partes = { type: 'MultiPolygon' as const, ubigeo: '1', coordinates: [[[[-70, -4], [-69, -4], [-69, -3], [-70, -4]]], zona.coordinates] } as Geometria;
    expect(metros(partes, -80, -4.5)).toBe(0);
    expect(metros(zona, -80, -4.7)).toBeCloseTo(11132, 0);
    expect(metros(zona, -79.8, -4.5)).toBeCloseTo(11132 * Math.cos((4.5 * Math.PI) / 180), 0);
  });
});
