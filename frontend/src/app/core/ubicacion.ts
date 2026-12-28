import { Injectable } from '@angular/core';
import { Punto } from './consulta.models';

@Injectable({ providedIn: 'root' })
export class Ubicacion {
  obtener(): Promise<Punto> {
    return new Promise((ok, mal) => {
      if (!navigator.geolocation) {
        mal(new Error('Este navegador no permite obtener tu ubicación. Marca el punto en el mapa.'));
        return;
      }
      navigator.geolocation.getCurrentPosition(
        ({ coords }) =>
          ok({ lat: coords.latitude, lon: coords.longitude, precisionMetros: coords.accuracy, acercar: true }),
        () => mal(new Error('No se pudo obtener tu ubicación. Marca el punto en el mapa.')),
        { enableHighAccuracy: true, timeout: 15000 },
      );
    });
  }
}
