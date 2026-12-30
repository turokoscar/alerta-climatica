import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { Clima, ConsultaRespuesta, Coordenada, DistritoEnLista, Geometria, LimiteDistrito, ResultadoCapa, Rios, Salud } from './consulta.models';

@Injectable({ providedIn: 'root' })
export class ConsultaApi {
  private readonly http = inject(HttpClient);

  /** Las coordenadas van en el cuerpo, nunca en la URL. */
  consultar(tipo: ResultadoCapa['tipo'], geometria: Geometria, precisionMetros: number | null): Observable<ConsultaRespuesta> {
    return this.http.post<ConsultaRespuesta>('/api/v1/consultas', { tipo, ...lugar(geometria), precisionMetros });
  }

  rios(geometria: Geometria, precisionMetros: number | null): Observable<Rios> {
    return this.http.post<Rios>('/api/v1/rios', { ...lugar(geometria), precisionMetros });
  }

  salud(geometria: Geometria): Observable<Salud> {
    return this.http.post<Salud>('/api/v1/salud', lugar(geometria));
  }

  distritos(): Observable<DistritoEnLista[]> {
    return this.http.get<DistritoEnLista[]>('/api/v1/distritos');
  }

  limite(ubigeo: string): Observable<LimiteDistrito> {
    return this.http
      .post<{ geometria: Omit<LimiteDistrito, 'ubigeo'> }>('/api/v1/distritos/limite', { ubigeo })
      .pipe(map((r) => ({ ...r.geometria, ubigeo })));
  }

  clima(geometria: Geometria): Observable<Clima> {
    return this.http.post<Clima>('/api/v1/clima', lugar(geometria));
  }
}

function lugar(g: Geometria): { ubigeo: string } | { geometria: Geometria } {
  return g.type === 'MultiPolygon' ? { ubigeo: g.ubigeo } : { geometria: g };
}

export function geometriaPunto(c: Coordenada): Geometria {
  return { type: 'Point', coordinates: [c.lon, c.lat] };
}

/** Los vértices van sin repetir el primero; aquí se cierra el anillo. */
export function geometriaZona(vertices: readonly Coordenada[]): Geometria {
  return { type: 'Polygon', coordinates: [[...vertices, vertices[0]].map((v): [number, number] => [v.lon, v.lat])] };
}

export function mensajeError(e: unknown): string {
  if (e instanceof HttpErrorResponse) {
    if (e.status === 422 && e.error?.detail) return e.error.detail;
    if (e.status === 429) return 'Hay muchas consultas en este momento. Espera un minuto.';
  }
  return 'No se pudo consultar. Esto no significa que no haya peligro. Intenta de nuevo.';
}
