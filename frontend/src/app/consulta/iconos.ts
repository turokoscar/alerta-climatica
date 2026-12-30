import { Component, input } from '@angular/core';

export type TipoPeligro = 'lluvia' | 'huaico' | 'derrumbe' | 'rocas' | 'rio' | 'orilla' | 'via' | 'zancudo' | 'botas';
export type TipoIcono = 'gps' | 'pin' | 'lista' | 'zona' | 'coord' | 'volver' | 'tel' | 'ruta' | 'capas' | 'sube' | 'baja' | 'subir' | 'nocruzar' | 'recargar' | 'info';

/** Dibujo de un peligro en dos tonos: el color del texto y `--apoyo`. Siempre acompaña a una palabra. */
@Component({
  selector: 'app-peligro',
  host: { class: 'block shrink-0', 'aria-hidden': 'true' },
  template: `<svg viewBox="0 0 48 48" fill="none" class="h-full w-full">
    @switch (tipo()) {
      @case ('lluvia') {
        <svg:path d="M13 27a8.5 8.5 0 0 1 .8-17A11.5 11.5 0 0 1 36 12.5 7.4 7.4 0 0 1 35.5 27Z" fill="currentColor"/>
        <svg:path d="M15 32l-3 8M24 32l-3 8M33 32l-3 8" stroke="var(--apoyo)" stroke-width="4" stroke-linecap="round"/>
      }
      @case ('huaico') {
        <svg:path d="M2 44V8l9-4 9 13 8 7 6 12 12 8Z" fill="currentColor"/>
        <svg:path d="M12 5c3 9 1 15 8 21s9 13 26 18H20C14 36 9 25 12 5Z" fill="var(--apoyo)"/>
        <svg:circle cx="19" cy="25" r="3" fill="currentColor"/>
        <svg:circle cx="26" cy="34" r="3.5" fill="currentColor"/>
        <svg:path d="M33 22l6-6 6 6v9H36Z" fill="currentColor"/>
      }
      @case ('derrumbe') {
        <svg:path d="M2 44V6h15l3 10-4 7 5 9-3 12Z" fill="currentColor"/>
        <svg:path d="M24 14l8-3 4 7-7 5ZM29 27l9-2 3 8-8 3ZM22 38l6-3 4 5-3 4h-7ZM36 40l6-2 3 6h-9Z" fill="var(--apoyo)"/>
      }
      @case ('rocas') {
        <svg:path d="M2 44V10L28 44Z" fill="currentColor"/>
        <svg:circle cx="20" cy="15" r="5.5" fill="var(--apoyo)"/>
        <svg:circle cx="31" cy="26" r="6" fill="var(--apoyo)"/>
        <svg:circle cx="40" cy="39" r="5" fill="var(--apoyo)"/>
        <svg:path d="M23 5l4 4M34 13l4 4" stroke="currentColor" stroke-width="3" stroke-linecap="round"/>
      }
      @case ('rio') {
        <svg:path d="M9 28V17L24 5l15 12v11Z" fill="currentColor"/>
        <svg:path d="M20 28v-8h8v8Z" fill="var(--apoyo)"/>
        <svg:path d="M3 33c5-4 9 4 14 0s9 4 14 0 9 4 14 0M3 42c5-4 9 4 14 0s9 4 14 0 9 4 14 0" stroke="var(--apoyo)" stroke-width="4" fill="none" stroke-linecap="round"/>
      }
      @case ('via') {
        <svg:path d="M17 4h14l13 40H4Z" fill="currentColor"/>
        <svg:path d="M24 7v5M24 36v6" stroke="var(--apoyo)" stroke-width="3.5" stroke-linecap="round"/>
        <svg:path d="M4 19h40v11H4Z" fill="var(--apoyo)"/>
        <svg:path d="M12 30l7-11M23 30l7-11M34 30l7-11" stroke="currentColor" stroke-width="4"/>
      }
      @case ('zancudo') {
        <svg:path d="M23 21C16 8 7 6 5 10s7 10 18 13ZM25 21C32 8 41 6 43 10s-7 10-18 13Z" fill="var(--apoyo)"/>
        <svg:path d="M20 24L9 27 6 38M20 27l-7 6-1 11M28 24l11 3 3 11M28 27l7 6 1 11M24 13V4" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round"/>
        <svg:circle cx="24" cy="16" r="4.5" fill="currentColor"/>
        <svg:ellipse cx="24" cy="30" rx="4.5" ry="11" fill="currentColor"/>
      }
      @case ('botas') {
        <svg:path d="M15 4h14v19c0 4 13 3 13 10v3H15Z" fill="currentColor"/>
        <svg:path d="M15 10h14" stroke="var(--apoyo)" stroke-width="4"/>
        <svg:path d="M3 38c5-4 9 4 14 0s9 4 14 0 9 4 14 0M3 45c5-4 9 4 14 0s9 4 14 0 9 4 14 0" stroke="var(--apoyo)" stroke-width="4" fill="none" stroke-linecap="round"/>
      }
      @case ('orilla') {
        <svg:path d="M2 26V10h27l-4 5 3 5-5 4 1 5-4 3Z" fill="currentColor"/>
        <svg:path d="M34 13l5 2-1 5-5-1ZM29 25l5 1-1 5-4-1Z" fill="currentColor"/>
        <svg:path d="M3 38c5-4 9 4 14 0s9 4 14 0 9 4 14 0" stroke="var(--apoyo)" stroke-width="4.5" fill="none" stroke-linecap="round"/>
      }
    }
  </svg>`,
})
export class Peligro {
  readonly tipo = input.required<TipoPeligro>();
}

