import { Component } from '@angular/core';

/** Resumen de la guía oficial. Al cambiarlo, contrastar con el enlace del final. */
@Component({
  selector: 'app-consejos',
  host: { class: 'mt-6 block' },
  template: `
    <h3 class="text-xl font-bold">Aprende a cuidarte</h3>
    <div class="mt-2 divide-y divide-[#c5d9e0]">
      @for (g of guia; track g.titulo) {
        <details>
          <summary class="cursor-pointer py-3 text-lg font-bold text-marca">{{ g.titulo }}</summary>
          <ul class="list-disc space-y-2 pb-4 pl-5 leading-snug">
            @for (c of g.consejos; track c) {
              <li>{{ c }}</li>
            }
          </ul>
        </details>
      }
      <details>
        <summary class="cursor-pointer py-3 text-lg font-bold text-marca">Páginas oficiales</summary>
        <ul class="pb-2">
          @for (p of paginas; track p.url) {
            <li><a class="inline-flex min-h-11 items-center text-marca underline" [href]="p.url" target="_blank" rel="noopener">{{ p.nombre }}</a></li>
          }
        </ul>
      </details>
    </div>
    <p class="mt-2 text-sm text-suave">
      Resumen de
      <a class="underline" href="https://www.gob.pe/117640-que-hacer-ante-inundaciones-y-huaicos" target="_blank" rel="noopener">¿Qué hacer ante inundaciones y huaicos?</a>, gob.pe
    </p>
  `,
})
export class Consejos {
  protected readonly guia = [
    {
      titulo: 'Señales de peligro',
      consejos: [
        'El río o la quebrada crece de golpe, se desborda o trae mucho barro.',
        'Se oyen ruidos fuertes en la quebrada o el cerro: pueden ser piedras y lodo que bajan.',
        'Tu casa o parcela está cerca de un cauce o una quebrada.',
      ],
    },
    {
      titulo: 'Si hay inundación',
      consejos: [
        'No camines ni manejes por el agua, aunque parezca poco profunda.',
        'Aléjate de postes, cables caídos y equipos eléctricos mojados.',
        'Ayuda a niños, adultos mayores y personas con discapacidad, si puedes hacerlo sin ponerte en peligro.',
      ],
    },
    {
      titulo: 'Si hay huaico',
      consejos: [
        'Sal de inmediato de la quebrada hacia una zona alta, fuera del camino del huaico.',
        'No cruces el lodo ni las piedras, aunque parezca poco: puede arrastrar personas y vehículos.',
        'No te quedes en puentes ni cauces, ni te acerques a mirar o grabar.',
      ],
    },
    {
      titulo: 'Después de la emergencia',
      consejos: [
        'No regreses hasta que las autoridades digan que es seguro.',
        'Aléjate de casas inestables, puentes dañados y terrenos que puedan deslizarse.',
        'No uses agua que pueda estar contaminada con lodo o desagüe.',
        'Avisa a tu municipalidad de los daños. Si sigue lloviendo, puede haber otro huaico o inundación.',
      ],
    },
  ];

  protected readonly paginas = [
    { nombre: 'SENAMHI: avisos del tiempo', url: 'https://www.gob.pe/senamhi' },
    { nombre: 'SENAMHI: nubes vistas desde el satélite', url: 'https://observatorio.senamhi.gob.pe/investigadores/tiempo/satelite' },
    { nombre: 'SENAMHI: mapa GEOSENAMHI', url: 'https://observatorio.senamhi.gob.pe/herramientas/geosenamhi' },
    { nombre: 'INDECI: Defensa Civil', url: 'https://www.gob.pe/indeci' },
    { nombre: 'CENEPRED: prevención de desastres', url: 'https://www.gob.pe/cenepred' },
    { nombre: 'Ministerio de Defensa', url: 'https://www.gob.pe/mindef' },
    { nombre: 'Ministerio de Salud', url: 'https://www.gob.pe/minsa' },
  ];
}
