import { Page } from '../../core/pages';
import { Activity, actionName, actorName } from '../onboarding/activity';
import { Preferences } from '../../core/preferences';
import { Session } from '../../core/session';
import { Grid } from '../../shared/table';

interface Account { email: string; emailConfirmed: boolean; disabled: boolean }
interface Role { name: string; permissions: string[] }
interface Settings { legalName: string; defaultCurrency: string; defaultLanguage: string; timeZone: string }

export async function records(session: Session, p: Preferences, page: Page, number: number): Promise<() => Grid> {
  const url = '/api/v1/' + page.path + '?page=' + number;
  switch (page.title) {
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
      return () => ({ headers: ['action', 'actor', 'record', 'time'], rows: items.map(item => [
        actionName(item, p), actorName(item, p), item.target || item.entityId, p.date(item.occurredAt, true),
      ]) });
    }
    case 'settings': {
      const data = await session.get<Settings>('/api/v1/organization/settings');
      return () => ({ headers: ['legalName', 'currency', 'defaultLanguage', 'timezone'],
        rows: [[data.legalName, data.defaultCurrency, data.defaultLanguage, data.timeZone]] });
    }
    case 'readiness':
      await session.get('/ready');
      return () => ({ headers: ['status'], rows: [[p.text().online]] });
    default:
      throw new Error('invalid_page');
  }
}
