import { Page } from '../../core/pages';
import { Key } from '../../core/messages';
import { Preferences } from '../../core/preferences';
import { Session } from '../../core/session';
import { Grid } from '../../shared/table';

interface Organization { name: string; status: string; updatedAt: string }
interface Account { email: string; emailConfirmed: boolean; disabled: boolean }
interface Role { name: string; permissions: string[] }
interface Activity { action: string; occurredAt: string; entityId: string }
interface Settings { defaultCurrency: string; defaultLanguage: string; timeZone: string }

export async function records(session: Session, p: Preferences, page: Page, number: number): Promise<() => Grid> {
  const url = '/api/v1/' + page.path + '?page=' + number;
  switch (page.title) {
    case 'organizations': {
      const items = await session.get<Organization[]>(url);
      return () => ({ headers: ['name', 'status', 'updated'], rows: items.map(item => [
        item.name, item.status === 'Active' ? p.text().active : p.text().inactive, p.date(item.updatedAt, true),
      ]) });
    }
    case 'staff':
    case 'users': {
      const items = await session.get<Account[]>(url);
      return () => ({ headers: ['email', 'status'], rows: items.map(item => [
        item.email, p.text()[item.disabled ? 'inactive' : item.emailConfirmed ? 'active' : 'pending'],
      ]) });
    }
    case 'roles': {
      const items = await session.get<Role[]>(url);
      return () => ({ headers: ['name', 'permissions'], rows: items.map(item => [item.name, item.permissions.length]) });
    }
    case 'audit': {
      const items = await session.get<Activity[]>(url);
      return () => ({ headers: ['action', 'record', 'time'], rows: items.map(item => [
        Object.hasOwn(p.text(), item.action) ? p.text()[item.action as Key] : item.action,
        item.entityId, p.date(item.occurredAt, true),
      ]) });
    }
    case 'settings': {
      const data = await session.get<Settings>('/api/v1/organization/settings');
      return () => ({ headers: ['currency', 'defaultLanguage', 'timezone'],
        rows: [[data.defaultCurrency, data.defaultLanguage, data.timeZone]] });
    }
    case 'readiness':
      await session.get('/ready');
      return () => ({ headers: ['status'], rows: [[p.text().online]] });
    case 'overview':
      throw new Error('invalid_page');
  }
}
