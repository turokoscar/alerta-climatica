import { Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, inject, signal, viewChild } from '@angular/core';
import { Observable, Subscription } from 'rxjs';
import { ConsultaApi, mensajeError } from '../core/consulta-api';
import { ConsultaRespuesta, Coordenada, Punto } from '../core/consulta.models';
import { leerCoordenadas } from '../core/coordenadas';
import { Ubicacion } from '../core/ubicacion';
import { Mapa } from './mapa';
import { Resultado } from './resultado';

/** El backend admite 200 puntos y el anillo repite el primero. */
const MAXIMO_VERTICES = 199;

@Component({
  selector: 'app-consulta-page',
  imports: [Mapa, Resultado],
  templateUrl: './consulta-page.html',
})
export class ConsultaPage {
  private readonly api = inject(ConsultaApi);
  private readonly ubicacion = inject(Ubicacion);
  private readonly injector = inject(Injector);
  private readonly panel = viewChild.required<ElementRef<HTMLElement>>('panel');
  private enCurso?: Subscription;
  private turno = 0;
  private ultima?: Observable<ConsultaRespuesta>;

  protected readonly modos = [
    { id: 'punto', texto: 'Marcar un punto' },
    { id: 'zona', texto: 'Dibujar una zona' },
  ] as const;
  protected readonly modo = signal<'punto' | 'zona'>('punto');
  protected readonly punto = signal<Punto | null>(null);
  protected readonly vertices = signal<readonly Coordenada[]>([]);
  /** La zona ya se consultó: los toques en el mapa no la modifican. */
  protected readonly cerrada = signal(false);
  protected readonly respuesta = signal<ConsultaRespuesta | null>(null);
  protected readonly error = signal('');
  protected readonly errorCoordenadas = signal('');
  protected readonly cargando = signal(false);

  protected readonly dibujando = computed(() => this.modo() === 'zona' && !this.cerrada());
  protected readonly instruccion = computed(() => {
    const faltan = 3 - this.vertices().length;
    if (faltan === 3) return 'Toca el mapa para marcar las esquinas de la zona.';
    if (faltan > 0) return `Marca ${faltan} ${faltan === 1 ? 'esquina' : 'esquinas'} más.`;
    return 'Marca más esquinas o consulta la zona.';
  });

  constructor() {
    inject(DestroyRef).onDestroy(() => this.enCurso?.unsubscribe());
  }

  protected cambiarModo(modo: 'punto' | 'zona'): void {
    this.limpiar();
    this.modo.set(modo);
  }

  protected async usarGps(): Promise<void> {
    this.cambiarModo('punto');
    this.cargando.set(true);
    const turno = this.turno;
    try {
      const p = await this.ubicacion.obtener();
      if (turno === this.turno) this.consultarPunto(p);
    } catch (e) {
      if (turno === this.turno) this.fallar((e as Error).message);
    }
  }

  protected tocarMapa(c: Coordenada): void {
    if (this.modo() === 'punto') {
      this.consultarPunto(c);
      return;
    }
    const ultimo = this.vertices().at(-1);
    const repetido = ultimo?.lat === c.lat && ultimo.lon === c.lon;
    if (this.cerrada() || repetido || this.vertices().length >= MAXIMO_VERTICES) return;
    this.vertices.update((v) => [...v, c]);
  }

  /** Alternativa al mapa para quien usa teclado o lector de pantalla. */
  protected usarCoordenadas(evento: Event, campo: HTMLInputElement): void {
    evento.preventDefault();
    let c: Coordenada;
    try {
      c = leerCoordenadas(campo.value);
    } catch (e) {
      this.errorCoordenadas.set((e as Error).message);
      campo.focus();
      return;
    }
    this.errorCoordenadas.set('');
    if (this.modo() === 'punto') {
      this.consultarPunto({ ...c, acercar: true });
    } else {
      this.tocarMapa(c);
      campo.value = '';
      campo.focus();
    }
  }

  protected deshacer(): void {
    this.vertices.update((v) => v.slice(0, -1));
    if (!this.vertices().length) this.enfocar('#instruccion');
  }

  protected consultarZona(): void {
    const vertices = this.vertices();
    if (vertices.length < 3) return;
    this.cerrada.set(true);
    this.enviar(this.api.consultarZona(vertices));
    this.enfocar('#resultado');
  }

  /** Reabre la zona para corregirla, por ejemplo si sus líneas se cruzan. */
  protected corregirZona(): void {
    this.descartarResultado();
    this.cerrada.set(false);
    this.enfocar('#instruccion');
  }

  protected borrarZona(): void {
    this.limpiar();
    this.enfocar('#instruccion');
  }

  protected reintentar(): void {
    const consulta = this.ultima;
    this.descartarResultado();
    if (consulta) this.enviar(consulta);
    this.enfocar('#resultado');
  }

  private limpiar(): void {
    this.descartarResultado();
    this.punto.set(null);
    this.vertices.set([]);
    this.cerrada.set(false);
  }

  /** El botón pulsado desaparece: sin esto, quien usa teclado volvería al inicio de la página. */
  private enfocar(selector: string): void {
    afterNextRender(
      () => this.panel().nativeElement.querySelector<HTMLElement>(selector)?.focus(),
      { injector: this.injector },
    );
  }

  private consultarPunto(p: Punto): void {
    this.limpiar();
    this.punto.set(p);
    this.enviar(this.api.consultarPunto(p));
  }

  private enviar(consulta: Observable<ConsultaRespuesta>): void {
    this.ultima = consulta;
    this.cargando.set(true);
    this.enCurso = consulta.subscribe({
      next: (r) => {
        this.respuesta.set(r);
        this.cargando.set(false);
      },
      error: (e) => this.fallar(mensajeError(e)),
    });
  }

  /** Borra el resultado anterior para que nunca se vea junto a otro lugar. */
  private descartarResultado(): void {
    this.enCurso?.unsubscribe();
    this.turno++;
    this.respuesta.set(null);
    this.error.set('');
    this.errorCoordenadas.set('');
    this.cargando.set(false);
  }

  private fallar(mensaje: string): void {
    this.error.set(mensaje);
    this.cargando.set(false);
  }
}
