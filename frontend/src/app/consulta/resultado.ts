import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, input, output } from '@angular/core';
import { ConsultaRespuesta, Geometria, ResultadoCapa, Terreno } from '../core/consulta.models';
import { ClimaTarjeta } from './clima';
import { Consejos } from './consejos';
import { Escena } from './escena';
import { Icono, Peligro, TipoIcono, TipoPeligro } from './iconos';
import { distancia, peligroSencillo } from './lenguaje';
import { COLORES, COLOR_NIVEL, Nivel, resumir } from './resumen';
import { ViasTarjeta } from './vias';

const LUGARES_VISIBLES = 3;

/** Según la lista nacional de emergencias, que puede ser antigua: fuera de ella el número se muestra con una advertencia. */
const REGIONES_SAMU = new Set([
  'Amazonas', 'Áncash', 'Ayacucho', 'Huancavelica', 'Huánuco', 'Junín', 'La Libertad', 'Lambayeque', 'Lima',
  'Loreto', 'Madre de Dios', 'Pasco', 'Piura', 'Tacna', 'Tumbes', 'Ucayali',
]);

@Component({
  selector: 'app-resultado',
  imports: [ClimaTarjeta, Consejos, Escena, Icono, NgTemplateOutlet, Peligro, ViasTarjeta],
  templateUrl: './resultado.html',
})
export class Resultado {
  readonly respuesta = input.required<ConsultaRespuesta>();
  /** Sin geometría no se muestra el clima. */
  readonly geometria = input<Geometria | null>(null);
  readonly terreno = input.required<Terreno>();
  readonly verMapa = output<void>();
  readonly reintentar = output<void>();
  readonly reintentarTerreno = output<void>();

  protected readonly colores = COLORES;
  protected readonly escala: readonly { nivel: Nivel; palabra: string }[] = [
    { nivel: 2, palabra: 'Moderado' },
    { nivel: 3, palabra: 'Fuerte' },
    { nivel: 4, palabra: 'Extremo' },
  ];

  /** Tomados de la guía oficial que enlaza `Consejos`. */
  protected readonly consejos: readonly { icono: TipoIcono; texto: string }[] = [
    { icono: 'subir', texto: 'Aléjate de ríos y quebradas. Busca un lugar alto y seguro.' },
    { icono: 'nocruzar', texto: 'No cruces ríos, quebradas ni calles con corriente.' },
    { icono: 'ruta', texto: 'Sigue las rutas de evacuación y a las autoridades. No regreses por tus cosas.' },
  ];

  protected readonly telefonos = [
    { nombre: 'Bomberos', numero: '116' },
    { nombre: 'Defensa Civil', numero: '115' },
    { nombre: 'Policía', numero: '105' },
    { nombre: 'SAMU', numero: '106' },
  ];

  protected readonly samuConfirmado = computed(() => {
    const l = this.respuesta().lugar;
    // La lista dice "Lima Región", que no incluye a la provincia de Lima.
    return !!l && !l.otros && REGIONES_SAMU.has(l.departamento) && !(l.departamento === 'Lima' && l.provincia === 'Lima');
  });

  protected readonly resumen = computed(() => resumir(this.respuesta().resultados));

  protected readonly bajada = computed(() => {
    const { tono, principal } = this.resumen();
    if (tono === 'sin_aviso')
      return 'Ni de lluvia ni de huaicos, para este lugar. Igual mantente atento: puede haber peligro.' + this.vigencia();
    if (!principal?.nivel) return 'Vuelve a intentar en unos minutos. No significa que no haya peligro.';
    const { capa, nivel } = principal;
    const zona = capa.niveles.length > 1 ? ' Es el nivel más alto dentro de la zona.' : '';
    return `${capa.vencido ? 'Último aviso' : 'Aviso'} de SENAMHI: ${COLOR_NIVEL[nivel]}.${this.vigencia()}${zona}`;
  });

  /** Hasta cuándo vale lo que dice la cabecera: si reúne dos avisos, hasta que venza el primero. */
  private vigencia(): string {
    const { principal, otros } = this.resumen();
    const primero = this.respuesta()
      .resultados.filter((r) => r.vigenteHasta && (!principal || !otros.length || r === principal.capa))
      .sort((a, b) => a.vigenteHasta!.localeCompare(b.vigenteHasta!))[0];
    if (!primero) return '';
    // Llega con la hora de Perú: se lee tal cual para no moverla.
    const hasta = primero.vigenteHasta!;
    const cuando = `las ${hasta.slice(11, 16)} del ${this.fechaLarga(hasta.slice(0, 10))}`;
    if (!primero.vencido) return ` Vigente hasta ${cuando}.`;
    const cual = principal ? 'Venció' : `El aviso de ${primero.nombre.toLowerCase()} venció`;
    return ` ${cual} a ${cuando} y aún no tenemos el siguiente.`;
  }

