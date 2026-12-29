import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ViaCercana, Vias } from '../core/consulta.models';
import { viales } from '../core/viales';
import { ViasTarjeta } from './vias';

const PUENTE: ViaCercana = {
  paso: 'interrumpido', tipo: 'COLAPSO DE PUENTE', ruta: 'PE-1NL', sector: 'PUENTE QUIROZ', fecha: '2020-12-08', distanciaMetros: 11132,
};
const datos = (emergencias: ViaCercana[], desactualizado = false): Vias => ({ radioKm: 20, obtenidoEn: '2026-12-29T15:00:00Z', desactualizado, emergencias });

describe('ViasTarjeta', () => {
  let f: ComponentFixture<ViasTarjeta>;
  const texto = () => (f.nativeElement as HTMLElement).textContent!.replace(/\s+/g, ' ');
  const crear = async (respuesta: () => Promise<Vias>) => {
    vi.spyOn(viales, 'cercanas').mockImplementation(respuesta);
    f = TestBed.createComponent(ViasTarjeta);
    f.componentRef.setInput('geometria', { type: 'Point', coordinates: [-80, -4.5] });
    await f.whenStable();
    await new Promise((ok) => setTimeout(ok));
    await f.whenStable();
  };
  const responder = (v: Vias) => crear(() => Promise.resolve(v));

  afterEach(() => vi.restoreAllMocks());

  it('dice en palabras sencillas qué pasó, dónde y si hay paso', async () => {
    await responder(datos([PUENTE]));
    expect(texto()).toContain('Puente caído');
    expect(texto()).toContain('Puente Quiroz, carretera PE-1NL');
    expect(texto()).toContain('No hay paso');
    expect(texto()).toContain('desde el 8 de diciembre de 2020');
    expect(texto()).toContain('a 11,1 km');
  });

  it('muestra tres y guarda el resto', async () => {
    await responder(datos(Array(5).fill({ ...PUENTE, sector: null })));
    expect(texto()).toContain('Carretera PE-1NL');
    expect(texto()).toContain('Ver 2 más');
  });

  it('sin daños reportados no afirma que las vías estén libres', async () => {
    await responder(datos([]));
    expect(texto()).toContain('No significa que todas las vías estén libres');
  });

  it('avisa si los datos son antiguos', async () => {
    await responder(datos([PUENTE], true));
    expect(texto()).toMatch(/Provías Nacional no respondió; datos de las .*10:00/);
  });

  it('si falla lo dice', async () => {
    await crear(() => Promise.reject(new Error('red')));
    expect(texto()).toContain('No significa que estén libres');
  });
});
