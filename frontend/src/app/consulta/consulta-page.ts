import { NgTemplateOutlet } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, ElementRef, Injector, afterNextRender, computed, inject, signal, viewChild } from '@angular/core';
import { Subscription } from 'rxjs';
import { ConsultaApi, geometriaPunto, geometriaZona, mensajeError } from '../core/consulta-api';
import { ConsultaRespuesta, Coordenada, Geometria, LimiteDistrito, Punto, Terreno } from '../core/consulta.models';
import { leerCoordenadas } from '../core/coordenadas';
import { Ubicacion } from '../core/ubicacion';
import { ElegirDistrito } from './elegir-distrito';
import { Escena } from './escena';
import { Icono, Peligro, TipoIcono, TipoPeligro } from './iconos';
import { Mapa } from './mapa';
import { Resultado } from './resultado';

/** El backend admite 200 puntos y el anillo repite el primero. */
const MAXIMO_VERTICES = 199;

type Pantalla = 'inicio' | 'elegir' | 'resultado';
type Modo = 'punto' | 'zona' | 'distrito' | 'coordenadas';

@Component({
  selector: 'app-consulta-page',
  imports: [ElegirDistrito, Escena, Icono, Mapa, NgTemplateOutlet, Peligro, Resultado],
  templateUrl: './consulta-page.html',
})
export class ConsultaPage {
  private readonly api = inject(ConsultaApi);
  private readonly ubicacion = inject(Ubicacion);
  private readonly injector = inject(Injector);
  private readonly panel = viewChild.required<ElementRef<HTMLElement>>('panel');
  private enCurso?: Subscription;
  private terrenoEnCurso?: Subscription;
  private turno = 0;

  protected readonly opciones: readonly { modo: Modo; icono: TipoIcono; texto: string }[] = [
    { modo: 'distrito', icono: 'lista', texto: 'Elegir distrito' },
    { modo: 'punto', icono: 'pin', texto: 'Tocar el mapa' },
    { modo: 'zona', icono: 'zona', texto: 'Dibujar una zona' },
    { modo: 'coordenadas', icono: 'coord', texto: 'Escribir coordenadas' },
  ];
  protected readonly peligros: readonly { icono: TipoPeligro; texto: string }[] = [
    { icono: 'lluvia', texto: 'Lluvia' },
    { icono: 'huaico', texto: 'Huaico' },
    { icono: 'derrumbe', texto: 'Derrumbe' },
    { icono: 'rio', texto: 'Desborde' },
  ];

  protected readonly pantalla = signal<Pantalla>('inicio');
  protected readonly modo = signal<Modo>('punto');
  protected readonly punto = signal<Punto | null>(null);
  protected readonly vertices = signal<readonly Coordenada[]>([]);
  /** Lo último que se consultó. */
  protected readonly geometria = signal<Geometria | null>(null);
  /** Avisos del lugar. */
  protected readonly respuesta = signal<ConsultaRespuesta | null>(null);
  protected readonly terreno = signal<Terreno>('cargando');
  protected readonly error = signal('');
  /** Falso si repetir la misma consulta daría el mismo error. */
  protected readonly reintentable = signal(true);
  protected readonly errorCoordenadas = signal('');
  protected readonly cargando = signal(false);

  /** En celular, el mapa del resultado abierto a pantalla completa. */
  protected readonly mapaGrande = signal(false);

  /** Límite del distrito consultado, para el mapa. */
  protected readonly limite = computed(() => {
    const g = this.geometria();
    return g?.type === 'MultiPolygon' ? g : null;
  });
  protected readonly dibujando = computed(() => this.modo() === 'zona' && this.pantalla() === 'elegir');
  protected readonly instruccion = computed(() => {
    const faltan = 3 - this.vertices().length;
    if (faltan === 3) return 'Toca el mapa para acercarte y luego marca las esquinas.';
    if (faltan > 0) return `Marca ${faltan} ${faltan === 1 ? 'esquina' : 'esquinas'} más.`;
    return 'Marca más esquinas o consulta la zona.';
  });
  protected readonly lugar = computed(() => {
    const zona = this.modo() === 'zona';
    const distrito = this.modo() === 'distrito';
    const precision = this.punto()?.precisionMetros;
    // Sin punto todavía: se está esperando al GPS.
    const gps = !zona && !distrito && (!this.punto() || !!precision);
    const origen = zona ? 'Zona dibujada' : distrito ? 'Distrito elegido' : gps ? 'Tu ubicación' : 'Lugar marcado';
    const margen = precision ? `margen de ${Math.round(precision)} m` : '';

    const l = this.respuesta()?.lugar;
    if (!l) return { nombre: origen, detalle: margen && `Con un ${margen}` };
    const region = l.provincia === l.departamento ? l.departamento : `${l.provincia}, ${l.departamento}`;
    return {
      nombre: l.otros ? `${l.distrito} y otros` : l.distrito,
      detalle: [region, gps && 'tu ubicación', margen].filter(Boolean).join(' · '),
    };
  });

