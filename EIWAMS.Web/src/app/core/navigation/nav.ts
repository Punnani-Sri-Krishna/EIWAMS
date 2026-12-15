/**
 * Simple top navigation (SIMPLIFY-SPEC §D), computed on the client from the caller's permissions:
 * Home | Requests ▾ | Approvals | ID Card Processing (+ avatar).
 */

/** Keys of the pending-work counters (see WorkCountsService). */
export type WorkCountKey = 'manager' | 'hr' | 'security' | 'idCard';

export interface NavAccess {
  has(permission: string): boolean;
}

export interface NavLink {
  key: string;
  label: string;
  icon: string;
  route: string;
}

export interface NavEntry {
  key: string;
  label: string;
  icon: string;
  /** Link target for single entries; dropdowns have `children` instead. */
  route?: string;
  children?: NavLink[];
  /** Counters summed into the entry badge. */
  badge?: WorkCountKey[];
}

export type ApprovalTabKey = 'manager' | 'hr' | 'security';

export interface ApprovalTab {
  key: ApprovalTabKey;
  label: string;
  icon: string;
  route: string;
  /** Counter shown on the tab. */
  count: WorkCountKey;
}

/** Approval queues the user owns, in display order. */
export function approvalTabs(a: NavAccess): ApprovalTab[] {
  const tabs: ApprovalTab[] = [];
  if (a.has('Cards.ManagerApprove')) {
    tabs.push({ key: 'manager', label: 'Manager approvals', icon: 'pending_actions', route: '/approvals/manager', count: 'manager' });
  }
  if (a.has('Cards.HrVerify')) {
    tabs.push({ key: 'hr', label: 'HR verification', icon: 'fact_check', route: '/approvals/hr', count: 'hr' });
  }
  if (a.has('Cards.SecurityReview')) {
    tabs.push({ key: 'security', label: 'Security approvals', icon: 'shield', route: '/approvals/security', count: 'security' });
  }
  return tabs;
}

export function buildNav(a: NavAccess): NavEntry[] {
  const nav: NavEntry[] = [{ key: 'home', label: 'Home', icon: 'home', route: '/dashboard' }];

  const requests: NavLink[] = [];
  if (a.has('Cards.Request')) {
    requests.push({ key: 'new-card', label: 'Raise ID card request', icon: 'badge', route: '/cards/requests/new' });
  }
  if (a.has('Cards.View')) {
    requests.push({ key: 'my-requests', label: 'My requests', icon: 'assignment', route: '/my-requests' });
  }
  if (requests.length) {
    nav.push({ key: 'requests', label: 'Requests', icon: 'assignment', children: requests });
  }

  const tabs = approvalTabs(a);
  if (tabs.length) {
    nav.push({ key: 'approvals', label: 'Approvals', icon: 'pending_actions', route: '/approvals', badge: tabs.map((t) => t.count) });
  }
  if (a.has('Cards.Process')) {
    nav.push({ key: 'id-card', label: 'ID Card Processing', icon: 'print', route: '/id-card-processing', badge: ['idCard'] });
  }
  return nav;
}
