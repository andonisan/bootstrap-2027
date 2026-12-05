import type { ReactNode } from 'react';
import { formatDate } from '@/shared/lib';
import type { Item } from '../model/types';

export function ItemRow({ item, toggle, details }: { item: Item; toggle: ReactNode; details: ReactNode }) {
  return (
    <li className="flex flex-wrap items-center gap-3 border-b border-border py-3 last:border-b-0">
      {toggle}
      <span className={`min-w-40 flex-1 text-sm ${item.isDone ? 'text-muted-foreground line-through' : ''}`}>
        {item.title}
      </span>
      {item.dueDate && (
        <span className={`text-xs ${item.isOverdue ? 'font-semibold text-danger' : 'text-muted-foreground'}`}>
          {item.isOverdue ? 'Overdue · ' : 'Due '}
          {formatDate(item.dueDate)}
        </span>
      )}
      {details}
    </li>
  );
}