  /** Presente si la fuente dejó de responder y se muestra la última copia. */
  protected readonly horaAntigua = computed(() => {
    const capa = this.resumen().principal?.capa;
    return capa?.estado === 'desactualizado' && capa.obtenidoEn ? this.hora(capa.obtenidoEn) : '';
  });

  protected readonly faltaAviso = computed(() => this.resumen().otros.some((a) => !a.comprobado) || this.respuesta().resultados.some((r) => r.vencido));

  private readonly capasTerreno = computed(() => {
    const t = this.terreno();
    return typeof t === 'string' ? [] : t;
  });
  protected readonly conLugares = computed(() => this.capasTerreno().filter((r) => r.lugares.length));
  protected readonly demasTerreno = computed(() =>
    this.capasTerreno().filter((r) => !r.lugares.length && r.estado !== 'no_disponible'),
  );
  protected readonly caidas = computed(() => {
    if (this.terreno() === 'error') return 'lugares peligrosos cerca y cómo es el terreno';
    return this.capasTerreno()
      .filter((r) => r.estado === 'no_disponible')
      .map((r) => r.nombre[0].toLowerCase() + r.nombre.slice(1))
      .join('; ');
  });

  protected readonly fuentes = computed(() =>
    [...this.respuesta().resultados, ...this.capasTerreno()]
      .filter((r) => r.estado !== 'no_disponible')
      .map((r) => `${r.nombre}: ${r.fuente}${r.fechaDato ? `, ${this.fechaCorta(r.fechaDato)}` : ', fecha no informada'}`),
  );

  protected visibles(r: ResultadoCapa) {
    return r.lugares.slice(0, LUGARES_VISIBLES);
  }

  protected resto(r: ResultadoCapa) {
    return r.lugares.slice(LUGARES_VISIBLES);
  }

  protected readonly peligro = peligroSencillo;
  protected readonly distancia = distancia;

  /** Dibujo del primer peligro nombrado, que es el principal en el inventario. */
  protected iconoPeligro(oficial: string): TipoPeligro {
    const t = peligroSencillo(oficial).toLowerCase();
    if (t.startsWith('huaico')) return 'huaico';
    if (t.startsWith('caída')) return 'rocas';
    if (/^(desborde|inundación)/.test(t)) return 'rio';
    if (t.startsWith('desgaste de la orilla')) return 'orilla';
    return 'derrumbe';
  }

  protected iconoTerreno(r: ResultadoCapa): TipoPeligro {
    return r.tema === 'inundacion_fluvial' ? 'rio' : 'derrumbe';
  }

  protected textoTerreno(r: ResultadoCapa): string {
    if (r.niveles.length > 1) {
      const [menor, mayor] = [Math.min, Math.max].map((extremo) => {
        const codigo = extremo(...r.niveles.map((n) => n.codigo));
        return r.niveles.find((n) => n.codigo === codigo)!.etiqueta.toLowerCase();
      });
      return `De ${menor} a ${mayor}, según la parte de la zona`;
    }
    if (r.niveles.length) return r.niveles[0].etiqueta;
    if (r.motivo === 'sin_cruce') return 'No hay lugares registrados cerca. No significa que no haya peligro.';
    return 'Sin información. No significa que no haya peligro.';
  }

  /** Fechas sin hora: se tratan en UTC para que la zona horaria no las mueva un día. */
  private fechaLarga(iso: string): string {
    return new Intl.DateTimeFormat('es', { weekday: 'long', day: 'numeric', month: 'long', timeZone: 'UTC' })
      .format(new Date(`${iso}T00:00:00Z`))
      .replace(',', '');
  }

  private fechaCorta(iso: string): string {
    return iso.split('-').reverse().join('/');
  }

  protected dia(iso: string): string {
    return new Intl.DateTimeFormat('es', { day: 'numeric', month: 'long', year: 'numeric', timeZone: 'America/Lima' }).format(new Date(iso));
  }

  private hora(iso: string): string {
    return new Intl.DateTimeFormat('es', { hour: '2-digit', minute: '2-digit', hourCycle: 'h23', timeZone: 'America/Lima' }).format(new Date(iso));
  }
}
