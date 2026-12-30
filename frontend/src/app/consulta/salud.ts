import { Component, inject, input } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { catchError, of, startWith, switchMap } from 'rxjs';
import { ConsultaApi } from '../core/consulta-api';
import { Enfermedad, Geometria, Salud } from '../core/consulta.models';
import { Peligro, TipoPeligro } from './iconos';

/** Consejos del Ministerio de Salud; al cambiarlos, contrastar con el enlace de la tarjeta. */
const FICHAS: Record<Enfermedad['enfermedad'], { nombre: string; icono: TipoPeligro; consejo: string }> = {
  dengue: { nombre: 'Dengue', icono: 'zancudo', consejo: 'Tapa los recipientes con agua y bota lo que pueda juntarla: ahí se cría el zancudo.' },
  leptospirosis: { nombre: 'Leptospirosis', icono: 'botas', consejo: 'Evita el agua estancada y el barro. Si tienes que entrar, usa botas de jebe.' },
};

/** Casos reportados. Son datos, no un aviso: no usan los colores de peligro ni dicen si hay un brote. */
@Component({
  selector: 'app-salud',
  imports: [Peligro],
  host: { class: 'mt-6 block' },
  template: `
    <h3 class="text-xl font-bold">Dengue y leptospirosis</h3>
    @if (salud(); as s) {
      <ul class="mt-3 space-y-4">
        @for (e of s.enfermedades; track e.enfermedad) {
          @let f = fichas[e.enfermedad];
          <li class="flex gap-3.5">
            <span class="ficha h-14 w-14 bg-[#e6f1f4] text-marca [--apoyo:#1c9bc4]"><app-peligro class="h-10 w-10" [tipo]="f.icono" /></span>
            <div class="leading-snug">
              <strong class="block text-lg leading-tight">
                {{ f.nombre }}:
                @if (e.casosDistrito === null) {
                  sin casos en el reporte
                } @else {
                  {{ casos(e.casosDistrito) }} en {{ e.anio }}
                }
              </strong>
              <span class="block">En el distrito de {{ s.lugar.distrito }}. En toda la región {{ s.lugar.departamento }}, {{ casos(e.casosRecientes) }} {{ e.semanas === 1 ? 'en la última semana' : 'en las últimas ' + e.semanas + ' semanas' }}.</span>
              <span class="mt-1 block">{{ f.consejo }}</span>
            </div>
          </li>
        }
      </ul>
      <p class="mt-3 leading-snug"><strong>¿Tienes fiebre?</strong> No te automediques y ve al centro de salud. Orientación gratuita: <a class="font-bold text-marca underline" href="tel:113">Línea 113</a>.</p>
      <p class="mt-2 text-sm leading-snug text-suave">
        Casos confirmados y probables hasta el {{ fecha(s.enfermedades[0].corte) }}; los más recientes pueden faltar.
        @if (s.lugar.otros) { Tu zona toca más distritos. }
        Fuente: <a class="underline" href="https://app7.dge.gob.pe/maps2/shiny_sala_diaria_web/" target="_blank" rel="noopener">CDC, Ministerio de Salud</a>.
        <a class="underline" href="https://www.gob.pe/institucion/minsa/noticias/1431099-paso-a-paso-ministerio-de-salud-brinda-recomendaciones-como-actuar-para-protegernos-del-dengue-y-la-leptospirosis" target="_blank" rel="noopener">Más consejos</a>.
      </p>
    } @else if (salud() === null) {
      <p class="mt-2 leading-snug" role="status">No pudimos consultar los casos. No significa que no haya.</p>
    } @else {
      <p class="mt-2" role="status">Buscando casos reportados…</p>
    }
  `,
})
export class SaludTarjeta {
  private readonly api = inject(ConsultaApi);
  readonly geometria = input.required<Geometria>();

  protected readonly fichas = FICHAS;

  /** `undefined` mientras se espera y `null` si falló. */
  protected readonly salud = toSignal<Salud | null | undefined>(
    toObservable(this.geometria).pipe(
      switchMap((g) =>
        this.api.salud(g).pipe(
          catchError(() => of(null)),
          startWith(undefined),
        ),
      ),
    ),
  );

  protected casos(n: number): string {
    return n === 1 ? '1 caso' : `${n.toLocaleString('es-PE', { useGrouping: true }).replace(/[.,\s]/g, '\u00a0')} casos`;
  }

  protected fecha(iso: string): string {
    return new Intl.DateTimeFormat('es', { day: 'numeric', month: 'long', timeZone: 'UTC' }).format(new Date(`${iso}T00:00:00Z`));
  }
}
