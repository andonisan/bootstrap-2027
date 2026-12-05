import { type FormEvent, useState } from 'react';
import { ApiError } from '@/shared/api';
import { Button, FieldError, TextInput } from '@/shared/ui';
import { useCreateList } from '../model/useCreateList';

export function CreateListForm() {
  const [name, setName] = useState('');
  const createList = useCreateList();

  const submit = (event: FormEvent) => {
    event.preventDefault();
    createList.mutate(name, { onSuccess: () => setName('') });
  };

  const error = createList.error instanceof ApiError ? createList.error.message : undefined;
  return (
    <form onSubmit={submit} className="flex flex-col gap-2">
      <div className="flex gap-2">
        <TextInput
          aria-label="New list name"
          placeholder="New list"
          value={name}
          onChange={(event) => setName(event.target.value)}
          className="flex-1"
        />
        <Button type="submit" disabled={createList.isPending}>
          Create list
        </Button>
      </div>
      <FieldError message={error} />
    </form>
  );
}
