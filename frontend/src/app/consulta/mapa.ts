import { Component, ElementRef, OnDestroy, afterNextRender, effect, input, output, viewChild } from '@angular/core';
import * as L from 'leaflet';
import { Punto } from '../core/consulta.models';

const CENTRO_PERU: L.LatLngTuple = [-9.2, -75];

@Component({
  selector: 'app-mapa',
  template: `<div #contenedor class="h-full w-full" role="application" aria-label="Mapa del Perú. Toca para marcar un punto."></div>`,
  host: { class: 'block' },
})
export class Mapa implements OnDestroy {
  readonly punto = input<Punto | null>(null);
  readonly marcado = output<Punto>();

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
      this.dibujar(this.punto());
    });
    effect(() => this.dibujar(this.punto()));
  }

  ngOnDestroy(): void {
    this.mapa?.remove();
  }

  private dibujar(p: Punto | null): void {
    if (!this.mapa) return;
    this.dibujo.clearLayers();
    if (!p) return;
    const centro: L.LatLngTuple = [p.lat, p.lon];
    if (p.precisionMetros) L.circle(centro, { radius: p.precisionMetros, weight: 1 }).addTo(this.dibujo);
    L.circleMarker(centro, { radius: 8, color: '#fff', weight: 3, fillColor: '#1d4ed8', fillOpacity: 1 }).addTo(this.dibujo);
    this.mapa.setView(centro, Math.max(this.mapa.getZoom(), p.precisionMetros ? 14 : 0));
  }
}
