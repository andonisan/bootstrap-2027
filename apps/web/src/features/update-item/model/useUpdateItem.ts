import { useMutation, useQueryClient } from '@tanstack/react-query';
import { type Item, todoApi, todoKeys } from '@/entities/todo';

export type ItemChange = { done: boolean } | { assignee: string | null } | { dueDate: string | null };

function send(listId: string, itemId: string, change: ItemChange): Promise<Item> {
  if ('done' in change) return todoApi.setDone(listId, itemId, change.done);
  if ('assignee' in change) return todoApi.assign(listId, itemId, change.assignee);
  return todoApi.schedule(listId, itemId, change.dueDate);
}

export function useUpdateItem(listId: string, itemId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (change: ItemChange) => send(listId, itemId, change),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: todoKeys.all }),
  });
}
