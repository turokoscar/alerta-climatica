import { Component, computed, input } from '@angular/core';
import { Tono } from './resumen';

interface Paleta {
  fondo: string;
  medio: string;
  frente: string;
  rio: string;
  casa: string;
  techo: string;
  nube: string;
  lluvia: string;
}

type TonoEscena = Tono | 'inicio';

const PALETAS: Record<TonoEscena, Paleta> = {
  inicio: { fondo: '#4db4d3', medio: '#12789a', frente: '#0b4a5e', rio: '#edf5f8', casa: '#fff', techo: '#0b4a5e', nube: '#fff', lluvia: '' },
  4: { fondo: '#8f0d17', medio: '#6b0810', frente: '#43050a', rio: '#d9434c', casa: '#fff', techo: '#d9434c', nube: '#5a070e', lluvia: '#fff' },
  3: { fondo: '#eb7208', medio: '#c75a00', frente: '#7a3600', rio: '#ffd0a3', casa: '#fff6ec', techo: '#ffd0a3', nube: '#a84b00', lluvia: '#fff' },
  2: { fondo: '#f0be00', medio: '#cc9b00', frente: '#7d5e00', rio: '#fff3bf', casa: '#fff', techo: '#fff3bf', nube: '#a88000', lluvia: '#5e4700' },
  sin_aviso: { fondo: '#b4d0da', medio: '#8fb6c4', frente: '#4e7f91', rio: '#edf5f8', casa: '#fff', techo: '#4e7f91', nube: '#fff', lluvia: '' },
  sin_comprobar: { fondo: '#ccd1d3', medio: '#aeb6b9', frente: '#6d787c', rio: '#eef0f1', casa: '#fff', techo: '#6d787c', nube: '#f7f8f8', lluvia: '' },
};

/** Cantidad, largo, grosor y franja horizontal de las gotas: más lluvia, más peligro. */
const LLUVIA: Partial<Record<TonoEscena, [number, number, number, number, number]>> = {
  2: [12, 12, 3, 226, 320],
  3: [24, 20, 3.5, 140, 325],
  4: [40, 30, 4, 20, 380],
};

const CASAS = [
  'translate(52 168) scale(1.15)',
  'translate(98 176) scale(.95)',
  'translate(312 162) scale(1.05)',
];

/** Paisaje decorativo del aviso. El nivel siempre se dice también con texto. */
@Component({
  selector: 'app-escena',
  host: { class: 'block', 'aria-hidden': 'true' },
  template: `<svg viewBox="0 0 390 230" class="block w-full">
    <path d="M0 120C60 60 100 70 140 105S230 40 290 78s70 20 100 0V230H0Z" [attr.fill]="p().fondo" />
    <path d="M0 165C50 120 90 128 130 150S210 190 260 140s90-40 130-12V230H0Z" [attr.fill]="p().medio" />
    <path d="M0 200C80 172 150 190 210 196s120-26 180-14V230H0Z" [attr.fill]="p().frente" />
    <path d="M232 230c-6-14 24-18 18-32-5-10-30-10-24-24 4-9 22-10 26-20-14 8-46 12-44 28 2 12 22 14 18 24-5 10-34 10-36 24Z" [attr.fill]="p().rio" />
    @for (casa of casas; track casa) {
      <g [attr.transform]="casa">
        <path d="M0 0L16-13 32 0Z" [attr.fill]="p().techo" />
        <path d="M4 0h24v19H4Z" [attr.fill]="p().casa" />
        <path d="M13 8h7v11h-7Z" [attr.fill]="p().frente" />
      </g>
    }
    @for (nube of nubes(); track nube) {
      <path [attr.transform]="nube" d="M22 60a22 22 0 0 1 2-44A32 32 0 0 1 86 20a20 20 0 0 1 0 40Z" [attr.fill]="p().nube" />
    }
    @if (gotas(); as g) {
      <path class="lluvia" [attr.d]="g.d" [attr.stroke]="p().lluvia" [attr.stroke-width]="g.grosor" stroke-linecap="round" opacity=".85" />
    }
    @if (tono() === 4) {
      <path d="M290 84l-22 38h16l-10 34 34-46h-17l14-26Z" fill="#ffe14d" />
    }
  </svg>`,
  styles: `
    @keyframes cae {
      from {
        transform: translate(5px, -14px);
      }
    }
    @media (prefers-reduced-motion: no-preference) {
      .lluvia {
        animation: cae 0.5s linear infinite;
      }
    }
  `,
})
export class Escena {
  readonly tono = input.required<TonoEscena>();

  protected readonly casas = CASAS;
  protected readonly p = computed(() => PALETAS[this.tono()]);
  protected readonly nubes = computed(() => {
    const una = ['translate(222 28) scale(.95)'];
    return this.tono() === 3 || this.tono() === 4 ? [...una, 'translate(128 20) scale(.85)'] : una;
  });
  protected readonly gotas = computed(() => {
    const lluvia = LLUVIA[this.tono()];
    if (!lluvia) return null;
    const [cantidad, largo, grosor, desde, hasta] = lluvia;
    let d = '';
    for (let i = 0; i < cantidad; i++) {
      // Reparto fijo (sucesión de razón áurea): parece irregular y no cambia entre visitas.
      const x = desde + ((i * 0.618) % 1) * (hasta - desde);
      const y = 80 + ((i * 0.414) % 1) * 105;
      d += `M${x.toFixed()} ${y.toFixed()}l${(-largo * 0.35).toFixed()} ${largo}`;
    }
    return { d, grosor };
  });
}
