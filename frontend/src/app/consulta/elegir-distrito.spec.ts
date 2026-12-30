import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { LimiteDistrito } from '../core/consulta.models';
import { ElegirDistrito } from './elegir-distrito';

const LISTA = [
  { ubigeo: '200210', nombre: 'Suyo', provincia: 'Ayabaca', departamento: 'Piura' },
  { ubigeo: '200201', nombre: 'Ayabaca', provincia: 'Ayabaca', departamento: 'Piura' },
  { ubigeo: '200101', nombre: 'Piura', provincia: 'Piura', departamento: 'Piura' },
  { ubigeo: '020101', nombre: 'Huaraz', provincia: 'Huaraz', departamento: 'Áncash' },
];
const COORDENADAS: LimiteDistrito['coordinates'] = [[[[-80, -4.6], [-79.9, -4.6], [-79.9, -4.5], [-80, -4.6]]]];

describe('ElegirDistrito', () => {
  let f: ComponentFixture<ElegirDistrito>;
  let http: HttpTestingController;
  let elegido: LimiteDistrito | undefined;
  const campo = (id: string) => (f.nativeElement as HTMLElement).querySelector<HTMLSelectElement>('#' + id)!;
  const opciones = (id: string) => [...campo(id).options].slice(1).map((o) => o.textContent!.trim());
  const boton = () => (f.nativeElement as HTMLElement).querySelector('button')!;
  const elegir = async (id: string, valor: string) => {
    campo(id).value = valor;
    campo(id).dispatchEvent(new Event('change'));
    await f.whenStable();
  };

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    elegido = undefined;
    f = TestBed.createComponent(ElegirDistrito);
    f.componentInstance.elegido.subscribe((g) => (elegido = g));
    http = TestBed.inject(HttpTestingController);
    await f.whenStable();
  });

  const cargar = async () => {
    http.expectOne('/api/v1/distritos').flush(LISTA);
    await f.whenStable();
  };

  it('cada lista depende de la anterior y entrega el límite con su código', async () => {
    await cargar();
    expect(opciones('region')).toEqual(['Áncash', 'Piura']);
    expect(campo('provincia').disabled).toBe(true);
    await elegir('region', 'Piura');
    expect(opciones('provincia')).toEqual(['Ayabaca', 'Piura']);
    await elegir('provincia', 'Ayabaca');
    expect(opciones('distrito')).toEqual(['Ayabaca', 'Suyo']);
    expect(boton().disabled).toBe(true);
    await elegir('distrito', '200210');
    boton().click();
    const r = http.expectOne('/api/v1/distritos/limite');
    expect(r.request.body).toEqual({ ubigeo: '200210' });
    r.flush({ ubigeo: '200210', geometria: { type: 'MultiPolygon', coordinates: COORDENADAS } });
    expect(elegido).toEqual({ type: 'MultiPolygon', coordinates: COORDENADAS, ubigeo: '200210' });
  });

  it('al cambiar de región borra lo elegido', async () => {
    await cargar();
    await elegir('region', 'Piura');
    await elegir('provincia', 'Ayabaca');
    await elegir('distrito', '200210');
    await elegir('region', 'Áncash');
    expect(campo('provincia').value).toBe('');
    expect(campo('distrito').disabled).toBe(true);
    expect(boton().disabled).toBe(true);
  });

  it('si no carga la lista permite reintentar', async () => {
    http.expectOne('/api/v1/distritos').flush(null, { status: 503, statusText: 'x' });
    await f.whenStable();
    expect(f.nativeElement.textContent).toContain('No pudimos cargar la lista');
    boton().click();
    await cargar();
    expect(opciones('region').length).toBe(2);
  });
});
