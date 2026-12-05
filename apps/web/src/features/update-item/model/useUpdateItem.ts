import { useMutation, useQueryClient } from '@tanstack/react-query';
import { type Item, listApi, listKeys } from '@/entities/list';

export type ItemChange = { done: boolean } | { assignee: string | null } | { dueDate: string | null };

function send(listId: string, itemId: string, change: ItemChange): Promise<Item> {
  if ('done' in change) return listApi.setDone(listId, itemId, change.done);
  if ('assignee' in change) return listApi.assign(listId, itemId, change.assignee);
  return listApi.setDueDate(listId, itemId, change.dueDate);
}

export function useUpdateItem(listId: string, itemId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (change: ItemChange) => send(listId, itemId, change),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: listKeys.all }),
  });
}
