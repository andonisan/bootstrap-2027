import { useQuery } from '@tanstack/react-query';
import { Link } from '@tanstack/react-router';
import { useState } from 'react';
import { ItemRow, listQuery } from '@/entities/list';
import { AddItemForm } from '@/features/add-item';
import { NudgeButton } from '@/features/nudge-item';
import { DoneToggle, ItemFields } from '@/features/update-item';
import { LIVE_REFRESH_MS, useFlag } from '@/shared/api';
import { Card, Checkbox } from '@/shared/ui';

export function ListPage({ listId }: { listId: string }) {
  const live = useFlag('live-refresh');
  const list = useQuery({ ...listQuery(listId), refetchInterval: live ? LIVE_REFRESH_MS : false });
  const canHideCompleted = useFlag('hide-completed');
  const [hideCompleted, setHideCompleted] = useState(false);

  if (list.isPending) return <p className="text-sm text-muted-foreground">Loading…</p>;
  if (list.isError) return <p className="text-sm text-danger">The list could not be loaded.</p>;

  return (
    <div className="flex flex-col gap-4">
      <Link to="/" className="text-sm text-muted-foreground hover:text-foreground">
        ← All lists
      </Link>
      <h1 className="text-xl font-semibold">{list.data.name}</h1>
      <Card>
        <AddItemForm listId={listId} />
      </Card>
      {canHideCompleted && (
        <span className="flex items-center gap-2 text-sm">
          <Checkbox
            id="hide-completed"
            checked={hideCompleted}
            onChange={(event) => setHideCompleted(event.target.checked)}
          />
          <label htmlFor="hide-completed">Hide done items</label>
        </span>
      )}
      {list.data.items.length === 0 ? (
        <p className="text-sm text-muted-foreground">Nothing to do yet.</p>
      ) : (
        <Card>
          <ul>
            {list.data.items
              .filter((item) => !(canHideCompleted && hideCompleted && item.isDone))
              .map((item) => (
                <ItemRow
                  key={item.id}
                  item={item}
                  toggle={<DoneToggle listId={listId} item={item} />}
                  details={
                    <>
                      <ItemFields listId={listId} item={item} />
                      <NudgeButton listId={listId} item={item} />
                    </>
                  }
                />
              ))}
          </ul>
        </Card>
      )}
    </div>
  );
}
