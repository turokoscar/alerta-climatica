import { peligroSencillo } from './lenguaje';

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
