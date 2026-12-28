import { Component, ElementRef, OnDestroy, afterNextRender, effect, input, output, viewChild } from '@angular/core';
import * as L from 'leaflet';
import { Coordenada, Punto } from '../core/consulta.models';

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

@Component({
  selector: 'app-mapa',
  template: `<div #contenedor class="absolute inset-0" role="application" aria-label="Mapa del Perú. Toca para marcar un punto."></div>`,
  host: { class: 'relative isolate block' },
})
export class Mapa implements OnDestroy {
  readonly punto = input<Punto | null>(null);
  readonly vertices = input<readonly Coordenada[]>([]);
  /** Mientras se dibuja, dos toques seguidos no deben acercar el mapa. */
  readonly dibujando = input(false);
  readonly marcado = output<Coordenada>();

  private readonly contenedor = viewChild.required<ElementRef<HTMLElement>>('contenedor');
  private readonly dibujo = L.layerGroup();
  private mapa?: L.Map;
  private observador?: ResizeObserver;

  constructor() {
    afterNextRender(() => {
      this.mapa = L.map(this.contenedor().nativeElement, { minZoom: 4 }).fitBounds(PERU);
      L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
        maxZoom: 19,
        attribution: '© OpenStreetMap',
      }).addTo(this.mapa);
      this.dibujo.addTo(this.mapa);
      this.mapa.on('click', (e) => {
        const zoom = this.mapa!.getZoom();
        if (zoom < ZOOM_PARA_MARCAR) {
          this.mapa!.setView(e.latlng, Math.min(zoom + 3, ZOOM_PARA_MARCAR));
          return;
        }
        const { lat, lng } = e.latlng.wrap();
        this.marcado.emit({ lat, lon: lng });
      });
      this.dibujar(this.punto(), this.vertices());
      this.ajustarZoom(this.dibujando());
      this.observador = new ResizeObserver(() => this.reajustar());
      this.observador.observe(this.contenedor().nativeElement);
    });
    effect(() => this.dibujar(this.punto(), this.vertices()));
    effect(() => this.ajustarZoom(this.dibujando()));
  }

  ngOnDestroy(): void {
    this.observador?.disconnect();
    this.mapa?.remove();
  }

  /** El mapa cambia de tamaño, o aparece, según la pantalla. */
  private reajustar(): void {
    const mapa = this.mapa;
    if (!mapa) return;
    mapa.invalidateSize({ animate: false });

    const punto = this.punto();
    const zona = this.vertices();
    if (punto) {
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

  private dibujar(p: Punto | null, vertices: readonly Coordenada[]): void {
    if (!this.mapa) return;
    this.dibujo.clearLayers();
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
