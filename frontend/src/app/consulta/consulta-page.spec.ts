import { viales } from '../core/viales';
import { HttpRequest, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, input, output } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Coordenada, LimiteDistrito, Punto } from '../core/consulta.models';
import { Ubicacion } from '../core/ubicacion';
import { ConsultaPage } from './consulta-page';
import { Mapa } from './mapa';

@Component({ selector: 'app-mapa', template: '' })
class MapaFalso {
  readonly punto = input<Punto | null>(null);
  readonly vertices = input<readonly Coordenada[]>([]);
  readonly limite = input<LimiteDistrito | null>(null);
  readonly dibujando = input(false);
  readonly eligiendo = input(false);
  readonly compacto = input(false);
  readonly grande = input(false);
  readonly marcado = output<Coordenada>();
  readonly ampliar = output<void>();
  readonly cerrar = output<void>();
}

const RESPUESTA = { consultadoEn: '', advertencia: 'Referencial', lugar: null, resultados: [] };

describe('ConsultaPage', () => {
  // Se prueba en vias.spec.ts; aquí no debe salir a la red.
  beforeEach(() => void vi.spyOn(viales, 'cercanas').mockReturnValue(new Promise(() => {})));

  let f: ComponentFixture<ConsultaPage>;
  let http: HttpTestingController;
  let mapa: MapaFalso;
  let darGps: (p: Punto) => void;
  let negarGps: (e: Error) => void;

  const texto = () => (f.nativeElement as HTMLElement).textContent ?? '';
  const boton = (t: string) =>
    [...(f.nativeElement as HTMLElement).querySelectorAll('button')].find((b) => b.textContent?.trim() === t);
  const pulsar = async (t: string) => {
    boton(t)!.click();
    await f.whenStable();
  };
  /** Vuelve al inicio con el historial del navegador, que responde de forma asíncrona. */
  const cambiar = async () => {
    const listo = new Promise((ok) => window.addEventListener('popstate', ok, { once: true }));
    boton('Cambiar')?.click() ?? history.back();
    await listo;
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
        { provide: Ubicacion, useValue: { obtener: () => new Promise<Punto>((ok, no) => ([darGps, negarGps] = [ok, no])) } },
      ],
    }).overrideComponent(ConsultaPage, { remove: { imports: [Mapa] }, add: { imports: [MapaFalso] } });
    f = TestBed.createComponent(ConsultaPage);
    document.body.append(f.nativeElement);
    http = TestBed.inject(HttpTestingController);
    await f.whenStable();
    mapa = f.debugElement.query((d) => d.componentInstance instanceof MapaFalso).componentInstance;
  });

  const pedido = (tipo: string) => (r: HttpRequest<{ tipo?: string }>) => r.url === '/api/v1/consultas' && r.body?.tipo === tipo;
  const avisos = () => http.expectOne(pedido('aviso'));

  afterEach(() => {
    http.match(pedido('terreno'));
    http.match('/api/v1/clima'); // Se prueba en clima.spec.ts.
    http.match('/api/v1/rios'); // Se prueba en rios.spec.ts.
    http.match('/api/v1/salud'); // Se prueba en salud.spec.ts.
    http.verify();
  });

  it('envía la zona como polígono cerrado, en longitud y latitud', async () => {
    await pulsar('Dibujar una zona');
    await tocar([-12, -77], [-12, -76]);
    expect(boton('Consultar esta zona')).toBeUndefined();
    await tocar([-11, -76], [-11, -76]); // El toque repetido no cuenta.
    await pulsar('Consultar esta zona');
    const r = avisos();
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
    avisos().flush({ detail: 'Las líneas de la zona se cruzan.' }, { status: 422, statusText: 'x' });
    await f.whenStable();
    expect(texto()).toContain('se cruzan');

    expect(boton('Volver a intentar')).toBeUndefined();
    await pulsar('Corregir zona');
    await pulsar('Deshacer');
    expect(mapa.vertices().length).toBe(3);
    expect(texto()).not.toContain('se cruzan');
  });

  it('cambiar de lugar cancela la consulta y borra el anterior', async () => {
    await tocar([-12, -77]);
    const r = avisos();
    expect(texto()).toContain('Consultando');
    await cambiar();
    expect(r.cancelled).toBe(true);
    expect(mapa.punto()).toBeNull();
    expect(texto()).not.toContain('Consultando');
  });

  it('ofrece el mapa si no se obtiene la ubicación', async () => {
    await pulsar('Ver mi zona ahora');
    expect(texto()).toContain('Buscando tu ubicación');
    negarGps(new Error('No diste permiso'));
    await new Promise((ok) => setTimeout(ok));
    await f.whenStable();
    expect(texto()).toContain('No diste permiso');
    await pulsar('Tocar el mapa');
    expect(texto()).toContain('Toca el lugar en el mapa');
  });

  const escribir = async (valor: string, accion: string) => {
    if (!f.nativeElement.querySelector('#coordenadas')) await pulsar('Escribir coordenadas');
    const campo = (f.nativeElement as HTMLElement).querySelector<HTMLInputElement>('#coordenadas')!;
    campo.value = valor;
    await pulsar(accion);
    return campo;
  };

  it('consulta las coordenadas escritas y acerca el mapa', async () => {
    await escribir('-12.0464, -77.0428', 'Consultar');
    const r = avisos();
    expect(r.request.body.geometria.coordinates).toEqual([-77.0428, -12.0464]);
    expect(mapa.punto()?.acercar).toBe(true);
    r.flush(RESPUESTA);
  });

  it('explica una coordenada mal escrita sin consultar', async () => {
    const campo = await escribir('Chosica', 'Consultar');
    expect(texto()).toContain('Escribe latitud y longitud');
    expect(campo.getAttribute('aria-invalid')).toBe('true');
  });

  it('permite armar una zona solo con coordenadas', async () => {
    await pulsar('Dibujar una zona');
    for (const c of ['-12, -77', '-12, -76', '-11, -76']) expect((await escribir(c, 'Agregar esquina')).value).toBe('');
    await pulsar('Consultar esta zona');
    avisos().flush(RESPUESTA);
    expect(document.activeElement?.textContent).toBe('Zona dibujada');
    await cambiar();
    expect(document.activeElement?.textContent).toContain('¿Hay peligro');
    expect(mapa.vertices().length).toBe(0);
  });

  it('muestra los avisos sin esperar al terreno y reintenta solo el terreno', async () => {
    await tocar([-12, -77]);
    const lento = http.expectOne(pedido('terreno'));
    avisos().flush(RESPUESTA);
    await f.whenStable();
    expect(texto()).toContain('Referencial');
    expect(texto()).toContain('Buscando lugares peligrosos');

    lento.flush(null, { status: 504, statusText: 'x' });
    await f.whenStable();
    expect(texto()).toContain('No se pudo consultar: lugares peligrosos cerca y cómo es el terreno. No significa que no haya peligro');

    const botones = [...(f.nativeElement as HTMLElement).querySelectorAll('button')].filter((b) => b.textContent?.includes('Volver a intentar'));
    botones.at(-1)!.click();
    await f.whenStable();
    http.expectNone(pedido('aviso'));
    expect(texto()).toContain('Referencial');
    http.expectOne(pedido('terreno')).flush(RESPUESTA);
    await f.whenStable();
    expect(texto()).not.toContain('Buscando lugares peligrosos');
  });

  it('vuelve a intentar la misma consulta', async () => {
    await tocar([-12, -77]);
    http.expectNone('/api/v1/clima');
    avisos().flush(RESPUESTA);
    await f.whenStable();
    http.expectOne('/api/v1/clima').flush(null, { status: 503, statusText: 'x' });
    await f.whenStable();
    expect(texto()).toContain('Referencial');
    await pulsar('Volver a intentar');
    const r = avisos();
    expect(r.request.body.geometria.coordinates).toEqual([-77, -12]);
    r.flush(RESPUESTA);
  });

  it('nombra el lugar consultado', async () => {
    const titulo = () => (f.nativeElement as HTMLElement).querySelector('h1')?.parentElement?.textContent?.trim();
    await tocar([-12, -77]);
    const lugar = { distrito: 'Contumazá', provincia: 'Contumazá', departamento: 'Cajamarca', otros: false };
    avisos().flush({ ...RESPUESTA, lugar });
    await f.whenStable();
    expect(titulo()).toBe('ContumazáContumazá, Cajamarca');

    await pulsar('Volver a intentar');
    expect(titulo()).toBe('Lugar marcado');
    avisos().flush({ ...RESPUESTA, lugar: { ...lugar, provincia: 'Cajamarca', otros: true } });
    await f.whenStable();
    expect(titulo()).toBe('Contumazá y otrosCajamarca');
  });

  it('abre el mapa grande y al volver conserva el resultado', async () => {
    await tocar([-12, -77]);
    avisos().flush(RESPUESTA);
    mapa.ampliar.emit();
    await f.whenStable();
    expect(mapa.grande()).toBe(true);
    await tocar([-11, -76]); // Solo se mira: no consulta otro lugar.
    http.expectNone(pedido('aviso'));

    const listo = new Promise((ok) => window.addEventListener('popstate', ok, { once: true }));
    mapa.cerrar.emit();
    await listo;
    await f.whenStable();
    expect(mapa.grande()).toBe(false);
    expect(texto()).toContain('Referencial');
  });

  it('consulta un distrito elegido de la lista enviando solo su código', async () => {
    await pulsar('Elegir distrito');
    http.expectOne('/api/v1/distritos').flush([{ ubigeo: '200210', nombre: 'Suyo', provincia: 'Ayabaca', departamento: 'Piura' }]);
    await f.whenStable();
    for (const [id, valor] of [['region', 'Piura'], ['provincia', 'Ayabaca'], ['distrito', '200210']]) {
      const s = (f.nativeElement as HTMLElement).querySelector<HTMLSelectElement>('#' + id)!;
      s.value = valor;
      s.dispatchEvent(new Event('change'));
      await f.whenStable();
    }
    await pulsar('Consultar distrito');
    const coordinates = [[[[-80, -4.6], [-79.9, -4.6], [-79.9, -4.5], [-80, -4.6]]]];
    http.expectOne('/api/v1/distritos/limite').flush({ ubigeo: '200210', geometria: { type: 'MultiPolygon', coordinates } });
    await f.whenStable();
    expect(texto()).toContain('Distrito elegido');
    expect(texto()).toContain('Consultando…');
    const r = avisos();
    expect(r.request.body).toEqual({ tipo: 'aviso', ubigeo: '200210', precisionMetros: null });
    r.flush({ ...RESPUESTA, lugar: { distrito: 'Suyo', provincia: 'Ayabaca', departamento: 'Piura', otros: false } });
    await f.whenStable();
    expect(mapa.limite()?.ubigeo).toBe('200210');
    await tocar([-12, -77]); // Un toque suelto no lo borra.
    http.expectNone(pedido('aviso'));
    expect(texto()).toContain('Suyo');
  });

  it('ignora un GPS que llega tarde', async () => {
    await pulsar('Ver mi zona ahora');
    await cambiar();
    darGps({ lat: -12, lon: -77, precisionMetros: 20 });
    await new Promise((ok) => setTimeout(ok));
    await f.whenStable();
    expect(mapa.punto()).toBeNull();
  });
});
