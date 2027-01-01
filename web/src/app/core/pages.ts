export const pages = [
  { path: 'overview', permission: 'platform.session.read', title: 'overview', icon: 'grid' },
  { path: 'registrations', permission: 'platform.registrations.submit', title: 'registrations', icon: 'building' },
  { path: 'registration-review', permission: 'platform.registrations.review', title: 'review', icon: 'review' },
  { path: 'registration-settings', permission: 'platform.registrationform.manage', title: 'registrationSettings', icon: 'settings' },
  { path: 'plans', permission: 'platform.plans.manage', title: 'plans', icon: 'layers' },
  { path: 'subscriptions', permission: 'platform.subscriptions.manage', title: 'subscriptions', icon: 'calendar' },
  { path: 'organizations', permission: 'platform.organizations.read', title: 'organizations', icon: 'building' },
  { path: 'staff-users', permission: 'platform.staffusers.read', title: 'staff', icon: 'users' },
  { path: 'staff-roles', permission: 'platform.staffroles.read', title: 'roles', icon: 'key' },
  { path: 'staff-audit-logs', permission: 'platform.staffaudit.read', title: 'audit', icon: 'activity' },
  { path: 'users', permission: 'platform.users.read', title: 'users', icon: 'users' },
  { path: 'roles', permission: 'platform.roles.read', title: 'roles', icon: 'key' },
  { path: 'audit-logs', permission: 'platform.audit.read', title: 'audit', icon: 'activity' },
  { path: 'organization/settings', permission: 'platform.settings.read', title: 'settings', icon: 'settings' },
  { path: 'status', permission: 'platform.health.read', title: 'readiness', icon: 'heart' },
] as const;

export type Page = typeof pages[number];