/** Icono de línea para acciones. */
@Component({
  selector: 'app-icono',
  host: { class: 'block h-6 w-6 shrink-0', 'aria-hidden': 'true' },
  template: `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" class="h-full w-full">
    @switch (tipo()) {
      @case ('gps') {
        <svg:circle cx="12" cy="12" r="6"/>
        <svg:path d="M12 2v4M12 18v4M2 12h4M18 12h4"/>
        <svg:circle cx="12" cy="12" r="1.5" fill="currentColor"/>
      }
      @case ('pin') {
        <svg:path d="M12 21s7-6.2 7-11.5a7 7 0 0 0-14 0C5 14.8 12 21 12 21Z"/>
        <svg:circle cx="12" cy="9.5" r="2.5"/>
      }
      @case ('lista') {
        <svg:path d="M9 6h11M9 12h11M9 18h11M4 6h.01M4 12h.01M4 18h.01"/>
      }
      @case ('zona') {
        <svg:path d="M5 7l12-3 3 12-11 4Z"/>
        <svg:circle cx="5" cy="7" r="1.8" fill="currentColor"/>
        <svg:circle cx="17" cy="4" r="1.8" fill="currentColor"/>
        <svg:circle cx="20" cy="16" r="1.8" fill="currentColor"/>
        <svg:circle cx="9" cy="20" r="1.8" fill="currentColor"/>
      }
      @case ('coord') {
        <svg:circle cx="12" cy="12" r="9"/>
        <svg:path d="M3 12h18M12 3c3 3 3 15 0 18M12 3c-3 3-3 15 0 18"/>
      }
      @case ('volver') {
        <svg:path d="M15 5l-7 7 7 7"/>
      }
      @case ('tel') {
        <svg:path d="M5 3.5h4l1.5 5-2.5 2a13 13 0 0 0 5.5 5.5l2-2.5 5 1.5v4a2 2 0 0 1-2 2C10.5 21 3 13.5 3 5.5a2 2 0 0 1 2-2Z"/>
      }
      @case ('capas') {
        <svg:path d="M12 3l9 5-9 5-9-5ZM3 12.5l9 5 9-5M3 17l9 5 9-5"/>
      }
      @case ('ruta') {
        <svg:path d="M12 3H6a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h6M9 12h12M16.5 7.5L21 12l-4.5 4.5"/>
      }
      @case ('sube') {
        <svg:path d="M12 20V5M6 11l6-6 6 6"/>
      }
      @case ('baja') {
        <svg:path d="M12 4v15M6 13l6 6 6-6"/>
      }
      @case ('subir') {
        <svg:path d="M2 20L9 9l4 6 3-4 6 9Z"/>
        <svg:path d="M17 8V2.5M14.5 5L17 2.5 19.5 5"/>
      }
      @case ('nocruzar') {
        <svg:circle cx="12" cy="12" r="9"/>
        <svg:path d="M5.7 5.7l12.6 12.6M7 14c1.7-1.3 3 1 5 0"/>
      }
      @case ('recargar') {
        <svg:path d="M20 11a8 8 0 1 0-2 6.5M20 5v6h-6"/>
      }
      @case ('info') {
        <svg:circle cx="12" cy="12" r="9"/>
        <svg:path d="M12 11v5.5M12 7.5v.1"/>
      }
    }
  </svg>`,
})
export class Icono {
  readonly tipo = input.required<TipoIcono>();
}
