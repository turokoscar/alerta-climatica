import { Component, computed, inject, input } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { NgTemplateOutlet } from '@angular/common';
import { catchError, of, startWith, switchMap } from 'rxjs';
import { ConsultaApi } from '../core/consulta-api';
import { Geometria, Paso, Vias } from '../core/consulta.models';
import { Icono, Peligro } from './iconos';
import { distancia, emergenciaSencilla, nombrePropio } from './lenguaje';

const VISIBLES = 3;

export const PASO: Record<Paso, string> = {
  interrumpido: 'No hay paso',
  restringido: 'Paso restringido',
  por_confirmar: 'Paso por confirmar',
};

/** Daños en carreteras nacionales. Se pide aparte: su demora o su falla nunca afecta a los avisos. */
@Component({
  selector: 'app-vias',
  imports: [Icono, NgTemplateOutlet, Peligro],
  host: { class: 'mt-6 block' },
  template: `
    <h3 class="text-xl font-bold">Carreteras afectadas cerca</h3>
    @if (vias(); as v) {
      @if (v.desactualizado) {
        <p class="mt-1 text-sm font-bold">Provías Nacional no respondió; datos de las {{ hora() }}.</p>
      }
      @if (v.emergencias.length) {
        <ul class="mt-3 space-y-3.5">
          @for (e of v.emergencias.slice(0, visibles); track $index) {
            <ng-container [ngTemplateOutlet]="via" [ngTemplateOutletContext]="{ $implicit: e }" />
          }
        </ul>
        @if (v.emergencias.length > visibles) {
          <details class="mt-3">
            <summary class="cursor-pointer py-2 font-bold text-marca">Ver {{ v.emergencias.length - visibles }} más</summary>
            <ul class="mt-2 space-y-3.5">
              @for (e of v.emergencias.slice(visibles); track $index) {
                <ng-container [ngTemplateOutlet]="via" [ngTemplateOutletContext]="{ $implicit: e }" />
              }
            </ul>
          </details>
        }
      } @else {
        <p class="mt-2 leading-snug">No hay daños reportados a menos de {{ v.radioKm }} km. No significa que todas las vías estén libres.</p>
      }
      <p class="mt-3 text-sm leading-snug text-suave">
        Solo carreteras nacionales, no calles ni caminos locales. Distancia en línea recta. Fuente:
        <a class="underline" href="https://wsgcv.proviasnac.gob.pe/emergenciavial" target="_blank" rel="noopener">Provías Nacional</a>, {{ hora() }}.
      </p>
    } @else if (vias() === null) {
      <p class="mt-2 leading-snug" role="status">No pudimos consultar las carreteras. No significa que estén libres.</p>
    } @else {
      <p class="mt-2" role="status">Buscando carreteras afectadas…</p>
    }

    <ng-template #via let-e>
      <li class="flex items-center gap-3.5">
        <span class="ficha h-14 w-14 bg-[#e8eaed] text-[#2b3238] [--apoyo:#f5a800]"><app-peligro class="h-10 w-10" tipo="via" /></span>
        <div class="min-w-0 flex-1 leading-snug">
          <strong class="text-lg leading-tight">{{ sencilla(e.tipo) }}</strong>
          <span class="block">{{ e.sector ? nombre(e.sector) + ', c' : 'C' }}arretera {{ e.ruta }}</span>
          <span class="mt-1 flex flex-wrap items-center gap-x-2">
            <span
              class="flex items-center gap-1 rounded-full border-2 border-[#1b1f23] px-2 text-sm font-bold"
              [class]="e.paso === 'interrumpido' ? 'bg-[#1b1f23] text-white' : ''"
            >
              @if (e.paso === 'interrumpido') {
                <app-icono class="h-4 w-4" tipo="nocruzar" />
              }
              {{ paso[$any(e.paso)] }}
            </span>
            @if (e.fecha) {
              <span class="text-sm text-suave">desde el {{ dia(e.fecha) }}</span>
            }
          </span>
        </div>
        <strong class="shrink-0 text-lg">{{ distancia(e.distanciaMetros) }}</strong>
      </li>
    </ng-template>
  `,
})
export class ViasTarjeta {
  private readonly api = inject(ConsultaApi);
  readonly geometria = input.required<Geometria>();

  protected readonly visibles = VISIBLES;
  protected readonly paso: Record<string, string> = PASO;
  protected readonly sencilla = emergenciaSencilla;
  protected readonly nombre = nombrePropio;
  protected readonly distancia = distancia;

  /** `undefined` mientras se espera y `null` si falló. */
  protected readonly vias = toSignal(
    toObservable(this.geometria).pipe(
      switchMap((g) =>
        this.api.vias(g).pipe(
          catchError(() => of(null)),
          startWith(undefined),
        ),
      ),
    ),
  );

  protected readonly hora = computed(() =>
    new Intl.DateTimeFormat('es', { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit', hourCycle: 'h23', timeZone: 'America/Lima' }).format(
      new Date((this.vias() as Vias).obtenidoEn),
    ),
  );

  protected dia(iso: string): string {
    const [anio, mes, dia] = iso.split('-').map(Number);
    const conAnio = anio !== new Date().getFullYear();
    return new Intl.DateTimeFormat('es', { day: 'numeric', month: 'long', ...(conAnio && { year: 'numeric' }), timeZone: 'UTC' }).format(
      new Date(Date.UTC(anio, mes - 1, dia)),
    );
  }
}
