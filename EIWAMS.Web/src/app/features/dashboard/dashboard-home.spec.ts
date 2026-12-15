import { describe, expect, it } from 'vitest';

import { HomeDashboardDto, waitingCards, waitingTotal } from './dashboard.models';

const home = (overrides: Partial<HomeDashboardDto> = {}): HomeDashboardDto => ({
  myRequests: { open: 2, closed: 3, recent: [] },
  pendingManager: null,
  pendingHr: null,
  pendingSecurity: null,
  pendingIdCard: null,
  ...overrides,
});

describe('home "waiting for you" cards', () => {
  it('shows nothing for a plain employee', () => {
    expect(waitingCards(home())).toEqual([]);
    expect(waitingCards(null)).toEqual([]);
  });

  it('includes only non-null queues, in workflow order, with simplified routes', () => {
    const cards = waitingCards(home({
      pendingIdCard: { count: 3, route: '/approvals/id-card', top: [] },
      pendingHr: { count: 4, route: '/approvals/hr', top: [] },
    }));

    expect(cards.map((c) => c.key)).toEqual(['pendingHr', 'pendingIdCard']);
    expect(cards.find((c) => c.key === 'pendingIdCard')?.route).toBe('/id-card-processing');
    expect(waitingTotal(cards)).toBe(7);
  });
});
