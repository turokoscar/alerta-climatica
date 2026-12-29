import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Clima } from '../core/consulta.models';
import { ClimaTarjeta } from './clima';

const CLIMA: Clima = {
  fecha: '2026-12-28', maxima: 19, minima: -3, lluviaMm: 22.4, cielo: 'lluvia',
  tramos: [
    { desde: 10, hasta: 13, temperatura: 15, lluviaMm: 1.8, cielo: 'lluvia' },
    { desde: 21, hasta: 0, temperatura: 9, lluviaMm: 0, cielo: 'despejado' },
  ],
};

describe('ClimaTarjeta', () => {
  let f: ComponentFixture<ClimaTarjeta>;
  let http: HttpTestingController;
  const texto = () => (f.nativeElement as HTMLElement).textContent ?? '';

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    f = TestBed.createComponent(ClimaTarjeta);
    f.componentRef.setInput('geometria', { type: 'Point', coordinates: [-77, -12] });
    http = TestBed.inject(HttpTestingController);
    await f.whenStable();
  });

  it('muestra el día y las próximas horas en palabras', async () => {
    expect(texto()).toContain('Buscando el clima');
    const r = http.expectOne('/api/v1/clima');
    expect(r.request.body.geometria.coordinates).toEqual([-77, -12]);
    r.flush(CLIMA);
    await f.whenStable();
    expect(texto()).toContain('19°');
    expect(texto()).toContain('-3°');
    expect(texto()).toContain('Lluvia en algún momento del día. Lluvia total: cerca de 22 mm.');
    expect(texto()).toContain('10 a 1 p. m.');
    expect(texto()).toContain('9 a 12 a. m.');
    expect(texto()).toContain('1,8 mm');
    expect(texto()).toContain('haz caso al aviso');
  });

  it('como respaldo aclara que no es un aviso y enlaza a SENAMHI', async () => {
    http.expectOne('/api/v1/clima').flush(CLIMA);
    f.componentRef.setInput('respaldo', true);
    await f.whenStable();
    expect(texto()).toContain('Lluvia prevista para hoy');
    expect(texto()).toContain('Es un pronóstico, no un aviso oficial.');
    expect(f.nativeElement.querySelector('a[href*="senamhi.gob.pe"]')).not.toBeNull();
  });

  it('si falla lo dice sin tecnicismos', async () => {
    http.expectOne('/api/v1/clima').flush(null, { status: 503, statusText: 'x' });
    await f.whenStable();
    expect(texto()).toContain('No pudimos traer el clima.');
  });
});
