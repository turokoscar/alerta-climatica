import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, input, output } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Coordenada, Punto } from '../core/consulta.models';
import { Ubicacion } from '../core/ubicacion';
import { ConsultaPage } from './consulta-page';
import { Mapa } from './mapa';

@Component({ selector: 'app-mapa', template: '' })
class MapaFalso {
  readonly punto = input<Punto | null>(null);
  readonly vertices = input<readonly Coordenada[]>([]);
  readonly dibujando = input(false);
  readonly marcado = output<Coordenada>();
}

const RESPUESTA = { consultadoEn: '', advertencia: 'Referencial', resultados: [] };

describe('ConsultaPage', () => {
  let f: ComponentFixture<ConsultaPage>;
  let http: HttpTestingController;
  let mapa: MapaFalso;
  let darGps: (p: Punto) => void;

  const texto = () => (f.nativeElement as HTMLElement).textContent ?? '';
  const boton = (t: string) =>
    [...(f.nativeElement as HTMLElement).querySelectorAll('button')].find((b) => b.textContent?.trim() === t);
  const pulsar = async (t: string) => {
    boton(t)!.click();
    await f.whenStable();
  };
  const tocar = async (...cs: [number, number][]) => {
    for (const [lat, lon] of cs) mapa.marcado.emit({ lat, lon });
    await f.whenStable();
  };

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: Ubicacion, useValue: { obtener: () => new Promise<Punto>((ok) => (darGps = ok)) } },
      ],
    }).overrideComponent(ConsultaPage, { remove: { imports: [Mapa] }, add: { imports: [MapaFalso] } });
    f = TestBed.createComponent(ConsultaPage);
    http = TestBed.inject(HttpTestingController);
    await f.whenStable();
    mapa = f.debugElement.query((d) => d.componentInstance instanceof MapaFalso).componentInstance;
  });

  afterEach(() => http.verify());

  it('envía la zona como polígono cerrado, en longitud y latitud', async () => {
    await pulsar('Dibujar una zona');
    await tocar([-12, -77], [-12, -76]);
    expect(boton('Consultar esta zona')).toBeUndefined();
    await tocar([-11, -76], [-11, -76]); // El toque repetido no cuenta.
    await pulsar('Consultar esta zona');
    const r = http.expectOne('/api/v1/consultas');
    expect(r.request.body.geometria).toEqual({
      type: 'Polygon',
      coordinates: [[[-77, -12], [-76, -12], [-76, -11], [-77, -12]]],
    });
    r.flush(RESPUESTA);
    await f.whenStable();
    expect(texto()).toContain('Referencial');

    await tocar([-10, -75]);
    expect(mapa.vertices().length).toBe(3);
  });

  it('permite corregir una zona rechazada sin perder sus esquinas', async () => {
    await pulsar('Dibujar una zona');
    await tocar([-12, -77], [-11, -76], [-12, -76], [-11, -77]);
    await pulsar('Consultar esta zona');
    http
      .expectOne('/api/v1/consultas')
      .flush({ detail: 'Las líneas del polígono se cruzan.' }, { status: 422, statusText: 'x' });
    await f.whenStable();
    expect(texto()).toContain('se cruzan');

    await pulsar('Corregir zona');
    await pulsar('Deshacer');
    expect(mapa.vertices().length).toBe(3);
    expect(texto()).not.toContain('se cruzan');
  });

  it('cambiar de modo cancela la consulta y borra el lugar anterior', async () => {
    await tocar([-12, -77]);
    const r = http.expectOne('/api/v1/consultas');
    await pulsar('Dibujar una zona');
    expect(r.cancelled).toBe(true);
    expect(mapa.punto()).toBeNull();
    expect(texto()).not.toContain('Consultando');
  });

  it('ignora un GPS que llega tarde', async () => {
    await pulsar('Usar mi ubicación');
    await pulsar('Dibujar una zona');
    darGps({ lat: -12, lon: -77, precisionMetros: 20 });
    await f.whenStable();
    expect(mapa.punto()).toBeNull();
  });
});
