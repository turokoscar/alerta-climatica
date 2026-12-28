import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Mapa } from './mapa';

describe('Mapa', () => {
  let f: ComponentFixture<Mapa>;
  const html = () => f.nativeElement as HTMLElement;
  const casilla = (nombre: string) =>
    [...html().querySelectorAll('label')].find((l) => l.textContent?.includes(nombre))!.querySelector('input')!;

  beforeEach(async () => {
    vi.stubGlobal('ResizeObserver', class { observe() {} disconnect() {} });
    vi.stubGlobal('fetch', vi.fn(() => Promise.resolve(new Response(null, { status: 503 }))));
    f = TestBed.createComponent(Mapa);
    await f.whenStable();
    [...html().querySelectorAll('button')].find((b) => b.textContent?.includes('Capas'))!.click();
    await f.whenStable();
  });

  afterEach(() => vi.unstubAllGlobals());

  it('muestra la leyenda solo de las capas activas y avisa si hay que acercarse', async () => {
    expect(html().textContent).not.toContain('Muy alta');
    casilla('Derrumbes y huaicos').click();
    await f.whenStable();
    expect(html().textContent).toContain('Muy alta');
    expect(html().textContent).toContain('Acerca el mapa para ver esta capa.');
    casilla('Derrumbes y huaicos').click();
    await f.whenStable();
    expect(html().textContent).not.toContain('Muy alta');
  });

  it('si una capa falla, no la presenta como falta de peligro', async () => {
    casilla('Lugares peligrosos').click();
    await new Promise((ok) => setTimeout(ok));
    await f.whenStable();
    expect(html().textContent).toContain('No se pudo cargar completa. No significa que no haya peligro.');
  });

  it('cambia el fondo del mapa', async () => {
    casilla('Satélite').click();
    await f.whenStable();
    expect(html().querySelector('.leaflet-control-attribution')?.textContent).toContain('EOX');
  });
});
