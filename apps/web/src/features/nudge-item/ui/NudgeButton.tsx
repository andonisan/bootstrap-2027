import { useQuery } from '@tanstack/react-query';
import type { Item } from '@/entities/list';
import { ApiError, canNudge, sessionQuery } from '@/shared/api';
import { Button, FieldError } from '@/shared/ui';
import { useNudgeItem } from '../model/useNudgeItem';

export function NudgeButton({ listId, item }: { listId: string; item: Item }) {
  const session = useQuery(sessionQuery());
  const nudge = useNudgeItem(listId, item.id);
  if (!item.isOverdue || !item.assignee || !canNudge(session.data ?? null)) return null;

  return (
    <div className="flex basis-full items-center gap-3">
      <Button
        aria-label={`Nudge ${item.assignee} about ${item.title}`}
        disabled={nudge.isPending}
        onClick={() => nudge.mutate()}
      >
        Nudge
      </Button>
      {nudge.isSuccess && <output className="text-sm text-muted-foreground">Nudged</output>}
      <FieldError message={nudge.error instanceof ApiError ? nudge.error.message : undefined} />
    </div>
  );
}
