import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Enfermedad } from '../core/consulta.models';
import { SaludTarjeta } from './salud';

const DENGUE: Enfermedad = { enfermedad: 'dengue', anio: 2026, corte: '2026-12-29', casosDistrito: 11043, casosRecientes: 1, semanas: 4 };

describe('SaludTarjeta', () => {
  let f: ComponentFixture<SaludTarjeta>;
  let http: HttpTestingController;
  const texto = () => (f.nativeElement as HTMLElement).textContent!.replace(/\s+/g, ' ');

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    f = TestBed.createComponent(SaludTarjeta);
    f.componentRef.setInput('geometria', { type: 'Point', coordinates: [-80.6, -5.2] });
    http = TestBed.inject(HttpTestingController);
    await f.whenStable();
  });

  const responder = async (otros: boolean, ...enfermedades: Enfermedad[]) => {
    http.expectOne('/api/v1/salud').flush({ lugar: { distrito: 'Bagua', provincia: 'Bagua', departamento: 'Amazonas', otros }, enfermedades });
    await f.whenStable();
  };

  it('muestra los casos del distrito, los recientes de la región y la fecha', async () => {
    await responder(false, DENGUE);
    expect(texto()).toContain('Dengue: 11 043 casos en 2026');
    expect(texto()).toContain('En el distrito de Bagua. En toda la región Amazonas, 1 caso en las últimas 4 semanas.');
    expect(texto()).toContain('hasta el 29 de diciembre');
    expect(texto()).not.toContain('más distritos');
  });

  it('un distrito que no figura no se presenta como libre de la enfermedad', async () => {
    await responder(true, { ...DENGUE, enfermedad: 'leptospirosis', casosDistrito: null, semanas: 1 });
    expect(texto()).toContain('Leptospirosis: sin casos en el reporte');
    expect(texto()).toContain('en la última semana');
    expect(texto()).toContain('los más recientes pueden faltar');
    expect(texto()).toContain('Tu zona toca más distritos');
  });

  it('si falla lo dice', async () => {
    http.expectOne('/api/v1/salud').flush(null, { status: 503, statusText: 'x' });
    await f.whenStable();
    expect(texto()).toContain('No significa que no haya');
  });
});
