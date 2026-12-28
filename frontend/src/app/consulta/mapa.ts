import { Component, ElementRef, OnDestroy, afterNextRender, effect, input, output, viewChild } from '@angular/core';
import * as L from 'leaflet';
import { Coordenada, Punto } from '../core/consulta.models';

const CENTRO_PERU: L.LatLngTuple = [-9.2, -75];

@Component({
  selector: 'app-mapa',
  template: `<div #contenedor class="h-full w-full" role="application" aria-label="Mapa del Perú. Toca para marcar un punto."></div>`,
  host: { class: 'block' },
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

  constructor() {
    afterNextRender(() => {
      this.mapa = L.map(this.contenedor().nativeElement).setView(CENTRO_PERU, 5);
      L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
        maxZoom: 19,
        attribution: '© OpenStreetMap',
      }).addTo(this.mapa);
      this.dibujo.addTo(this.mapa);
      this.mapa.on('click', (e) => {
        const { lat, lng } = e.latlng.wrap();
        this.marcado.emit({ lat, lon: lng });
      });
      this.dibujar(this.punto(), this.vertices());
      this.ajustarZoom(this.dibujando());
    });
    effect(() => this.dibujar(this.punto(), this.vertices()));
    effect(() => this.ajustarZoom(this.dibujando()));
  }

  ngOnDestroy(): void {
    this.mapa?.remove();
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
    if (p.precisionMetros) L.circle(centro, { radius: p.precisionMetros, weight: 1, interactive: false }).addTo(this.dibujo);
    L.circleMarker(centro, { radius: 8, color: '#fff', weight: 3, fillColor: '#1d4ed8', fillOpacity: 1, interactive: false }).addTo(this.dibujo);
    this.mapa.setView(centro, Math.max(this.mapa.getZoom(), p.acercar ? 14 : 0));
  }

  private dibujarZona(vertices: readonly Coordenada[]): void {
    const puntos = vertices.map((v): L.LatLngTuple => [v.lat, v.lon]);
    // Una esquina escrita puede quedar fuera de la vista.
    if (!this.mapa!.getBounds().contains(puntos.at(-1)!)) this.mapa!.fitBounds(puntos, { maxZoom: 15, padding: [30, 30] });
    // interactive: false deja pasar los toques al mapa, también dentro de la zona.
    const estilo = { color: '#1d4ed8', weight: 3, interactive: false };
    if (puntos.length > 2) L.polygon(puntos, { ...estilo, fillOpacity: 0.15 }).addTo(this.dibujo);
    else if (puntos.length === 2) L.polyline(puntos, estilo).addTo(this.dibujo);
    for (const c of puntos) {
      L.circleMarker(c, { ...estilo, radius: 6, fillColor: '#fff', fillOpacity: 1 }).addTo(this.dibujo);
    }
  }
}
