import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { RioCercano, Rios } from '../core/consulta.models';
import { RiosTarjeta } from './rios';

const PIURA: RioCercano = {
  rio: 'PIURA', nivel: 4, fin: '2026-12-30T21:00:00Z', medidoEn: '2026-12-30T01:00:00Z',
  estacion: { nombre: 'PUENTE EGUIGUREN', distanciaMetros: 5400 }, poblado: { nombre: 'CHATO CHICO', distanciaMetros: 3200 },
};
const datos = (...avisos: RioCercano[]): Rios => ({ radioKm: 20, obtenidoEn: '2026-12-30T15:00:00Z', avisos });

describe('RiosTarjeta', () => {
  let f: ComponentFixture<RiosTarjeta>;
  let http: HttpTestingController;
  const texto = () => (f.nativeElement as HTMLElement).textContent!.replace(/\s+/g, ' ');

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    f = TestBed.createComponent(RiosTarjeta);
    f.componentRef.setInput('geometria', { type: 'Point', coordinates: [-80.6, -5.2] });
    f.componentRef.setInput('precisionMetros', 40);
    http = TestBed.inject(HttpTestingController);
    await f.whenStable();
  });

  const responder = async (r: Rios) => {
    http.expectOne('/api/v1/rios').flush(r);
    await f.whenStable();
  };

  it('dice el peligro, a quién puede afectar y hasta cuándo, en hora del Perú', async () => {
    const p = http.expectOne('/api/v1/rios');
    expect(p.request.body).toEqual({ geometria: { type: 'Point', coordinates: [-80.6, -5.2] }, precisionMetros: 40 });
    p.flush(datos(PIURA));
    await f.whenStable();
    expect(texto()).toContain('Río Piura: peligro extremo');
    expect(texto()).toContain('Puede afectar a Chato Chico, a 3,2 km.');
    expect(texto()).toContain('Aviso hasta el 30 de diciembre, 16:00. Medido el 29 de diciembre, 20:00.');
    expect(texto()).toContain('No dicen si tu lugar puede inundarse');
  });

  it('si lo más cercano es la estación, indica dónde se midió', async () => {
    await responder(datos({ ...PIURA, nivel: 2, poblado: null, medidoEn: null }));
    expect(texto()).toContain('peligro moderado');
    expect(texto()).toContain('Estación Puente Eguiguren, a 5,4 km.');
    expect(texto()).not.toContain('Medido el');
  });

  it('no nombra un poblado más lejano que la estación', async () => {
    await responder(datos({ ...PIURA, estacion: { nombre: 'PUENTE EGUIGUREN', distanciaMetros: 600 } }));
    expect(texto()).toContain('Estación Puente Eguiguren, a 600 m.');
    expect(texto()).not.toContain('Chato Chico');
  });

  it('sin avisos cerca no tranquiliza', async () => {
    await responder(datos());
    expect(texto()).toContain('Ríos: sin aviso a menos de 20 km. SENAMHI no mide todos los ríos.');
  });

  it('si falla lo dice', async () => {
    http.expectOne('/api/v1/rios').flush(null, { status: 503, statusText: 'x' });
    await f.whenStable();
    expect(texto()).toContain('no pudimos comprobar si hay aviso');
  });
});