  constructor() {
    // El botón "atrás" del celular vuelve al inicio en vez de salir de la página.
    const alVolver = () => (this.mapaGrande() ? this.mapaGrande.set(false) : this.mostrarInicio());
    window.addEventListener('popstate', alVolver);
    inject(DestroyRef).onDestroy(() => {
      window.removeEventListener('popstate', alVolver);
      this.cancelar();
    });
  }

  protected elegir(modo: Modo): void {
    this.limpiar();
    this.modo.set(modo);
    this.irA('elegir');
  }

  protected abrirMapa(): void {
    history.pushState(null, '');
    this.mapaGrande.set(true);
  }

  protected volver(): void {
    history.back();
  }

  protected async usarGps(): Promise<void> {
    this.limpiar();
    this.modo.set('punto');
    this.irA('resultado');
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
    if (this.mapaGrande()) return; // Solo se mira; para elegir otro lugar está "Cambiar".
    if (this.dibujando()) this.agregarVertice(c);
    // Con el resultado de una zona o un distrito a la vista, un toque suelto no debe borrarlo.
    else if (!(this.modo() === 'zona' || this.limite()) || this.pantalla() === 'inicio') this.consultarPunto(c);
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
    if (this.dibujando()) {
      this.agregarVertice(c);
      campo.value = '';
      campo.focus();
    } else {
      this.consultarPunto({ ...c, acercar: true });
    }
  }

  protected deshacer(): void {
    this.vertices.update((v) => v.slice(0, -1));
    if (!this.vertices().length) this.enfocarTitulo();
  }

  protected borrarZona(): void {
    this.vertices.set([]);
    this.enfocarTitulo();
  }

  protected consultarZona(): void {
    const vertices = this.vertices();
    if (vertices.length < 3) return;
    this.irA('resultado');
    this.enviar(geometriaZona(vertices));
  }

  protected consultarDistrito(limite: LimiteDistrito): void {
    this.irA('resultado');
    this.enviar(limite);
  }

  /** Reabre la zona para corregirla, por ejemplo si sus líneas se cruzan. */
  protected corregirZona(): void {
    this.descartarResultado();
    this.irA('elegir');
  }

  protected reintentar(): void {
    const geometria = this.geometria();
    this.descartarResultado();
    if (geometria) this.enviar(geometria);
    else void this.usarGps();
    this.enfocarTitulo();
  }

  private agregarVertice(c: Coordenada): void {
    const ultimo = this.vertices().at(-1);
    const repetido = ultimo?.lat === c.lat && ultimo.lon === c.lon;
    if (!repetido && this.vertices().length < MAXIMO_VERTICES) this.vertices.update((v) => [...v, c]);
  }

  private consultarPunto(p: Punto): void {
    this.limpiar();
    this.modo.set('punto');
    this.punto.set(p);
    this.irA('resultado');
    this.enviar(geometriaPunto(p));
  }

  private enviar(geometria: Geometria): void {
    this.geometria.set(geometria);
    this.cargando.set(true);
    this.consultarTerreno();
    this.enCurso = this.api.consultar('aviso', geometria, this.precision()).subscribe({
      next: (r) => {
        this.respuesta.set(r);
        this.cargando.set(false);
      },
      error: (e: HttpErrorResponse) => {
        this.reintentable.set(e.status !== 400 && e.status !== 422);
        this.fallar(mensajeError(e));
      },
    });
  }

  /** Va a la vez que los avisos, que nunca lo esperan. */
  protected consultarTerreno(): void {
    const geometria = this.geometria();
    if (!geometria) return;
    this.terrenoEnCurso?.unsubscribe();
    this.terreno.set('cargando');
    this.terrenoEnCurso = this.api.consultar('terreno', geometria, this.precision()).subscribe({
      next: (r) => this.terreno.set(r.resultados),
      error: () => this.terreno.set('error'),
    });
  }

  protected precision(): number | null {
    return this.punto()?.precisionMetros ?? null;
  }

  private cancelar(): void {
    this.enCurso?.unsubscribe();
    this.terrenoEnCurso?.unsubscribe();
  }

  private irA(pantalla: Exclude<Pantalla, 'inicio'>): void {
    if (this.pantalla() === 'inicio') history.pushState(null, '');
    this.pantalla.set(pantalla);
    this.enfocarTitulo();
  }

  private mostrarInicio(): void {
    this.limpiar();
    this.modo.set('punto');
    this.pantalla.set('inicio');
    this.enfocarTitulo();
  }

  /** Al cambiar de pantalla, el foco va a su título: anuncia el cambio y sube la vista. */
  private enfocarTitulo(): void {
    afterNextRender(() => this.panel().nativeElement.querySelector<HTMLElement>('h1')?.focus(), {
      injector: this.injector,
    });
  }

  private limpiar(): void {
    this.descartarResultado();
    this.geometria.set(null);
    this.punto.set(null);
    this.vertices.set([]);
  }

  /** Borra el resultado anterior para que nunca se vea junto a otro lugar. */
  private descartarResultado(): void {
    this.cancelar();
    this.turno++;
    this.respuesta.set(null);
    this.error.set('');
    this.reintentable.set(true);
    this.errorCoordenadas.set('');
    this.cargando.set(false);
  }

  private fallar(mensaje: string): void {
    this.error.set(mensaje);
    this.cargando.set(false);
  }
}
