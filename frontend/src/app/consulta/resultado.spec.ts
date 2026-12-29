import { viales } from '../core/viales';
import { TestBed } from '@angular/core/testing';
import { Lugar, ResultadoCapa } from '../core/consulta.models';
import { Resultado } from './resultado';

const base: ResultadoCapa = {
  tema: 'lluvia_24h', nombre: 'Lluvia', tipo: 'aviso', fuente: 'SENAMHI', escala: null, estado: 'ok',
  motivo: null, niveles: [{ codigo: 3, etiqueta: 'Nivel 3' }], lugares: [], fechaDato: '2026-12-28', vigenteHasta: '2026-12-29T11:00:00-05:00', vencido: false, obtenidoEn: null, completo: true,
};

async function texto(r: Partial<ResultadoCapa>, lugar: Lugar | null = null): Promise<string> {
  const f = TestBed.createComponent(Resultado);
  const capa = { ...base, ...r };
  const esTerreno = capa.tipo === 'terreno';
  f.componentRef.setInput('respuesta', { consultadoEn: '', advertencia: 'Aviso legal', lugar, resultados: esTerreno ? [] : [capa] });
  f.componentRef.setInput('terreno', esTerreno ? [capa] : []);
  await f.whenStable();
  return (f.nativeElement as HTMLElement).textContent ?? '';
}

