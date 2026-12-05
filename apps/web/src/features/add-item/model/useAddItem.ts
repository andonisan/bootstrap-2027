import { useMutation, useQueryClient } from '@tanstack/react-query';
import { listApi, listKeys, type NewItem } from '@/entities/list';

export function useAddItem(listId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (item: NewItem) => listApi.addItem(listId, item),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: listKeys.all }),
  });
}
