import { ChangeDetectionStrategy, Component } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';

import { CardQueueComponent } from '../card-requests/card-queue.component';

/** "Manager approvals" tab: team ID card requests at stage Manager. */
@Component({
  selector: 'eiw-manager-approvals',
  imports: [MatIconModule, CardQueueComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: `
    .queue-title { display: flex; align-items: center; gap: 8px; margin: 0 0 12px; font-size: 1.05rem; font-weight: 600; }
  `,
  template: `
    <section class="queue" aria-labelledby="mgr-cards">
      <h2 class="queue-title" id="mgr-cards"><mat-icon aria-hidden="true">badge</mat-icon>ID card requests</h2>
      <eiw-card-queue stage="Manager" [embedded]="true" emptyText="No ID card requests are waiting for your approval." />
    </section>
  `,
})
export class ManagerApprovalsComponent {}
