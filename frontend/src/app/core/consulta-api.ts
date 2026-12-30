import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Clima, ConsultaRespuesta, Coordenada, Geometria, ResultadoCapa, Rios } from './consulta.models';

@Injectable({ providedIn: 'root' })
export class ConsultaApi {
  private readonly http = inject(HttpClient);

  /** Las coordenadas van en el cuerpo, nunca en la URL. */
  consultar(tipo: ResultadoCapa['tipo'], geometria: Geometria, precisionMetros: number | null): Observable<ConsultaRespuesta> {
    return this.http.post<ConsultaRespuesta>('/api/v1/consultas', { tipo, geometria, precisionMetros });
  }

  rios(geometria: Geometria, precisionMetros: number | null): Observable<Rios> {
    return this.http.post<Rios>('/api/v1/rios', { geometria, precisionMetros });
  }

  clima(geometria: Geometria): Observable<Clima> {
    return this.http.post<Clima>('/api/v1/clima', { geometria });
  }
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
