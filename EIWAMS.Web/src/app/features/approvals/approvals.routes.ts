import { Routes } from '@angular/router';

import { permissionGuard } from '../../core/auth/permission.guard';
import { CardQueueComponent } from '../card-requests/card-queue.component';
import { ApprovalsHubComponent } from './approvals-hub.component';
import { ManagerApprovalsComponent } from './manager-approvals.component';

/** Approvals page: one tab per queue (route data feeds component inputs via withComponentInputBinding). */
const routes: Routes = [
  {
    path: '',
    component: ApprovalsHubComponent,
    title: 'Approvals | EIWAMS',
    children: [
      {
        path: 'manager',
        component: ManagerApprovalsComponent,
        title: 'Manager approvals | EIWAMS',
        canActivate: [permissionGuard],
        data: { permissions: ['Cards.ManagerApprove'] },
      },
      {
        path: 'hr',
        component: CardQueueComponent,
        title: 'HR verification | EIWAMS',
        canActivate: [permissionGuard],
        data: {
          permissions: ['Cards.HrVerify'],
          stage: 'HR',
          embedded: true,
          emptyText: 'No ID card requests are waiting for HR verification.',
        },
      },
      {
        path: 'security',
        component: CardQueueComponent,
        title: 'Security approvals | EIWAMS',
        canActivate: [permissionGuard],
        data: {
          permissions: ['Cards.SecurityReview'],
          stage: 'Security',
          embedded: true,
          emptyText: 'No lost-card requests are waiting for security review.',
        },
      },
    ],
  },
];

export default routes;
