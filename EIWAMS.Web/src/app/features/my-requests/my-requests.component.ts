import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { DatePipe } from '@angular/common';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatPaginatorModule } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTableModule } from '@angular/material/table';
import { MatTabsModule } from '@angular/material/tabs';
import { RouterLink } from '@angular/router';

import { SessionService } from '../../core/services/session.service';
import { PagedList } from '../approvals/kit/feature-kit';
import { KIT_IMPORTS } from '../approvals/kit/ui.components';
import { CARD_STAGE_LABELS, CardRequest, REQUEST_TYPE_META, CardRequestType, cardReasonText } from '../card-requests/card-requests.models';
import { CardRequestsService } from '../card-requests/card-requests.service';

/** My Requests (contract §7): the caller's ID card requests. */
@Component({
  selector: 'eiw-my-requests',
  imports: [
    DatePipe, RouterLink, MatTabsModule, MatTableModule, MatPaginatorModule, MatProgressBarModule, MatButtonModule, MatIconModule, ...KIT_IMPORTS,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: `
    .tab-body { padding-top: 16px; }
    .tab-label { display: inline-flex; align-items: center; gap: 6px; }
  `,
  template: `
    <section class="page">
      <header class="page-header">
        <div>
          <h1>My requests</h1>
          <p class="subtitle">Track your ID card requests through every approval stage.</p>
        </div>
        <div class="page-actions">
          @if (canRaiseCard) {
            <a mat-flat-button routerLink="/cards/requests/new"><mat-icon>badge</mat-icon>Raise ID card request</a>
          }
        </div>
      </header>

      <mat-tab-group mat-stretch-tabs="false" mat-align-tabs="start" animationDuration="0ms" aria-label="Request kind">
        <mat-tab>
          <ng-template mat-tab-label><span class="tab-label"><mat-icon>badge</mat-icon>ID card</span></ng-template>
          <div class="tab-body">
            <div class="data-card">
              @if (cards.loading()) {
                <mat-progress-bar mode="indeterminate" />
              }
              <eiw-error-state [error]="cards.error()" (retry)="cards.load()" />
              <div class="table-wrap">
                <table mat-table [dataSource]="cards.items()" aria-label="My ID card requests">
                  <ng-container matColumnDef="request">
                    <th mat-header-cell *matHeaderCellDef>Request</th>
                    <td mat-cell *matCellDef="let r">
                      <a [routerLink]="['/cards/requests', r.cardRequestId]">{{ r.requestNumber }}</a>
                      <span class="cell-sub">{{ cardTypeTitle(r.requestType) }}</span>
                    </td>
                  </ng-container>
                  <ng-container matColumnDef="employee">
                    <th mat-header-cell *matHeaderCellDef>Employee</th>
                    <td mat-cell *matCellDef="let r">{{ r.employeeName }}<span class="cell-sub">{{ r.employeeNumber }}</span></td>
                  </ng-container>
                  <ng-container matColumnDef="reason">
                    <th mat-header-cell *matHeaderCellDef>Reason</th>
                    <td mat-cell *matCellDef="let r" class="text-truncate" style="max-width: 260px" [title]="cardReason(r)">{{ cardReason(r) || '—' }}</td>
                  </ng-container>
                  <ng-container matColumnDef="status">
                    <th mat-header-cell *matHeaderCellDef>Status</th>
                    <td mat-cell *matCellDef="let r">
                      <eiw-status [value]="r.status" kind="card-request" />
                      @if (r.currentStage) {
                        <span class="cell-sub">Waiting on {{ cardStage(r.currentStage) }}</span>
                      }
                    </td>
                  </ng-container>
                  <ng-container matColumnDef="requested">
                    <th mat-header-cell *matHeaderCellDef>Requested</th>
                    <td mat-cell *matCellDef="let r" class="text-nowrap">{{ r.requestedAtUtc | date: 'mediumDate' }}</td>
                  </ng-container>
                  <ng-container matColumnDef="open">
                    <th mat-header-cell *matHeaderCellDef><span class="visually-hidden">Open</span></th>
                    <td mat-cell *matCellDef="let r" class="text-end">
                      <a mat-icon-button [routerLink]="['/cards/requests', r.cardRequestId]" [attr.aria-label]="'Open ' + r.requestNumber"><mat-icon>chevron_right</mat-icon></a>
                    </td>
                  </ng-container>
                  <tr mat-header-row *matHeaderRowDef="cardColumns"></tr>
                  <tr mat-row *matRowDef="let row; columns: cardColumns"></tr>
                </table>
              </div>
              @if (cards.empty()) {
                <eiw-empty-state message="You have not raised any ID card requests yet." icon="badge" />
              }
              <mat-paginator [length]="cards.total()" [pageIndex]="cards.page() - 1" [pageSize]="cards.pageSize()"
                [pageSizeOptions]="cards.pageSizeOptions" (page)="cards.onPage($event)" showFirstLastButtons />
            </div>
          </div>
        </mat-tab>
      </mat-tab-group>
    </section>
  `,
})
export class MyRequestsComponent {
  private readonly session = inject(SessionService);
  private readonly cardService = inject(CardRequestsService);

  readonly canRaiseCard = this.session.hasPermission('Cards.Request');
  readonly cardColumns = ['request', 'employee', 'reason', 'status', 'requested', 'open'];
  readonly cards = new PagedList<CardRequest>((q) => this.cardService.search(q), () => ({ mine: true }));

  constructor() {
    this.cards.load();
  }

  cardTypeTitle(type: string): string {
    return REQUEST_TYPE_META[type as CardRequestType]?.title ?? `${type} card`;
  }

  cardStage(stage: string): string {
    return CARD_STAGE_LABELS[stage as keyof typeof CARD_STAGE_LABELS] ?? stage;
  }

  cardReason(r: CardRequest): string {
    return cardReasonText(r);
  }
}
