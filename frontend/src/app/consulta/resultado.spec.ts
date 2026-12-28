import { TestBed } from '@angular/core/testing';
import { ResultadoCapa } from '../core/consulta.models';
import { Resultado } from './resultado';

const base: ResultadoCapa = {
  tema: 't', nombre: 'Lluvia fuerte', tipo: 'aviso', fuente: 'SENAMHI', escala: null, estado: 'ok',
  motivo: null, niveles: [{ codigo: 3, etiqueta: 'Nivel 3' }], lugares: [], fechaDato: '2026-12-28', obtenidoEn: null, completo: true,
};

async function texto(r: Partial<ResultadoCapa>): Promise<string> {
  const f = TestBed.createComponent(Resultado);
  f.componentRef.setInput('respuesta', { consultadoEn: '', advertencia: 'Aviso legal', resultados: [{ ...base, ...r }] });
  await f.whenStable();
  return (f.nativeElement as HTMLElement).textContent ?? '';
}

describe('Resultado', () => {
  it('muestra el nivel y la fecha sin moverla de día', async () => {
    const t = await texto({});
    expect(t).toContain('Nivel 3');
    expect(t).toContain('28/12/2026');
    expect(t).toContain('Aviso legal');
  });

  it('no presenta sin_dato como ausencia de peligro', async () => {
    expect(await texto({ estado: 'sin_dato', niveles: [] })).toContain('No significa que no haya peligro');
  });

  it('muestra las zonas críticas con su distancia', async () => {
    const lugares = [{ nombre: 'Quebrada Quirio', peligro: 'Flujo de detritos', distrito: 'Chosica', distanciaMetros: 420 }];
    const t = await texto({ niveles: [], lugares });
    expect(t).toContain('Huaico a 420 m: Quebrada Quirio, Chosica');
  });

  it('sin aviso o sin copia de hoy no tranquiliza', async () => {
    expect(await texto({ estado: 'sin_dato', motivo: 'sin_cruce', niveles: [] })).toContain('puede haber peligro');
    expect(await texto({ estado: 'no_disponible', niveles: [], fechaDato: null })).toContain('Aún no tenemos el aviso de hoy');
  });

  it('distingue la fuente caída y no muestra códigos internos', async () => {
    const t = await texto({ tipo: 'terreno', estado: 'no_disponible', niveles: [], fechaDato: null });
    expect(t).toContain('No se pudo consultar');
    expect(t).not.toContain('no_disponible');
  });
});
