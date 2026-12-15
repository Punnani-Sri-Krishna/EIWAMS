import { describe, expect, it } from 'vitest';

import { approvalTabs, buildNav, NavAccess } from './nav';

const access = (permissions: string[]): NavAccess => ({ has: (p) => permissions.includes(p) });

const EMPLOYEE = ['Cards.Request', 'Cards.View', 'Dashboard.View'];

const keys = (a: NavAccess) => buildNav(a).map((e) => e.key);

describe('simplified top navigation', () => {
  it('gives a plain employee Home and Requests only', () => {
    const nav = buildNav(access(EMPLOYEE));
    expect(nav.map((e) => e.key)).toEqual(['home', 'requests']);
    expect(nav[1].children?.map((c) => c.route)).toEqual(['/cards/requests/new', '/my-requests']);
  });

  it('gives a manager an Approvals entry with the manager tab and badge', () => {
    const a = access([...EMPLOYEE, 'Cards.ManagerApprove']);
    expect(keys(a)).toEqual(['home', 'requests', 'approvals']);
    expect(approvalTabs(a).map((t) => t.key)).toEqual(['manager']);
    expect(buildNav(a).find((e) => e.key === 'approvals')?.badge).toEqual(['manager']);
  });

  it('gives HR the HR verification tab', () => {
    const a = access([...EMPLOYEE, 'Cards.HrVerify']);
    expect(keys(a)).toEqual(['home', 'requests', 'approvals']);
    expect(approvalTabs(a).map((t) => t.route)).toEqual(['/approvals/hr']);
  });

  it('gives the ID card team a top-level ID Card Processing entry with a badge', () => {
    const nav = buildNav(access([...EMPLOYEE, 'Cards.Process']));
    const entry = nav.find((e) => e.key === 'id-card');
    expect(entry).toMatchObject({ route: '/id-card-processing', badge: ['idCard'] });
    expect(nav.some((e) => e.key === 'approvals')).toBe(false);
  });

  it('orders manager, HR and security tabs and sums their badges', () => {
    const a = access([...EMPLOYEE, 'Cards.ManagerApprove', 'Cards.HrVerify', 'Cards.SecurityReview']);
    expect(approvalTabs(a).map((t) => t.key)).toEqual(['manager', 'hr', 'security']);
    expect(buildNav(a).find((e) => e.key === 'approvals')?.badge).toEqual(['manager', 'hr', 'security']);
  });

  it('exposes only mid-semester modules', () => {
    const nav = buildNav(access([...EMPLOYEE, 'Users.Manage', 'Reference.Manage', 'Employees.ViewAll', 'Permissions.Provision', 'AccessRequests.Create']));
    const routes = nav.flatMap((e) => [e.route, ...(e.children ?? []).map((c) => c.route)]).filter(Boolean).join(' ');
    expect(routes).not.toMatch(/access-requests|permissions|employees|admin|notifications/);
  });
});
