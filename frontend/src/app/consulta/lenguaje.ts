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

/** Términos de Provías Nacional. El orden importa: gana el primero que coincide. */
const TERMINOS_VIALES: [RegExp, string][] = [
  [/huaico/, 'Huaico en la carretera'],
  [/derrumbe|deslizamiento/, 'Derrumbe en la carretera'],
  [/inundaci/, 'Carretera inundada'],
  [/desborde/, 'Desborde de agua'],
  [/nevada/, 'Nieve en la carretera'],
  [/arenamiento/, 'Arena en la carretera'],
  [/(colapso|destruccion) (parcial )?(de |del |la |losa )*(puente|ponton)/, 'Puente caído'],
  [/puente|ponton/, 'Puente dañado'],
  [/tunel/, 'Túnel dañado'],
  [/alcantarilla|obra de arte/, 'Desagüe de la carretera dañado'],
  [/muro/, 'Muro de la carretera dañado'],
  [/(perdida|colapso|destruccion).*(plataforma|berma|calzada)/, 'Se cayó parte de la carretera'],
  [/erosion|socavacion/, 'El agua desgastó la carretera'],
  [/asentamiento|deformacion|ahuellamiento/, 'Carretera hundida'],
];

/** "COLAPSO DE PUENTE" → "Puente caído". Si no se reconoce, se conserva el término oficial. */
export function emergenciaSencilla(oficial: string): string {
  const t = normalizar(oficial.toLowerCase());
  return TERMINOS_VIALES.find(([patron]) => patron.test(t))?.[1] ?? oficial[0].toUpperCase() + oficial.slice(1).toLowerCase();
}

const MENORES = new Set(['de', 'del', 'la', 'las', 'los', 'el', 'y', 'a', 'en']);

/** "PUENTE LA PAZ" → "Puente la Paz". */
export function nombrePropio(texto: string): string {
  return texto
    .toLowerCase()
    .split(/\s+/)
    .map((p, i) => (i && MENORES.has(p) ? p : p.replace(/\p{L}/u, (l) => l.toUpperCase())))
    .join(' ');
}

export function distancia(metros: number): string {
  if (metros < 10) return 'aquí';
  return metros < 1000 ? `a ${metros} m` : `a ${(metros / 1000).toFixed(1).replace('.', ',')} km`;
}

function normalizar(s: string): string {
  // \w no incluye tildes: se quitan para que los patrones funcionen.
  return s.trim().normalize('NFD').replace(/[\u0300-\u036f]/g, '');
}
