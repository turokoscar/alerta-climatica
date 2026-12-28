import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', loadComponent: () => import('./consulta/consulta-page').then((m) => m.ConsultaPage) },
  { path: '**', redirectTo: '' },
];