describe('Resultado', () => {
  // Se prueba en vias.spec.ts; aquí no debe salir a la red.
  beforeEach(() => void vi.spyOn(viales, 'cercanas').mockReturnValue(new Promise(() => {})));

  it('muestra el aviso, su color en palabras y la fecha sin moverla de día', async () => {
    const t = await texto({});
    expect(t).toContain('Lluvia fuerte');
    expect(t).toContain('Aviso de SENAMHI: naranja. Vigente hasta las 11:00 del martes 29 de diciembre.');
    expect(t).toContain('Qué hacer ahora');
    expect(t).toContain('SENAMHI, 28/12/2026');
    expect(t).toContain('Aviso legal');
  });

  it('avisa si muestra una copia antigua, con la hora de Perú', async () => {
    const t = await texto({ estado: 'desactualizado', obtenidoEn: '2026-12-28T20:05:00Z' });
    expect(t).toContain('dato de las 15:05');
  });

  it('sin aviso o sin copia de hoy no tranquiliza', async () => {
    expect(await texto({ estado: 'sin_dato', motivo: 'sin_cruce', niveles: [] })).toContain('puede haber peligro. Vigente hasta las 11:00 del martes 29');
    const t = await texto({ estado: 'no_disponible', niveles: [], fechaDato: null });
    expect(t).toContain('No pudimos comprobar todos los avisos');
    expect(t).not.toContain('Por ahora no hay aviso');
    expect(t).not.toContain('no_disponible');
  });

  it('sin aviso nuevo usa el último y dice que venció', async () => {
    const t = await texto({ vencido: true });
    expect(t).toContain('Lluvia fuerte');
    expect(t).toContain('Último aviso de SENAMHI: naranja. Venció a las 11:00 del martes 29 de diciembre y aún no tenemos el siguiente.');
    const sin = await texto({ vencido: true, estado: 'sin_dato', motivo: 'sin_cruce', niveles: [] });
    expect(sin).toContain('Sin aviso en el último reporte');
    expect(sin).toContain('El aviso de lluvia venció a las 11:00');
    expect(sin).not.toContain('No pudimos comprobar');
  });

  it('muestra tres lugares y guarda el resto', async () => {
    const lugar = { nombre: 'Quebrada Quirio', peligro: 'Flujo de detritos', distrito: 'Chosica', distanciaMetros: 420 };
    const t = await texto({ tipo: 'terreno', niveles: [], lugares: Array(5).fill(lugar) });
    expect(t).toMatch(/Huaico\s*Quebrada Quirio, Chosica\s*a 420 m/);
    expect(t).toContain('Ver 2 más');
  });

  it('junta las fuentes caídas y no presenta la falta de dato como ausencia de peligro', async () => {
    const t = await texto({ tipo: 'terreno', nombre: 'Derrumbes', estado: 'no_disponible', niveles: [], fechaDato: null });
    expect(t).toContain('No se pudo consultar: derrumbes. No significa que no haya peligro');
    expect(await texto({ tipo: 'terreno', estado: 'sin_dato', niveles: [] })).toContain('No significa que no haya peligro');
  });

  it('advierte sobre el SAMU donde no está confirmado', async () => {
    const lugar = (departamento: string, provincia: string) => ({ distrito: 'X', provincia, departamento, otros: false });
    const aviso = 'El SAMU no atiende en todas';
    expect(await texto({}, lugar('Piura', 'Talara'))).not.toContain(aviso);
    expect(await texto({}, lugar('Lima', 'Huaral'))).not.toContain(aviso);
    expect(await texto({}, lugar('Lima', 'Lima'))).toContain(aviso);
    expect(await texto({}, lugar('Cajamarca', 'Contumazá'))).toContain(aviso);
    expect(await texto({}, null)).toContain(aviso);
  });

  it('resume los niveles del terreno de una zona', async () => {
    const niveles = [{ codigo: 5, etiqueta: 'Muy alta' }, { codigo: 3, etiqueta: 'Media' }, { codigo: 1, etiqueta: 'Muy baja' }];
    expect(await texto({ tipo: 'terreno', niveles })).toContain('De muy baja a muy alta, según la parte de la zona');
    expect(await texto({ tipo: 'terreno', niveles: niveles.slice(1, 2) })).toContain('Media');
  });

  it('muestra la fecha de la copia del terreno cuando INGEMMET no responde', async () => {
    const copia: Partial<ResultadoCapa> = { tipo: 'terreno', estado: 'desactualizado', niveles: [{ codigo: 4, etiqueta: 'Alta' }], obtenidoEn: '2026-12-20T17:00:00Z' };
    const t = await texto(copia);
    expect(t).toContain('Alta');
    expect(t).toContain('INGEMMET no respondió; dato guardado el 20 de diciembre de 2026.');
  });

  it('adelanta el pronóstico solo si falta un aviso', async () => {
    const ver = async (estado: ResultadoCapa['estado'], motivo: ResultadoCapa['motivo']) => {
      const f = TestBed.createComponent(Resultado);
      f.componentRef.setInput('geometria', { type: 'Point', coordinates: [-77, -12] });
      f.componentRef.setInput('respuesta', { consultadoEn: '', advertencia: '', lugar: null, resultados: [{ ...base, tipo: 'aviso', estado, motivo, niveles: [] }] });
      f.componentRef.setInput('terreno', []);
      await f.whenStable();
      const t = (f.nativeElement as HTMLElement).textContent!;
      const respaldo = t.includes('Lluvia prevista para hoy');
      return { respaldo, antes: t.indexOf(respaldo ? 'Lluvia prevista' : 'El clima hoy') < t.indexOf('¿Necesitas ayuda?') };
    };
    expect(await ver('no_disponible', null)).toEqual({ respaldo: true, antes: true });
    expect(await ver('sin_dato', 'sin_cruce')).toEqual({ respaldo: false, antes: false });
  });

  it('ofrece los teléfonos de emergencia', async () => {
    const f = TestBed.createComponent(Resultado);
    f.componentRef.setInput('respuesta', { consultadoEn: '', advertencia: '', lugar: null, resultados: [base] });
    f.componentRef.setInput('terreno', []);
    await f.whenStable();
    const enlaces = [...(f.nativeElement as HTMLElement).querySelectorAll('a[href^="tel:"]')].map((a) => a.getAttribute('href'));
    expect(enlaces).toEqual(['tel:116', 'tel:115', 'tel:105', 'tel:106']);
  });
});
