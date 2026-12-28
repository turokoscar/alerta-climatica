import { Component, DestroyRef, inject, signal } from '@angular/core';
import { Subscription } from 'rxjs';
import { ConsultaApi, mensajeError } from '../core/consulta-api';
import { ConsultaRespuesta, Punto } from '../core/consulta.models';
import { Ubicacion } from '../core/ubicacion';
import { Mapa } from './mapa';
import { Resultado } from './resultado';

@Component({
  selector: 'app-consulta-page',
  imports: [Mapa, Resultado],
  templateUrl: './consulta-page.html',
})
export class ConsultaPage {
  private readonly api = inject(ConsultaApi);
  private readonly ubicacion = inject(Ubicacion);
  private enCurso?: Subscription;
  private turno = 0;

  protected readonly punto = signal<Punto | null>(null);
  protected readonly respuesta = signal<ConsultaRespuesta | null>(null);
  protected readonly error = signal('');
  protected readonly cargando = signal(false);

  constructor() {
    inject(DestroyRef).onDestroy(() => this.enCurso?.unsubscribe());
  }

  protected async usarGps(): Promise<void> {
    const turno = this.reiniciar();
    this.punto.set(null);
    try {
      const p = await this.ubicacion.obtener();
      if (turno === this.turno) this.consultar(p);
    } catch (e) {
      if (turno === this.turno) this.fallar((e as Error).message);
    }
  }

  protected consultar(p: Punto): void {
    this.reiniciar();
    this.punto.set(p);
    this.enCurso = this.api.consultarPunto(p).subscribe({
      next: (r) => {
        this.respuesta.set(r);
        this.cargando.set(false);
      },
      error: (e) => this.fallar(mensajeError(e)),
    });
  }

  /** Borra el resultado anterior para que nunca se vea junto a otro lugar. */
  private reiniciar(): number {
    this.enCurso?.unsubscribe();
    this.respuesta.set(null);
    this.error.set('');
    this.cargando.set(true);
    return ++this.turno;
  }

  private fallar(mensaje: string): void {
    this.error.set(mensaje);
    this.cargando.set(false);
  }
}
