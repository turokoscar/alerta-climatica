import { Component, computed, input } from '@angular/core';
import { ConsultaRespuesta, ResultadoCapa } from '../core/consulta.models';
import { peligroSencillo } from './lenguaje';

@Component({
  selector: 'app-resultado',
  templateUrl: './resultado.html',
})
export class Resultado {
  readonly respuesta = input.required<ConsultaRespuesta>();

  protected readonly bloques = computed(() => {
    const r = this.respuesta().resultados;
    return [
      { titulo: 'Avisos para hoy', items: r.filter((x) => x.tipo === 'aviso') },
      { titulo: 'Peligro del terreno', items: r.filter((x) => x.tipo === 'terreno') },
    ];
  });

  protected texto(r: ResultadoCapa): string {
    switch (r.estado) {
      case 'ok':
      case 'desactualizado':
        return r.niveles.map((n) => n.etiqueta).join(', ');
      case 'sin_dato':
        if (r.motivo === 'sin_cruce' && r.tipo === 'aviso')
          return 'No hay aviso para hoy en este lugar. Igual mantente atento: puede haber peligro.';
        if (r.motivo === 'sin_cruce') return 'No hay lugares registrados cerca. No significa que no haya peligro.';
        return 'Sin información. No significa que no haya peligro.';
      case 'no_disponible':
        return r.tipo === 'aviso' ? 'Aún no tenemos el aviso de hoy. No significa que no haya peligro.' : 'No se pudo consultar.';
    }
  }

  protected readonly peligro = peligroSencillo;

  /** La escala técnica se traduce a lo que implica para quien consulta. */
  protected escala(r: ResultadoCapa): string {
    return r.escala ? 'Mapa general, no evalúa una casa' : '';
  }

  /** Color del aviso. El texto ya dice el nivel, así que el color no es la única señal. */
  protected color(r: ResultadoCapa): string {
    if (r.tipo !== 'aviso' || !r.niveles.length) return 'border-slate-300';
    return { 2: 'border-yellow-400 bg-yellow-50', 3: 'border-orange-500 bg-orange-50', 4: 'border-red-600 bg-red-50' }[r.niveles[0].codigo] ?? 'border-slate-300';
  }

  protected distancia(metros: number): string {
    if (metros < 10) return 'en este lugar';
    return metros < 1000 ? `a ${metros} m` : `a ${(metros / 1000).toFixed(1).replace('.', ',')} km`;
  }

  /** Fecha sin hora: se formatea a mano para que la zona horaria no la mueva un día. */
  protected fecha(r: ResultadoCapa): string {
    if (r.estado === 'no_disponible') return '';
    if (!r.fechaDato) return 'Fecha no informada por la entidad';
    const [a, m, d] = r.fechaDato.split('-');
    const texto = `Dato del ${d}/${m}/${a}`;
    return r.estado === 'desactualizado' ? `${texto}; la fuente no respondió` : texto;
  }
}
