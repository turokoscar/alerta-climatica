import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ConsultaRespuesta, Punto } from './consulta.models';

@Injectable({ providedIn: 'root' })
export class ConsultaApi {
  private readonly http = inject(HttpClient);

  /** Las coordenadas van en el cuerpo, nunca en la URL. */
  consultarPunto(p: Punto): Observable<ConsultaRespuesta> {
    return this.http.post<ConsultaRespuesta>('/api/v1/consultas', {
      geometria: { type: 'Point', coordinates: [p.lon, p.lat] },
      precisionMetros: p.precisionMetros ?? null,
    });
  }
}

export function mensajeError(e: unknown): string {
  if (e instanceof HttpErrorResponse) {
    if (e.status === 422 && e.error?.detail) return e.error.detail;
    if (e.status === 429) return 'Hay muchas consultas en este momento. Espera un minuto.';
  }
  return 'No se pudo consultar. Esto no significa que no haya peligro. Intenta de nuevo.';
}
