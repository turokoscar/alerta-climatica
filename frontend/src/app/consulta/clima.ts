import { Component, computed, inject, input } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { catchError, of, startWith, switchMap } from 'rxjs';
import { ConsultaApi } from '../core/consulta-api';
import { Cielo, Clima, Geometria } from '../core/consulta.models';
import { Icono } from './iconos';

const PALABRAS: Record<Cielo, string> = {
  despejado: 'Cielo despejado',
  parcial: 'Nublado con algo de sol',
  nublado: 'Nublado',
  niebla: 'Neblina',
  llovizna: 'Llovizna',
  lluvia: 'Lluvia',
  nieve: 'Nieve',
  tormenta: 'Tormenta con rayos',
};

@Component({
  selector: 'app-cielo',
  host: { class: 'block shrink-0', 'aria-hidden': 'true' },
  template: `<svg viewBox="0 0 48 48" fill="none" stroke-width="4" stroke-linecap="round" class="h-full w-full">
    @if (cielo() === 'despejado') {
      @if (noche()) {
        <svg:path d="M29 8a16 16 0 1 0 11 24A17 17 0 0 1 29 8Z" fill="#4e6f9c" />
      } @else {
        <svg:circle cx="24" cy="24" r="10" fill="#f5a800" />
        <svg:path d="M24 4v4M24 40v4M4 24h4M40 24h4M10 10l3 3M35 35l3 3M38 10l-3 3M13 35l-3 3" stroke="#f5a800" />
      }
    } @else {
      @if (cielo() === 'parcial') {
        <svg:circle cx="17" cy="16" r="9" [attr.fill]="noche() ? '#4e6f9c' : '#f5a800'" />
      }
      <svg:path d="M14 34a8 8 0 0 1 .8-16A11 11 0 0 1 36 20.5 7 7 0 0 1 35.5 34Z" fill="#6f93a1" />
      @switch (cielo()) {
        @case ('niebla') {
          <svg:path d="M10 40h28" stroke="#6f93a1" />
        }
        @case ('llovizna') {
          <svg:path d="M19 39l-1 3M32 39l-1 3" stroke="#1c7fa6" />
        }
        @case ('lluvia') {
          <svg:path d="M17 38l-2 6M26 38l-2 6M35 38l-2 6" stroke="#1c7fa6" />
        }
        @case ('nieve') {
          <svg:path d="M15 41v.1M25 41v.1M35 41v.1" stroke="#1c7fa6" stroke-width="6" />
        }
        @case ('tormenta') {
          <svg:path d="M27 27l-8 11h6l-3 9 10-12h-6l4-8Z" fill="#f5a800" />
        }
      }
    }
  </svg>`,
})
export class DibujoCielo {
  readonly cielo = input.required<Cielo>();
  readonly noche = input(false);
}

/** Pronóstico del día. Se pide aparte: su demora o su falla nunca afecta a los avisos. */
@Component({
  selector: 'app-clima',
  imports: [DibujoCielo, Icono],
  host: { class: 'mt-6 block rounded-3xl bg-[#e6f1f4] p-4' },
  template: `
    <h3 class="text-xl font-bold">{{ respaldo() ? 'Lluvia prevista para hoy' : 'El clima hoy' }}</h3>
    @if (respaldo()) {
      <p class="mt-1.5 text-lg leading-snug">
        <strong>Es un pronóstico, no un aviso oficial.</strong> Lo mostramos porque falta un aviso de SENAMHI. No indica si habrá huaicos.
      </p>
      <a class="boton-borde mt-3 w-full text-marca" href="https://www.senamhi.gob.pe/?p=aviso-meteorologico" target="_blank" rel="noopener">Ver avisos en SENAMHI</a>
    }
    @if (clima(); as c) {
      <div class="mt-3 flex items-center gap-4">
        <app-cielo class="h-17 w-17" [cielo]="c.cielo" />
        <dl class="flex gap-5 leading-none">
          <div class="flex flex-col-reverse gap-1.5">
            <dt class="text-sm">Máxima</dt>
            <dd class="flex items-center gap-1 text-3xl font-bold text-[#a3341b]"><app-icono class="h-5 w-5" tipo="sube" />{{ c.maxima }}°</dd>
          </div>
          <div class="flex flex-col-reverse gap-1.5">
            <dt class="text-sm">Mínima</dt>
            <dd class="flex items-center gap-1 text-3xl font-bold text-[#14617f]"><app-icono class="h-5 w-5" tipo="baja" />{{ c.minima }}°</dd>
          </div>
        </dl>
      </div>
      <p class="mt-3 text-lg leading-snug">{{ frase() }}</p>
      <h4 class="mt-3 font-bold">Próximas horas</h4>
      <ul class="mt-1.5 flex text-center">
        @for (t of c.tramos; track t.desde) {
          <li class="flex flex-1 flex-col items-center">
            <span class="text-sm">{{ horario(t.desde, t.hasta) }}</span>
            <app-cielo class="h-10 w-10" [cielo]="t.cielo" [noche]="t.desde >= 18 || t.desde < 6" />
            <span class="sr-only">{{ palabras[t.cielo] }}</span>
            <strong class="text-lg leading-tight">{{ t.temperatura }}°</strong>
            <span class="text-sm text-[#14617f]">{{ milimetros(t.lluviaMm) }}</span>
          </li>
        }
      </ul>
      <p class="mt-3 text-sm leading-snug text-suave">
        Pronóstico aproximado de <a class="underline" href="https://open-meteo.com/" target="_blank" rel="noopener">Open-Meteo.com</a>. @if (geometria().type === 'MultiPolygon') { Calculado para un punto dentro del distrito. } Si no coincide con el aviso de SENAMHI, haz caso al aviso.
      </p>
    } @else {
      <p class="mt-2" role="status">{{ clima() === null ? 'No pudimos traer el clima.' : 'Buscando el clima…' }}</p>
    }
  `,
})
export class ClimaTarjeta {
  private readonly api = inject(ConsultaApi);
  readonly geometria = input.required<Geometria>();
  /** Verdadero si falta un aviso oficial: el pronóstico pasa a ser lo más útil, sin parecer un aviso. */
  readonly respaldo = input(false);

  protected readonly palabras = PALABRAS;
  /** `undefined` mientras se espera y `null` si falló. */
  protected readonly clima = toSignal(
    toObservable(this.geometria).pipe(
      switchMap((g) =>
        this.api.clima(g).pipe(
          catchError(() => of(null)),
          startWith(undefined),
        ),
      ),
    ),
  );

  protected readonly frase = computed(() => {
    const c = this.clima() as Clima;
    if (c.lluviaMm <= 0) return `${PALABRAS[c.cielo]}. No se espera lluvia.`;
    const cantidad = c.lluviaMm < 1 ? 'menos de 1 mm' : `cerca de ${Math.round(c.lluviaMm)} mm`;
    return `${PALABRAS[c.cielo]} en algún momento del día. Lluvia total: ${cantidad}.`;
  });

  protected milimetros(mm: number): string {
    return `${mm.toFixed(mm < 10 ? 1 : 0).replace('.', ',').replace(',0', '')} mm`;
  }

  protected horario(desde: number, hasta: number): string {
    return `${desde % 12 || 12} a ${hasta % 12 || 12} ${hasta < 12 ? 'a. m.' : 'p. m.'}`;
  }
}
