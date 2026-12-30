import { Component, computed, inject, output, signal } from '@angular/core';
import { ConsultaApi, mensajeError } from '../core/consulta-api';
import { DistritoEnLista, LimiteDistrito } from '../core/consulta.models';

const orden = new Intl.Collator('es').compare;
const unicos = (nombres: string[]) => [...new Set(nombres)].sort(orden);

/** Tres listas, cada una depende de la anterior. Avisa cuando ya tiene el límite del distrito. */
@Component({
  selector: 'app-elegir-distrito',
  template: `
    @if (distritos(); as d) {
      <form class="mt-3 grid gap-3" (submit)="consultar($event)">
        <label>
          Región
          <select id="region" [class]="estilo" (change)="cambiarRegion($any($event.target).value)">
            <option value="">Elige una región</option>
            @for (r of regiones(); track r) {
              <option [value]="r">{{ r }}</option>
            }
          </select>
        </label>
        <label>
          Provincia
          <select id="provincia" [class]="estilo" [disabled]="!region()" (change)="cambiarProvincia($any($event.target).value)">
            <option value="">Elige una provincia</option>
            @for (p of provincias(); track region() + p) {
              <option [value]="p">{{ p }}</option>
            }
          </select>
        </label>
        <label>
          Distrito
          <select id="distrito" [class]="estilo" [disabled]="!provincia()" (change)="ubigeo.set($any($event.target).value)">
            <option value="">Elige un distrito</option>
            @for (x of deProvincia(); track x.ubigeo) {
              <option [value]="x.ubigeo">{{ x.nombre }}</option>
            }
          </select>
        </label>
        <button type="submit" class="boton mt-1 w-full text-lg disabled:cursor-default disabled:opacity-50" [disabled]="!ubigeo() || buscando()">
          {{ buscando() ? 'Buscando…' : 'Consultar distrito' }}
        </button>
      </form>
    } @else if (!error()) {
      <p class="mt-3" role="status">Cargando la lista…</p>
    }
    <p role="alert" class="mt-2 font-bold text-[#b3121d]">{{ error() }}</p>
    @if (error() && !distritos()) {
      <button type="button" class="boton-borde mt-2 w-full text-marca" (click)="cargar()">Volver a intentar</button>
    }
  `,
})
export class ElegirDistrito {
  private readonly api = inject(ConsultaApi);
  readonly elegido = output<LimiteDistrito>();

  protected readonly estilo =
    'mt-1 block min-h-13 w-full rounded-2xl border-2 border-suave bg-white px-3 text-lg font-bold disabled:opacity-50';
  protected readonly distritos = signal<readonly DistritoEnLista[] | null>(null);
  protected readonly region = signal('');
  protected readonly provincia = signal('');
  protected readonly ubigeo = signal('');
  protected readonly buscando = signal(false);
  protected readonly error = signal('');

  protected readonly regiones = computed(() => unicos((this.distritos() ?? []).map((d) => d.departamento)));
  private readonly deRegion = computed(() => (this.distritos() ?? []).filter((d) => d.departamento === this.region()));
  protected readonly provincias = computed(() => unicos(this.deRegion().map((d) => d.provincia)));
  protected readonly deProvincia = computed(() =>
    this.deRegion()
      .filter((d) => d.provincia === this.provincia())
      .sort((a, b) => orden(a.nombre, b.nombre)),
  );

  constructor() {
    this.cargar();
  }

  protected cargar(): void {
    this.error.set('');
    this.api.distritos().subscribe({
      next: (d) => this.distritos.set(d),
      error: () => this.error.set('No pudimos cargar la lista de distritos.'),
    });
  }

  protected cambiarRegion(nombre: string): void {
    this.region.set(nombre);
    this.cambiarProvincia('');
  }

  protected cambiarProvincia(nombre: string): void {
    this.provincia.set(nombre);
    this.ubigeo.set('');
  }

  protected consultar(evento: Event): void {
    evento.preventDefault();
    if (!this.ubigeo() || this.buscando()) return;
    this.error.set('');
    this.buscando.set(true);
    this.api.limite(this.ubigeo()).subscribe({
      next: (g) => this.elegido.emit(g),
      error: (e) => {
        this.error.set(mensajeError(e));
        this.buscando.set(false);
      },
    });
  }
}
