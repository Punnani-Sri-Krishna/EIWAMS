import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatDividerModule } from '@angular/material/divider';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { filter } from 'rxjs';

import { AuthService } from '../../core/auth/auth.service';
import { NavEntry, buildNav } from '../../core/navigation/nav';
import { SessionService } from '../../core/services/session.service';
import { WorkCountsService } from '../../core/services/work-counts.service';

const POLL_MS = 60_000;

/** Role labels shown in the avatar menu (internal role codes stay in the API). */
const ROLE_LABELS: Record<string, string> = {
  HRAdmin: 'HR',
  SecurityHead: 'Security Head',
  SecurityTeam: 'Security',
  IdCardTeam: 'ID Card Team',
  AccessControlTeam: 'Access Control',
  SystemAdmin: 'System Admin',
};

@Component({
  selector: 'app-shell',
  imports: [
    RouterOutlet, RouterLink, RouterLinkActive,
    MatButtonModule, MatDividerModule, MatIconModule, MatMenuModule,
  ],
  templateUrl: './shell.component.html',
  styleUrl: './shell.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ShellComponent implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly work = inject(WorkCountsService);
  readonly session = inject(SessionService);

  readonly user = this.session.user;
  readonly nav = computed<NavEntry[]>(() => {
    const u = this.user();
    const perms = new Set(u?.permissions ?? []);
    return buildNav({ has: (p) => perms.has(p) });
  });
  readonly roleText = computed(() => (this.user()?.roles ?? []).map((r) => ROLE_LABELS[r] ?? r).join(', '));
  readonly initials = computed(() =>
    (this.user()?.displayName ?? '?').split(/\s+/).filter(Boolean).slice(0, 2).map((p) => p[0]!.toUpperCase()).join(''),
  );
  readonly mobileOpen = signal(false);
  readonly currentUrl = signal(this.router.url);
  private readonly hasWorkQueues = computed(() => this.nav().some((e) => e.badge?.length));

  ngOnInit(): void {
    this.refresh();
    const timer = setInterval(() => this.refresh(), POLL_MS);
    this.destroyRef.onDestroy(() => clearInterval(timer));
    this.router.events
      .pipe(filter((e) => e instanceof NavigationEnd), takeUntilDestroyed(this.destroyRef))
      .subscribe((e) => {
        this.currentUrl.set((e as NavigationEnd).urlAfterRedirects);
        this.mobileOpen.set(false);
      });
  }

  badge(entry: NavEntry): number {
    return this.work.total(entry.badge);
  }

  /** Dropdown sections are active when the current URL is below one of their links. */
  entryActive(entry: NavEntry): boolean {
    const url = this.currentUrl().split(/[?#]/)[0];
    return (entry.children ?? []).some((c) => url === c.route || url.startsWith(c.route + '/'));
  }

  toggleMobile(): void {
    this.mobileOpen.update((v) => !v);
  }

  /** Polls the pending-work counters while the user owns at least one queue. */
  refresh(): void {
    if (this.hasWorkQueues()) {
      this.work.refresh();
    }
  }

  async signOut(): Promise<void> {
    this.work.clear();
    await this.auth.signOut();
    await this.router.navigateByUrl('/login');
  }
}
