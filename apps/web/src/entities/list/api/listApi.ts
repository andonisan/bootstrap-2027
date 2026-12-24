import { queryOptions } from '@tanstack/react-query';
import { http } from '@/shared/api';
import type { Item, ListDetails, ListSummary, NewItem } from '../model/types';

export const listKeys = {
  all: ['lists'] as const,
  list: (listId: string) => ['lists', listId] as const,
};

export const listsQuery = () =>
  queryOptions({ queryKey: listKeys.all, queryFn: () => http<ListSummary[]>('/api/lists') });

export const listQuery = (listId: string) =>
  queryOptions({ queryKey: listKeys.list(listId), queryFn: () => http<ListDetails>(`/api/lists/${listId}`) });

export const listApi = {
  createList: (name: string) => http<ListSummary>('/api/lists', { method: 'POST', body: { name } }),
  addItem: (listId: string, item: NewItem) => http<Item>(`/api/lists/${listId}/items`, { method: 'POST', body: item }),
  setDone: (listId: string, itemId: string, done: boolean) =>
    http<Item>(`/api/lists/${listId}/items/${itemId}/${done ? 'complete' : 'reopen'}`, { method: 'POST' }),
  nudge: (listId: string, itemId: string) =>
    http<Item>(`/api/lists/${listId}/items/${itemId}/nudge`, { method: 'POST' }),
  assign: (listId: string, itemId: string, assignee: string | null) =>
    http<Item>(`/api/lists/${listId}/items/${itemId}/assignee`, { method: 'PUT', body: { assignee } }),
  setDueDate: (listId: string, itemId: string, dueDate: string | null) =>
    http<Item>(`/api/lists/${listId}/items/${itemId}/due-date`, { method: 'PUT', body: { dueDate } }),
};
