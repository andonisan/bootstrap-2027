import { useMutation, useQueryClient } from '@tanstack/react-query';
import { listApi, listKeys } from '@/entities/list';

export function useNudgeItem(listId: string, itemId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: () => listApi.nudge(listId, itemId),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: listKeys.all }),
  });
}
