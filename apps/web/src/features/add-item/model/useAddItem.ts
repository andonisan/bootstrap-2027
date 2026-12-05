import { useMutation, useQueryClient } from '@tanstack/react-query';
import { type NewItem, todoApi, todoKeys } from '@/entities/todo';

export function useAddItem(listId: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (item: NewItem) => todoApi.addItem(listId, item),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: todoKeys.all }),
  });
}
