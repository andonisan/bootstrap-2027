import type { FormEvent } from 'react';
import { ApiError } from '@/shared/api';
import { useDraft } from '@/shared/lib';
import { Button, FieldError, TextInput } from '@/shared/ui';
import { useAddItem } from '../model/useAddItem';

const empty = { title: '', dueDate: '', assignee: '' };

export function AddItemForm({ listId }: { listId: string }) {
  const [draft, setDraft, clearDraft] = useDraft(`add-item:${listId}`, empty);
  const addItem = useAddItem(listId);

  const submit = (event: FormEvent) => {
    event.preventDefault();
    addItem.mutate(
      { title: draft.title, dueDate: draft.dueDate || null, assignee: draft.assignee || null },
      { onSuccess: clearDraft },
    );
  };

  const error = addItem.error instanceof ApiError ? addItem.error.message : undefined;
  return (
    <form onSubmit={submit} className="flex flex-col gap-2">
      <div className="flex flex-wrap gap-2">
        <TextInput
          aria-label="New item title"
          placeholder="Add an item"
          value={draft.title}
          onChange={(event) => setDraft({ ...draft, title: event.target.value })}
          className="min-w-48 flex-1"
        />
        <TextInput
          aria-label="Due date"
          type="date"
          value={draft.dueDate}
          onChange={(event) => setDraft({ ...draft, dueDate: event.target.value })}
        />
        <TextInput
          aria-label="Assignee"
          placeholder="Assignee"
          value={draft.assignee}
          onChange={(event) => setDraft({ ...draft, assignee: event.target.value })}
          className="w-32"
        />
        <Button type="submit" disabled={addItem.isPending}>
          Add
        </Button>
      </div>
      <FieldError message={error} />
    </form>
  );
}
