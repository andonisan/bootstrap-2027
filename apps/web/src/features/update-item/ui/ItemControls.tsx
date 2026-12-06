import { useState } from 'react';
import type { Item } from '@/entities/list';
import { useFlag } from '@/shared/api';
import { Checkbox, TextInput } from '@/shared/ui';
import { useUpdateItem } from '../model/useUpdateItem';

export function DoneToggle({ listId, item }: { listId: string; item: Item }) {
  const update = useUpdateItem(listId, item.id);
  return (
    <Checkbox
      aria-label={`${item.isDone ? 'Reopen' : 'Complete'} ${item.title}`}
      checked={item.isDone}
      disabled={update.isPending}
      onChange={(event) => update.mutate({ done: event.target.checked })}
    />
  );
}

export function ItemFields({ listId, item }: { listId: string; item: Item }) {
  const update = useUpdateItem(listId, item.id);
  const [assignee, setAssignee] = useState(item.assignee ?? '');
  const dueDates = useFlag('due-dates');

  const saveAssignee = () => {
    const next = assignee.trim() || null;
    if (next !== item.assignee) update.mutate({ assignee: next });
  };

  return (
    <div className="flex gap-2">
      {dueDates && (
        <TextInput
          aria-label={`Due date of ${item.title}`}
          type="date"
          value={item.dueDate ?? ''}
          onChange={(event) => update.mutate({ dueDate: event.target.value || null })}
        />
      )}
      <TextInput
        aria-label={`Assignee of ${item.title}`}
        placeholder="Unassigned"
        value={assignee}
        onChange={(event) => setAssignee(event.target.value)}
        onBlur={saveAssignee}
        onKeyDown={(event) => event.key === 'Enter' && saveAssignee()}
        className="w-32"
      />
    </div>
  );
}
