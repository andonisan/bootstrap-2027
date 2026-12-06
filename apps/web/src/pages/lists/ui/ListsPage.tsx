import { useQuery } from '@tanstack/react-query';
import { Link } from '@tanstack/react-router';
import { listsQuery } from '@/entities/list';
import { CreateListForm } from '@/features/create-list';
import { LIVE_REFRESH_MS, useFlag } from '@/shared/api';
import { Card } from '@/shared/ui';

export function ListsPage() {
  const live = useFlag('live-refresh');
  const lists = useQuery({ ...listsQuery(), refetchInterval: live ? LIVE_REFRESH_MS : false });

  return (
    <div className="flex flex-col gap-4">
      <h1 className="text-xl font-semibold">Lists</h1>
      <Card>
        <CreateListForm />
      </Card>
      {lists.isPending && <p className="text-sm text-muted-foreground">Loading…</p>}
      {lists.isError && <p className="text-sm text-danger">The lists could not be loaded.</p>}
      {lists.data?.length === 0 && <p className="text-sm text-muted-foreground">No lists yet.</p>}
      <ul className="flex flex-col gap-2">
        {lists.data?.map((list) => (
          <li key={list.id}>
            <Link
              to="/lists/$listId"
              params={{ listId: list.id }}
              className="flex items-center justify-between rounded-lg border border-border bg-surface px-4 py-3 hover:border-input focus-visible:outline-2 focus-visible:outline-ring"
            >
              <span className="font-medium">{list.name}</span>
              <span className="text-sm text-muted-foreground">
                {list.doneCount} of {list.itemCount} done
              </span>
            </Link>
          </li>
        ))}
      </ul>
    </div>
  );
}
