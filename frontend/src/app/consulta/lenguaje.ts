/** Términos de INGEMMET en palabras de uso común. Los patrones toleran las erratas del inventario oficial. */
const TERMINOS: [RegExp, string][] = [
  [/huaico|lodo|detr|flujo/, 'huaico'],
  [/(inu|inn)\w*da\w*n pluv|^pluv/, 'inundación por lluvia'],
  [/(inu|inn)\w*da\w*n fluv|^fluv/, 'desborde de río'],
  [/(inu|inn)\w*da\w*n/, 'inundación'],
  [/eslizamiento|desliamiento/, 'deslizamiento de tierra'],
  [/derrumbe/, 'derrumbe'],
  [/ca[il]da/, 'caída de rocas'],
  [/alud|avalancha/, 'avalancha'],
  [/e\w*r\w*si\w*n\w* fluv/, 'desgaste de la orilla del río'],
  [/e\w*r\w*si\w*n\w* marin/, 'desgaste de la orilla del mar'],
  [/e\w*r\w*si\w*n|carcava|surco|badland/, 'desgaste del suelo'],
  [/reptaci|hundimiento|complej/, 'terreno inestable'],
  [/arenamiento/, 'avance de arena'],
];

const SEPARADOR = /\s*(?:[,;/.\n]|-| y | e | o )\s*/;

/** "Flujo de detritos, erosión fluvial" → "Huaico y desgaste de la orilla del río". */
export function peligroSencillo(oficial: string): string {
  const encontrados = new Set<string>();
  for (const parte of oficial.toLowerCase().split(SEPARADOR).filter((p) => p.trim())) {
    // Si no se reconoce, se conserva el término oficial: nunca se omite un peligro.
    encontrados.add(TERMINOS.find(([patron]) => patron.test(normalizar(parte)))?.[1] ?? parte.trim());
  }
  const lista = [...encontrados];
  if (!lista.length) return oficial;
  const ultimo = lista.at(-1)!;
  const texto =
    lista.length === 1 ? ultimo : `${lista.slice(0, -1).join(', ')} ${ultimo.startsWith('i') ? 'e' : 'y'} ${ultimo}`;
  return texto[0].toUpperCase() + texto.slice(1);
}

function normalizar(s: string): string {
  // \w no incluye tildes: se quitan para que los patrones funcionen.
  return s.trim().normalize('NFD').replace(/[\u0300-\u036f]/g, '');
}
