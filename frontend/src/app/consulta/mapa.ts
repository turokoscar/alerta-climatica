import { Component, ElementRef, OnDestroy, afterNextRender, effect, input, output, signal, untracked, viewChild } from '@angular/core';
import * as L from 'leaflet';
import { Coordenada, LimiteDistrito, Punto } from '../core/consulta.models';
import { CAPAS, FONDOS, IdFondo } from './capas';
import { Icono } from './iconos';

const PERU: L.LatLngBoundsLiteral = [
  [-18.4, -81.4],
  [0, -68.6],
];
/** Con el tamaño real, el país entero se ve desde este acercamiento. */
const ZOOM_PERU = 5;
/** Más lejos que esto, un toque puede errar por kilómetros: en vez de marcar, acerca el mapa. */
const ZOOM_PARA_MARCAR = 11;

const PIN = L.divIcon({
  className: '',
  iconSize: [40, 48],
  iconAnchor: [20, 47],
  html: `<svg viewBox="0 0 48 58" width="40" height="48" aria-hidden="true"><path d="M24 56S4 38 4 22a20 20 0 0 1 40 0c0 16-20 34-20 34Z" fill="#0b4a5e" stroke="#fff" stroke-width="4"/><circle cx="24" cy="22" r="7" fill="#fff"/></svg>`,
});

/** Leaflet usa latitud y longitud, al revés que GeoJSON. */
const latLng = (l: LimiteDistrito) => l.coordinates.map((p) => p.map((anillo) => anillo.map(([lon, lat]): L.LatLngTuple => [lat, lon])));

@Component({
  selector: 'app-mapa',
  imports: [Icono],
  templateUrl: './mapa.html',
  host: { class: 'relative isolate block' },
})
export class Mapa implements OnDestroy {
  readonly punto = input<Punto | null>(null);
  readonly vertices = input<readonly Coordenada[]>([]);
  readonly limite = input<LimiteDistrito | null>(null);
  /** Mientras se dibuja, dos toques seguidos no deben acercar el mapa. */
  readonly dibujando = input(false);
  /** La persona está eligiendo un lugar: tocar un lugar crítico también lo marca. */
  readonly eligiendo = input(false);
  /** Mapa pequeño y fijo del resultado; solo cuenta en celular. */
  readonly compacto = input(false);
  readonly grande = input(false);
  readonly marcado = output<Coordenada>();
  readonly ampliar = output<void>();
  readonly cerrar = output<void>();

  protected readonly fondos = FONDOS;
  protected readonly grupos = (['Ahora', 'Cómo es el terreno'] as const).map((nombre) => ({
    nombre,
    capas: CAPAS.filter((c) => c.grupo === nombre),
  }));
  protected readonly abierto = signal(false);
  protected readonly fondo = signal<IdFondo>('calles');
  protected readonly activas = signal<ReadonlySet<string>>(new Set());
  protected readonly fallidas = signal<ReadonlySet<string>>(new Set());
  protected readonly zoom = signal(0);

  private readonly botonCerrar = viewChild<ElementRef<HTMLElement>>('cerrarMapa');
  private readonly pintadas = new Map<string, L.Layer>();
  private capaFondo?: L.Layer;

  private readonly contenedor = viewChild.required<ElementRef<HTMLElement>>('contenedor');
  private readonly dibujo = L.layerGroup();
  private mapa?: L.Map;
  private observador?: ResizeObserver;

  constructor() {
    afterNextRender(() => {
      this.mapa = L.map(this.contenedor().nativeElement, { minZoom: 4 }).fitBounds(PERU);
      this.mapa.on('zoomend', () => this.zoom.set(this.mapa!.getZoom()));
      this.zoom.set(this.mapa.getZoom());
      this.pintarFondo(this.fondo());
      this.pintarCapas(this.activas());
      this.dibujo.addTo(this.mapa);
      this.mapa.on('popupopen', (e) => {
        if (this.eligiendo()) e.popup.close();
      });
      this.mapa.on('click', (e) => {
        const zoom = this.mapa!.getZoom();
        if (zoom < ZOOM_PARA_MARCAR) {
          this.mapa!.setView(e.latlng, Math.min(zoom + 3, ZOOM_PARA_MARCAR));
          return;
        }
        const { lat, lng } = e.latlng.wrap();
        this.marcado.emit({ lat, lon: lng });
      });
      this.dibujar(this.punto(), this.vertices(), this.limite());
      this.ajustarZoom(this.dibujando());
      this.observador = new ResizeObserver(() => this.reajustar());
      this.observador.observe(this.contenedor().nativeElement);
    });
    effect(() => this.dibujar(this.punto(), this.vertices(), this.limite()));
    effect(() => this.ajustarZoom(this.dibujando()));
    effect(() => this.pintarFondo(this.fondo()));
    effect(() => this.pintarCapas(this.activas()));
    // Al cerrar el mapa grande, el foco vuelve a donde estaba.
    let origen: HTMLElement | null = null;
    effect(() => {
      if (this.grande()) {
        origen = document.activeElement as HTMLElement;
        setTimeout(() => this.botonCerrar()?.nativeElement.focus());
      } else if (origen) {
        const destino = origen;
        origen = null;
        setTimeout(() => destino.focus());
      }
    });
  }

