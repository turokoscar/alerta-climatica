import { Component, inject, input } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { catchError, of, startWith, switchMap } from 'rxjs';
import { ConsultaApi } from '../core/consulta-api';
import { Geometria, Rios } from '../core/consulta.models';
import { Peligro } from './iconos';
import { distancia, nombrePropio } from './lenguaje';
import { COLORES, Nivel } from './resumen';

const PALABRA: Record<Nivel, string> = { 2: 'moderado', 3: 'fuerte', 4: 'extremo' };

/**
 * Avisos de crecida cerca del lugar. Van en su propia tarjeta y no en la cabecera: SENAMHI los emite por estación
 * y no dibuja la zona que se inundaría, así que solo se sabe que el río está cerca.
 */
@Component({
  selector: 'app-rios',
  imports: [Peligro],
  host: { class: 'block' },
  template: `
    @if (rios(); as r) {
      @for (a of r.avisos; track $index) {
        <section class="mt-4 rounded-3xl p-3.5" [style.background-color]="colores[nivel(a.nivel)].fondo" [style.color]="colores[nivel(a.nivel)].texto">
          <div class="flex items-center gap-3.5">
            <span class="ficha h-16 w-16 bg-white text-[#7a3600] [--apoyo:#2a7fb8]"><app-peligro class="h-11 w-11" tipo="rio" /></span>
            <div>
              <h3 class="text-xl leading-tight font-bold">Río {{ nombre(a.rio) }}: peligro {{ palabra[nivel(a.nivel)] }}</h3>
              <p class="leading-snug">
                @if (a.poblado && a.poblado.distanciaMetros < a.estacion.distanciaMetros) {
                  Puede afectar a {{ nombre(a.poblado.nombre) }}, {{ distancia(a.poblado.distanciaMetros) }}.
                } @else {
                  Estación {{ nombre(a.estacion.nombre) }}, {{ distancia(a.estacion.distanciaMetros) }}.
                }
              </p>
            </div>
          </div>
          <p class="mt-2.5 leading-snug"><strong>No te acerques al río.</strong> Aviso hasta el {{ momento(a.fin) }}.@if (a.medidoEn) { Medido el {{ momento(a.medidoEn) }}.}</p>
        </section>
      }
      @if (r.avisos.length) {
        <p class="mt-2 text-sm text-suave">Avisos de ríos de SENAMHI a menos de {{ r.radioKm }} km. No dicen si tu lugar puede inundarse.</p>
      } @else {
        <p class="mt-4 flex items-center gap-3.5 text-lg leading-snug">
          <span class="ficha h-14 w-14 bg-[#e6f1f4] text-[#4e7f91] [--apoyo:#8fb6c4]"><app-peligro class="h-10 w-10" tipo="rio" /></span>
          <span><strong>Ríos: sin aviso a menos de {{ r.radioKm }} km.</strong> SENAMHI no mide todos los ríos.</span>
        </p>
      }
    } @else if (rios() === null) {
      <p class="mt-4 flex items-center gap-3.5 text-lg leading-snug" role="status">
        <span class="ficha h-14 w-14 bg-[#e6f1f4] text-[#4e7f91] [--apoyo:#8fb6c4]"><app-peligro class="h-10 w-10" tipo="rio" /></span>
        <span><strong>Ríos: no pudimos comprobar si hay aviso.</strong> No significa que no haya peligro.</span>
      </p>
    }
  `,
})
export class RiosTarjeta {
  private readonly api = inject(ConsultaApi);
  readonly geometria = input.required<Geometria>();
  readonly precisionMetros = input<number | null>(null);

  protected readonly colores = COLORES;
  protected readonly palabra = PALABRA;
  protected readonly nombre = nombrePropio;
  protected readonly distancia = distancia;

  /** `undefined` mientras se espera y `null` si falló. */
  protected readonly rios = toSignal<Rios | null | undefined>(
    toObservable(this.geometria).pipe(
      switchMap((g) =>
        this.api.rios(g, this.precisionMetros()).pipe(
          catchError(() => of(null)),
          startWith(undefined),
        ),
      ),
    ),
  );

  protected nivel(codigo: number): Nivel {
    return codigo as Nivel;
  }

  protected momento(iso: string): string {
    const partes = (o: Intl.DateTimeFormatOptions) => new Intl.DateTimeFormat('es', { ...o, timeZone: 'America/Lima' }).format(new Date(iso));
    return `${partes({ day: 'numeric', month: 'long' })}, ${partes({ hour: '2-digit', minute: '2-digit', hourCycle: 'h23' })}`;
  }
}
