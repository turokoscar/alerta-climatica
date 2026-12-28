import { leerCoordenadas } from './coordenadas';

describe('leerCoordenadas', () => {
  it.each([
    '-12.0464, -77.0428',
    '-12.0464,-77.0428',
    ' (-12.0464 -77.0428) ',
    '-12,0464, -77,0428',
    '-77.0428; -12.0464',
  ])('lee "%s"', (t) => expect(leerCoordenadas(t)).toEqual({ lat: -12.0464, lon: -77.0428 }));

  it.each(['12°02\'47.0"S 77°02\'34.1"W', "12° 2’ 47” S, 77° 2’ 34,1” O"])('lee grados: %s', (t) => {
    const c = leerCoordenadas(t);
    expect(c.lat).toBeCloseTo(-12.0464, 4);
    expect(c.lon).toBeCloseTo(-77.0428, 4);
  });

  it.each([
    ['', 'Escribe latitud'],
    ['Chosica', 'Escribe latitud'],
    ['-12.0464', 'Escribe latitud'],
    ['-12.0464, -77.0428, 100', 'Escribe latitud'],
    ['Lima -12.0464, -77.0428', 'Escribe latitud'],
    ['12.0464, 77.0428', 'signo menos'],
    ['40.4, -3.7', 'no están en el Perú'],
    ['12°02\'47.0"N 77°02\'34.1"W', 'no están en el Perú'],
  ])('rechaza "%s"', (t, mensaje) => expect(() => leerCoordenadas(t)).toThrow(mensaje));
});