  ngOnDestroy(): void {
    this.observador?.disconnect();
    this.mapa?.remove();
  }

  protected alternar(id: string): void {
    this.marcarFalla(id, false);
    this.activas.update((a) => {
      const nuevas = new Set(a);
      if (!nuevas.delete(id)) nuevas.add(id);
      return nuevas;
    });
  }

  private marcarFalla(id: string, falla: boolean): void {
    if (untracked(this.fallidas).has(id) === falla) return;
    this.fallidas.update((f) => (falla ? new Set([...f, id]) : new Set([...f].filter((x) => x !== id))));
  }

  private pintarFondo(id: IdFondo): void {
    if (!this.mapa) return;
    this.capaFondo?.remove();
    this.capaFondo = FONDOS.find((f) => f.id === id)!.crear().addTo(this.mapa);
  }

  private pintarCapas(activas: ReadonlySet<string>): void {
    if (!this.mapa) return;
    for (const c of CAPAS) {
      const pintada = this.pintadas.get(c.id);
      if (activas.has(c.id) && !pintada) {
        this.pintadas.set(c.id, c.crear(() => this.marcarFalla(c.id, true)).addTo(this.mapa));
      } else if (!activas.has(c.id) && pintada) {
        pintada.remove();
        this.pintadas.delete(c.id);
      }
    }
  }

  /** El mapa cambia de tamaño, o aparece, según la pantalla. */
  private reajustar(): void {
    const mapa = this.mapa;
    if (!mapa) return;
    mapa.invalidateSize({ animate: false });

    const punto = this.punto();
    const zona = this.vertices();
    const limite = this.limite();
    if (limite) {
      mapa.fitBounds(L.polygon(latLng(limite)).getBounds(), { padding: [24, 24], animate: false });
    } else if (punto) {
      mapa.setView([punto.lat, punto.lon], mapa.getZoom(), { animate: false });
    } else if (zona.length > 2 && !this.dibujando()) {
      mapa.fitBounds(zona.map((v): L.LatLngTuple => [v.lat, v.lon]), { padding: [24, 24], animate: false });
    } else if (!zona.length && mapa.getZoom() < ZOOM_PERU) {
      // El primer encuadre se calculó con el mapa oculto o sin su tamaño final.
      mapa.fitBounds(PERU, { animate: false });
    }
  }

  private ajustarZoom(dibujando: boolean): void {
    if (dibujando) this.mapa?.doubleClickZoom.disable();
    else this.mapa?.doubleClickZoom.enable();
  }

  private dibujar(p: Punto | null, vertices: readonly Coordenada[], limite: LimiteDistrito | null): void {
    if (!this.mapa) return;
    this.dibujo.clearLayers();
    if (limite) {
      const forma = L.polygon(latLng(limite), { color: '#0b4a5e', weight: 3, fillOpacity: 0.1, interactive: false }).addTo(this.dibujo);
      this.mapa.fitBounds(forma.getBounds(), { padding: [24, 24] });
    }
    if (vertices.length) this.dibujarZona(vertices);
    if (!p) return;
    const centro: L.LatLngTuple = [p.lat, p.lon];
    if (p.precisionMetros) L.circle(centro, { radius: p.precisionMetros, weight: 1, color: '#0b4a5e', interactive: false }).addTo(this.dibujo);
    L.marker(centro, { icon: PIN, interactive: false, keyboard: false }).addTo(this.dibujo);
    this.mapa.setView(centro, Math.max(this.mapa.getZoom(), p.acercar ? 14 : 0));
  }

  private dibujarZona(vertices: readonly Coordenada[]): void {
    const puntos = vertices.map((v): L.LatLngTuple => [v.lat, v.lon]);
    // Una esquina escrita puede quedar fuera de la vista.
    if (!this.mapa!.getBounds().contains(puntos.at(-1)!)) this.mapa!.fitBounds(puntos, { maxZoom: 15, padding: [30, 30] });
    // interactive: false deja pasar los toques al mapa, también dentro de la zona.
    const estilo = { color: '#0b4a5e', weight: 3, interactive: false };
    if (puntos.length > 2) L.polygon(puntos, { ...estilo, fillOpacity: 0.15 }).addTo(this.dibujo);
    else if (puntos.length === 2) L.polyline(puntos, estilo).addTo(this.dibujo);
    for (const c of puntos) {
      L.circleMarker(c, { ...estilo, radius: 6, fillColor: '#fff', fillOpacity: 1 }).addTo(this.dibujo);
    }
  }
}
