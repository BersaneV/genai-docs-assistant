import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'documents' },
  {
    path: 'documents',
    title: 'Documents · GenAI Docs Assistant',
    loadComponent: () => import('./features/documents/documents-page').then((m) => m.DocumentsPage),
  },
  {
    path: 'ask',
    title: 'Ask · GenAI Docs Assistant',
    loadComponent: () => import('./features/ask/ask-page').then((m) => m.AskPage),
  },
  {
    path: 'evaluation',
    title: 'Evaluation · GenAI Docs Assistant',
    loadComponent: () =>
      import('./features/evaluation/evaluation-page').then((m) => m.EvaluationPage),
  },
  { path: '**', redirectTo: 'documents' },
];
