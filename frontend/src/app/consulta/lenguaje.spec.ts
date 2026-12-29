import { emergenciaSencilla, nombrePropio, peligroSencillo } from './lenguaje';

describe('peligroSencillo', () => {
  it.each([
    ['Flujo de detritos, flujo de lodo, caída de rocas y derrumbe', 'Huaico, caída de rocas y derrumbe'],
    ['Eorsión Fluvial e inundación', 'Desgaste de la orilla del río e inundación'],
    ['Inudación fluvial', 'Desborde de río'],
    ['Inundación fluvial y pluvial', 'Desborde de río e inundación por lluvia'],
    ['0eslizamiento rotacional', 'Deslizamiento de tierra'],
    ['Peligro volcánico', 'Peligro volcánico'],
    ['', ''],
  ])('%s → %s', (oficial, esperado) => expect(peligroSencillo(oficial)).toBe(esperado));
});

describe('emergenciaSencilla', () => {
  it.each([
    ['OBSTRUCCION/DAÑO POR DERRUMBE', 'Derrumbe en la carretera'],
    ['COLAPSO DE PUENTE', 'Puente caído'],
    ['COLAPSO PARCIAL DE LA LOSA DEL PUENTE', 'Puente caído'],
    ['EROSIÓN / SOCAVACIÓN DE PUENTE', 'Puente dañado'],
    ['COLAPSO DE ALCANTARILLA', 'Desagüe de la carretera dañado'],
    ['PÉRDIDA DE PLATAFORMA', 'Se cayó parte de la carretera'],
    ['EROSIÓN / SOCAVACIÓN DE PLATAFORMA', 'El agua desgastó la carretera'],
    ['DEFORMACIÓN PROFUNDA (>15 CM)', 'Carretera hundida'],
    ['ACCIDENTE DE TRÁNSITO', 'Accidente de tránsito'],
  ])('%s → %s', (oficial, esperado) => expect(emergenciaSencilla(oficial)).toBe(esperado));
});

it('escribe los nombres de lugar sin mayúsculas sostenidas', () => {
  expect(nombrePropio('QUEBRADA LA HUACA DE ÁNIMAS')).toBe('Quebrada la Huaca de Ánimas');
});
