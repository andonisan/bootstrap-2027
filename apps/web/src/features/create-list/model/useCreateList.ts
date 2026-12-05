import { useMutation, useQueryClient } from '@tanstack/react-query';
import { todoApi, todoKeys } from '@/entities/todo';

export function useCreateList() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: todoApi.createList,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: todoKeys.all }),
  });
}
