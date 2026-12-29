import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ViaCercana, Vias } from '../core/consulta.models';
import { ViasTarjeta } from './vias';

const PUENTE: ViaCercana = {
  paso: 'interrumpido', tipo: 'COLAPSO DE PUENTE', ruta: 'PE-1NL', sector: 'PUENTE QUIROZ', fecha: '2020-12-08', distanciaMetros: 11132,
};
const datos = (emergencias: ViaCercana[], desactualizado = false): Vias => ({ radioKm: 20, obtenidoEn: '2026-12-29T15:00:00Z', desactualizado, emergencias });

describe('ViasTarjeta', () => {
  let f: ComponentFixture<ViasTarjeta>;
  const texto = () => (f.nativeElement as HTMLElement).textContent!.replace(/\s+/g, ' ');
  const responder = async (v: Vias) => {
    TestBed.inject(HttpTestingController).expectOne('/api/v1/vias').flush(v);
    await f.whenStable();
  };

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    f = TestBed.createComponent(ViasTarjeta);
    f.componentRef.setInput('geometria', { type: 'Point', coordinates: [-80, -4.5] });
    await f.whenStable();
  });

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
    TestBed.inject(HttpTestingController).expectOne('/api/v1/vias').flush(null, { status: 503, statusText: 'x' });
    await f.whenStable();
    expect(texto()).toContain('No significa que estén libres');
  });
});
